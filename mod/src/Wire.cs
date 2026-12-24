// SPDX-License-Identifier: MIT
using System.Numerics;
using Kiln;

namespace GlimmerFX;

/// <summary>A player's game that has the library. <paramref name="Here"/>: it is this very process, a host's own.</summary>
internal readonly record struct FxPeer(ulong Id, EntityId Player, WorldPosition? At, bool Here);

/// <summary>The way to the players' games. The tests put a list in its place.</summary>
internal interface IWire
{
    /// <summary>Everybody who can be shown something, in the server's tick.</summary>
    IReadOnlyList<FxPeer> Peers();
    void Send(FxPeer to, byte[] note);
}

internal sealed class GameWire(NetChannel? channel) : IWire
{
    internal const string Name = Fx.ModId + ":fx";
    internal sealed record Note(byte[] Body);

    /// <summary>Not required: a player without the library still gets in and sees nothing of it.</summary>
    internal static GameWire Open()
    {
        if (!Network.Available) return new(null);
        return new(Network.Channel(Name, "1", required: false).Register<Note>(1, (n, w) => w.Bytes(n.Body), (ref NetReader r) => new Note(r.Bytes()), (n, _) => Fx.Local.Receive(n.Body), NetDirection.ToClient));
    }

    public IReadOnlyList<FxPeer> Peers()
    {
        var peers = new List<FxPeer>();
        // A host's own game gets it from hand to hand: it plays once, and also where the network is off.
        if (Client.IsHosting) peers.Add(new(ulong.MaxValue, Client.LocalPlayer, Place(Client.LocalPlayer), true));
        if (channel is null) return peers;
        foreach (var p in Network.Peers)
            if (p.State == NetPeerState.Ready && !p.Player.IsNone && p.HasChannel(Name) && !Game.IsHostPlayer(p.Player)) peers.Add(new(p.Id, p.Player, Place(p.Player), false));
        return peers;

        static WorldPosition? Place(EntityId who) => who.IsNone ? null : Fx.Stage.Where(true, who);
    }

    public void Send(FxPeer to, byte[] note)
    {
        if (channel is not null && Network.PeerOf(to.Player) is { } peer) channel.SendTo(peer, new Note(note));
    }
}

/// <summary>What the server tells a player's game. Later versions add fields at the end of a note, dials and step fields with a higher number; a reader
/// leaves alone what it does not know. Since 0.1.1 a note can end with the motions and the mods' own effects it speaks of, each once, so a game
/// needs none of the server's files; a note without them is as 0.1.0 wrote it.</summary>
internal static class Notes
{
    private const byte Version = 1, Start = 1, Change = 2, Pulse = 3, Move = 4, Then = 5, Stop = 6, Motioned = 7;
    private const byte More = 1;            // what comes at the end of a note
    private const int MotionField = 18, FixedField = 19, MostListed = 1024;

    internal static byte[] Of(uint id, Op op)
    {
        var w = new NetWriter();
        w.Byte(Version);
        switch (op)
        {
            case ChangeOp c:
                Head(Change);
                Dials(w, c.Mask, c.Values);
                Turn(w, c.Turn);
                Maybe(w, c.Lifetime);
                Maybe(w, c.FadeOut);
                w.Single(c.Over);
                w.Byte((byte)c.Ease);
                break;
            case PulseOp p:
                Head(Pulse);
                Dials(w, p.Mask, p.Values);
                w.Single(p.Every);
                w.VarUInt((uint)Math.Max(0, p.Times));
                break;
            case MoveOp m:
                Head(Move);
                Put(w, m.From);
                w.Bool(m.To is not null);
                if (m.To is { } to) Put(w, to);
                w.Single(m.Over);
                w.Byte((byte)m.Ease);
                break;
            case ThenOp t:
                Head(Then);
                var motions = new List<Motion>();
                Put(w, t.Groups, motions);
                var effects = Own(t.Groups, Catalog.Info);
                if (motions.Count > 0 || effects.Count > 0) Tail(w, motions, effects);
                break;
            case MotionOp m:
                Head(Motioned);
                m.Motion.Write(w);
                break;
            case StopOp s:
                Head(Stop);
                w.Single(s.Fade);
                break;
        }
        return w.ToArray();

        void Head(byte kind) { w.Byte(kind); w.UInt32(id); }
    }

    /// <summary>A whole play as it stands now: a new one, or one a player comes to late.</summary>
    internal static byte[] Of(Show s)
    {
        var w = new NetWriter();
        w.Byte(Version);
        w.Byte(Start);
        w.UInt32(s.Id);
        foreach (var d in new[] { s.Wait, s.FadeIn, s.FadeOut, s.Lifetime, s.Age, s.Clock, s.GroupClock, s.StopAt, s.StopFade }) w.Single((float)d);
        FxStep[][] groups = [.. s.Groups.Select(g => g.ToArray())];
        var motions = new List<Motion>();
        Put(w, groups, motions);
        w.VarUInt((uint)s.Main);
        Put(w, s.From, s.Age);
        w.Bool(s.To is not null);
        if (s.To is { } to) Put(w, to, s.Age);
        w.Byte((byte)s.Via.Length);
        foreach (var v in s.Via) w.Position(v);
        w.Byte((byte)((s.Tinted ? 1 : 0) | (s.Raised ? 2 : 0) | (s.Arrived ? 4 : 0) | (s.MainOver ? 8 : 0)));
        Turn(w, s.Turn);
        w.Bool(s.Turning is not null);
        if (s.Turning is { } turning)
        {
            Turn(w, turning.Old);
            Way(w, turning.Since, turning.Over, turning.Ease);
        }
        Maybe(w, s.Faces);
        w.Single(s.Angle);
        w.VarUInt((uint)s.Group);
        // the dials that are not where they began
        var plain = new Show();
        ulong mask = 0;
        for (var i = 0; i < Show.Dials; i++) if (s.Tracks[i].To != plain.Tracks[i].To || s.Age < s.Tracks[i].At + s.Tracks[i].Over) mask |= 1ul << i;
        w.VarUInt(mask);
        for (var i = 0; i < Show.Dials; i++)
        {
            if ((mask >> i & 1) == 0) continue;
            var t = s.Tracks[i];
            w.Single(t.To);
            var moving = s.Age < t.At + t.Over;
            w.Bool(moving);
            if (!moving) continue;
            w.Single(t.From);
            Way(w, s.Age - t.At, t.Over, t.Ease);
        }
        w.Bool(s.Pulse is not null);
        if (s.Pulse is { } p)
        {
            Dials(w, p.Mask, p.Values);
            w.Single(p.Every);
            w.VarUInt((uint)Math.Max(0, p.Times));
            w.Single((float)(s.Age - s.PulseFrom));
        }
        var effects = Own(groups, s.Info);
        if (motions.Count > 0 || effects.Count > 0 || s.Override is not null)
        {
            Tail(w, motions, effects);
            w.Bool(s.Override is not null);
            if (s.Override is { } given)
            {
                given.Write(w);
                w.Single((float)s.OverrideAt);
            }
        }
        return w.ToArray();
    }

    // the mods' own effects among the steps
    private static List<FxInfo> Own(FxStep[][] groups, Func<string, FxInfo?> info) =>
        [.. groups.SelectMany(g => g).Select(s => s.Name).Distinct().Where(n => n.Contains(':')).Select(info).OfType<FxInfo>().Where(i => i.Groups is null)];

    private static void Tail(NetWriter w, List<Motion> motions, List<FxInfo> effects)
    {
        w.Byte(More);
        w.VarUInt((uint)motions.Count);
        foreach (var m in motions) m.Write(w);
        w.VarUInt((uint)effects.Count);
        foreach (var e in effects)
        {
            w.String(e.Name);
            foreach (var v in new[] { e.Seconds, e.Metres, e.Fade, e.Pitch }) w.Single(v);
            Maybe(w, e.Up);
            w.String(e.Where);
            w.Byte((byte)((e.Line ? 1 : 0) | (e.Fire ? 2 : 0) | (e.Steady ? 4 : 0)));
        }
    }

    // reads the end of a note and gives the steps their motions
    private static Dictionary<string, FxInfo>? Tail(ref NetReader r, IEnumerable<IList<FxStep>> groups)
    {
        if (r.End || r.Byte() != More) return null;
        var motions = new Motion[Listed(ref r)];
        for (var i = 0; i < motions.Length; i++) motions[i] = Motion.Read(ref r);
        Dictionary<string, FxInfo>? effects = null;
        for (var n = Listed(ref r); n > 0; n--)
        {
            var name = r.String();
            var (seconds, metres, fade, pitch) = (Motion.Sound(r.Single()), Motion.Sound(r.Single()), Motion.Sound(r.Single()), Motion.Sound(r.Single()));
            var (up, where, flags) = (Maybe(ref r), r.String(), r.Byte());
            (effects ??= new(StringComparer.Ordinal))[name] = new(name)
            {
                Owner = name.Split(':')[0], Seconds = seconds, Metres = metres, Fade = fade, Pitch = pitch, Up = up, Where = where,
                Line = (flags & 1) != 0, Fire = (flags & 2) != 0, Steady = (flags & 4) != 0,
            };
        }
        foreach (var group in groups)
            for (var i = 0; i < group.Count; i++)
                if (group[i].MotionName is ['#', ..] at && int.Parse(at.AsSpan(1), System.Globalization.CultureInfo.InvariantCulture) is var k && k >= 0 && k < motions.Length)
                    group[i] = group[i] with { Moves = motions[k] };
        return effects;

        static int Listed(ref NetReader r) => r.VarUInt() is <= MostListed and var n ? (int)n : throw new NetFormatException("a count is out of range");
    }

    /// <summary>The play or the change in a note; neither when it comes from a newer library.</summary>
    internal static (uint Id, Show? Show, Op? Op) Read(byte[] note)
    {
        var r = new NetReader(note);
        if (r.Byte() != Version) return default;
        var kind = r.Byte();
        var id = r.UInt32();
        switch (kind)
        {
            case Start: return (id, Whole(ref r, id), null);
            case Change:
                var (mask, values) = Dials(ref r);
                return (id, null, new ChangeOp(mask, values, Turn(ref r), Maybe(ref r), Maybe(ref r), r.Single(), (FxEase)r.Byte()));
            case Pulse:
                (mask, values) = Dials(ref r);
                return (id, null, new PulseOp(mask, values, r.Single(), (int)r.VarUInt()));
            case Move:
                var from = Spot(ref r);
                var to = r.Bool() ? Spot(ref r) : null;
                return (id, null, new MoveOp(from, to, r.Single(), (FxEase)r.Byte()));
            case Then:
                var groups = Groups(ref r);
                return (id, null, new ThenOp(groups, Tail(ref r, groups)));
            case Stop: return (id, null, new StopOp(r.Single()));
            case Motioned: return (id, null, new MotionOp(Motion.Read(ref r)));
            default: return default;
        }
    }

    private static Show Whole(ref NetReader r, uint id)
    {
        var s = new Show { Id = id, Copy = true, Late = true };
        (s.Wait, s.FadeIn, s.FadeOut, s.Lifetime) = (r.Single(), r.Single(), r.Single(), r.Single());
        (s.Age, s.Clock, s.GroupClock, s.StopAt, s.StopFade) = (r.Single(), r.Single(), r.Single(), r.Single(), r.Single());
        foreach (var g in Groups(ref r)) s.Groups.Add([.. g]);
        s.Main = (int)Many(ref r);
        s.From = Spot(ref r, s.Age);
        if (r.Bool()) s.To = Spot(ref r, s.Age);
        s.Via = new WorldPosition[r.Byte()];
        for (var i = 0; i < s.Via.Length; i++) s.Via[i] = r.Position3();
        var flags = r.Byte();
        (s.Tinted, s.Raised, s.Arrived, s.MainOver) = ((flags & 1) != 0, (flags & 2) != 0, (flags & 4) != 0, (flags & 8) != 0);
        s.Turn = Turn(ref r);
        if (r.Bool())
        {
            var old = Turn(ref r) ?? Quaternion.Identity;
            s.Turns(old, r.Single(), r.Single(), (FxEase)r.Byte());
        }
        s.Faces = Maybe(ref r);
        s.Angle = r.Single();
        s.Group = (int)Many(ref r);
        var mask = r.VarUInt();
        for (var i = 0; i < 64; i++)
        {
            if ((mask >> i & 1) == 0) continue;
            var t = new Track { To = r.Single() };
            if (r.Bool()) (t.From, t.At, t.Over, t.Ease) = (r.Single(), s.Age - r.Single(), r.Single(), (FxEase)r.Byte());
            if (i < Show.Dials) s.Tracks[i] = t;
        }
        if (r.Bool())
        {
            var (m, v) = Dials(ref r);
            s.Pulse = new(m, v, r.Single(), (int)r.VarUInt());
            s.PulseFrom = s.Age - r.Single();
        }
        s.Effects = Tail(ref r, s.Groups);
        if (!r.End && r.Bool()) (s.Override, s.OverrideAt) = (Motion.Read(ref r), r.Single());
        return s;
    }

    private static void Dials(NetWriter w, int mask, float[] values)
    {
        w.VarUInt((uint)mask);
        for (var i = 0; i < Show.Dials; i++) if ((mask >> i & 1) != 0) w.Single(values[i]);
    }

    // A later version may have more to turn: what this one does not know is read and left out.
    private static (int, float[]) Dials(ref NetReader r)
    {
        var (mask, values) = (r.VarUInt(), new float[Show.Dials]);
        for (var i = 0; i < 64; i++)
        {
            if ((mask >> i & 1) == 0) continue;
            var v = r.Single();
            if (i < Show.Dials) values[i] = v;
        }
        return ((int)(mask & (1ul << Show.Dials) - 1), values);
    }

    // how far something is on its way: seconds since its start, seconds it takes
    private static void Way(NetWriter w, double since, double over, FxEase ease)
    {
        w.Single((float)since);
        w.Single((float)over);
        w.Byte((byte)ease);
    }

    // A count. More than anybody plays is a broken note, and nothing to make room for.
    private static uint Many(ref NetReader r) => r.VarUInt() is <= 100_000 and var n ? (uint)n : throw new NetFormatException("a count is out of range");

    private static void Turn(NetWriter w, Quaternion? turn)
    {
        w.Bool(turn is not null);
        if (turn is { } q) Vector(w, new(q.X, q.Y, q.Z), q.W);
    }

    private static Quaternion? Turn(ref NetReader r) => r.Bool() ? new Quaternion(r.Single(), r.Single(), r.Single(), r.Single()) : null;

    private static void Vector(NetWriter w, Vector3 v, float? more = null)
    {
        w.Single(v.X);
        w.Single(v.Y);
        w.Single(v.Z);
        if (more is { } m) w.Single(m);
    }

    private static void Maybe(NetWriter w, float? v)
    {
        w.Bool(v is not null);
        if (v is { } n) w.Single(n);
    }

    private static float? Maybe(ref NetReader r) => r.Bool() ? r.Single() : null;

    private static void Put(NetWriter w, Spot s, double age = 0)
    {
        w.Entity(s.Who);
        w.Bool(s.Placed);
        w.Position(s.At);
        w.Bool(s.Gliding(age) is not null);
        if (s.Gliding(age) is { } glide)
        {
            w.Position(glide.Old);
            Way(w, glide.Since, glide.Over, glide.Ease);
        }
        w.Byte((byte)(s.Slot is { } slot ? (int)slot + 1 : 0));
        w.Bool(s.Offset != default);
        if (s.Offset != default) Vector(w, s.Offset);
    }

    private static Spot Spot(ref NetReader r, double age = 0)
    {
        var s = new Spot { Who = r.Entity(), Placed = r.Bool(), At = r.Position3() };
        if (r.Bool())
        {
            var old = r.Position3();
            s.Glides(old, age - r.Single(), r.Single(), (FxEase)r.Byte());
        }
        if (r.Byte() is > 0 and var slot) s.Slot = (Slot)(slot - 1);
        if (r.Bool()) s.Offset = new(r.Single(), r.Single(), r.Single());
        return s;
    }

    // A step travels as its text would read, name first, then what is different: the server may know sequences no player's game has.
    private static void Put(NetWriter w, FxStep[][] groups, List<Motion> motions)
    {
        w.VarUInt((uint)groups.Length);
        foreach (var g in groups)
        {
            w.VarUInt((uint)g.Length);
            foreach (var s in g)
            {
                w.String(s.Name);
                var motion = s.Moves is null ? -1 : motions.IndexOf(s.Moves);
                if (s.Moves is not null && motion < 0) { motions.Add(s.Moves); motion = motions.Count - 1; }
                float?[] all = Fields(s, motion);
                ulong mask = 0;
                for (var i = 0; i < all.Length; i++) if (all[i] is not null) mask |= 1ul << i;
                w.VarUInt(mask);
                foreach (var f in all) if (f is { } v) w.Single(v);
                w.Byte((byte)(s.Look.Tint is not null ? 1 : s.Default is not null ? 2 : 0));        // asked for, or only its default
                if ((s.Look.Tint ?? s.Default) is { } t) { w.Byte(t.R); w.Byte(t.G); w.Byte(t.B); }
            }
        }
    }

    // the numbers are the fields' places; a new one goes at the end
    private static float?[] Fields(FxStep s, int motion) =>
    [
        s.Look.Size, s.Look.Speed, s.Look.Brightness, s.Look.Count, s.Look.Up, s.Look.Ahead, s.Look.Side, s.Look.Yaw, s.Look.Pitch, s.Look.Spin,
        Seconds(s.Look.Delay), Seconds(s.Look.Lifetime), Seconds(s.Look.FadeIn), Seconds(s.Look.FadeOut), s.Slot is { } slot ? (int)slot : null, s.Along, s.Fly, s.Arc,
        motion < 0 ? null : motion, s.Fixed ? 1 : null,
    ];

    private static float? Seconds(TimeSpan? t) => (float?)t?.TotalSeconds;

    private static FxStep[][] Groups(ref NetReader r)
    {
        var groups = new FxStep[Many(ref r)][];
        for (var g = 0; g < groups.Length; g++)
        {
            groups[g] = new FxStep[Many(ref r)];
            for (var n = 0; n < groups[g].Length; n++)
            {
                var name = r.String();
                var mask = r.VarUInt();
                var f = new float?[64];
                for (var i = 0; i < f.Length; i++) if ((mask >> i & 1) != 0) f[i] = r.Single();
                var kind = r.Byte();
                Color? tint = kind != 0 ? new Color(r.Byte(), r.Byte(), r.Byte()) : null;
                groups[g][n] = new(name)
                {
                    Default = kind == 2 ? tint : null,
                    Look = new()
                    {
                        Tint = kind == 1 ? tint : null, Size = f[0], Speed = f[1], Brightness = f[2], Count = f[3], Up = f[4], Ahead = f[5], Side = f[6], Yaw = f[7], Pitch = f[8], Spin = f[9],
                        Delay = Time(f[10]), Lifetime = Time(f[11]), FadeIn = Time(f[12]), FadeOut = Time(f[13]),
                    },
                    Slot = f[14] is { } slot ? (Slot)(int)slot : null, Along = f[15], Fly = f[16], Arc = f[17],
                    MotionName = f[MotionField] is { } motion ? "#" + ((int)motion).ToString(System.Globalization.CultureInfo.InvariantCulture) : null, Fixed = f[FixedField] is not null,
                };
            }
        }
        return groups;

        static TimeSpan? Time(float? s) => s is { } v ? TimeSpan.FromSeconds(v) : null;
    }
}
