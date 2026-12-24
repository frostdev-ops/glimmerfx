// SPDX-License-Identifier: MIT
using System.Numerics;
using Kiln;

namespace GlimmerFX;

// One play as data. The server and every player's game run the same Show from the same few numbers: when a step is due, where a bolt is, what
// the tint is halfway through a change. So a play costs one message when it starts and one for each change, however long it follows somebody,
// glides or pulses. Kiln's own relay sends each parameter and each move to every client, which is right for a single call and wrong for this.

/// <summary>Everything about a play that can change gradually. Default: how much is left of the colours the steps have by themselves
/// (<see cref="Part.Default"/>), 1 until a tint is asked for and 0 then. It goes with the three colours, so each step goes straight from its own colour to
/// the new one, and back in a pulse.</summary>
internal enum Dial { Red, Green, Blue, Default, Size, Speed, Brightness, Count, Up, Ahead, Side, Yaw, Pitch, Spin }

/// <summary>One dial on its way from one value to another.</summary>
internal struct Track
{
    internal float From, To;
    internal double At, Over;
    internal FxEase Ease;

    internal readonly float Now(double age) => Over <= 0 || age >= At + Over ? To : From + (To - From) * Eased(Ease, (age - At) / Over);

    /// <summary>So short a way only smooths a step between two messages: who asks for the value gets the end of it.</summary>
    internal const double Short = 0.101;
    internal void Settle() { if (Over <= Short) Over = 0; }

    internal static float Eased(FxEase ease, double t)
    {
        t = Math.Clamp(t, 0, 1);
        return (float)(ease switch { FxEase.Soft => t * t * (3 - 2 * t), FxEase.In => t * t, FxEase.Out => t * (2 - t), FxEase.Hold => t < 1 ? 0 : 1, _ => t });
    }
}

/// <summary>An end of a play: a place, or somebody.</summary>
internal sealed class Spot
{
    internal EntityId Who;
    internal Slot? Slot;
    internal Vector3 Offset;            // side, up, ahead
    /// <summary>The place, or where they were seen last.</summary>
    internal WorldPosition At;
    internal bool Placed;               // At says something
    internal bool Seen;
    internal double Missing;            // seconds since they were seen
    private WorldPosition _old;
    private double _from, _over;
    private FxEase _ease;

    /// <summary>What is left of a glide, for a game that comes to it in the middle; null when it stands.</summary>
    internal (WorldPosition Old, double Since, double Over, FxEase Ease)? Gliding(double age) => _over > 0 && age < _from + _over ? (_old, age - _from, _over, _ease) : null;
    internal void Glides(WorldPosition old, double from, double over, FxEase ease) => (_old, _from, _over, _ease) = (old, from, over, ease);

    internal Spot Copy() => (Spot)MemberwiseClone();
    internal void Settle() { if (_over <= Track.Short) _over = 0; }

    internal Spot() { }
    internal Spot(FxPlace p) => (Who, Slot, Offset, At, Placed) = (p.Who, p.Slot, p.Offset, p.At, p.Who.IsNone);

    // The ids of the server and of a player's game are the same by replication; the distance is checked all the same, as Kiln does, so that an
    // effect never jumps to a stranger.
    internal void Look(Func<EntityId, WorldPosition?> where, double dt)
    {
        if (Who.IsNone) return;
        if (where(Who) is { } p && (Seen || !Placed || p.DistanceTo(At) <= 10)) (At, Placed, Seen, Missing) = (p, true, true, 0);
        else Missing += dt;
    }

    internal bool Gone => !Who.IsNone && Missing > (Seen ? 0.5 : 2);

    internal WorldPosition Now(double age) => _over <= 0 || age >= _from + _over ? At : Show.Between(_old, At, Track.Eased(_ease, (age - _from) / _over));

    internal void Glide(Spot to, double age, double over, FxEase ease)
    {
        var here = Now(age);
        var glides = over > 0 && Who.IsNone && to.Who.IsNone;
        (Who, Slot, Offset, At, Placed, Seen, Missing) = (to.Who, to.Slot, to.Offset, to.At, to.Placed, false, 0);
        (_old, _from, _over, _ease) = (here, age, glides ? over : 0, ease);
    }
}

// What can happen to a running play. Each is one message.
internal abstract record Op;
internal sealed record ChangeOp(int Mask, float[] Values, Quaternion? Turn, float? Lifetime, float? FadeOut, float Over, FxEase Ease) : Op;
internal sealed record PulseOp(int Mask, float[] Values, float Every, int Times) : Op;
internal sealed record MoveOp(Spot From, Spot? To, float Over, FxEase Ease) : Op;
internal sealed record ThenOp(FxStep[][] Groups, Dictionary<string, FxInfo>? Effects = null) : Op;
/// <summary>A motion for the whole play, in the place of its steps' own.</summary>
internal sealed record MotionOp(Motion Motion) : Op;
/// <param name="Fade">Seconds; 0 at once, below 0 the way it was made.</param>
internal sealed record StopOp(float Fade) : Op;

/// <summary>One effect of a running play.</summary>
internal sealed class Part(FxStep step, FxInfo? info)
{
    internal readonly FxStep Step = step;
    internal readonly FxInfo? Info = info;      // null: this library has no such effect, so only its time passes
    internal readonly Color? Default = Own(step, info);
    /// <summary>The colour of a step until a tint is asked for: what its sequence gave it, or real fire for what burns. Null: white, as it is made.</summary>
    internal static Color? Own(FxStep step, FxInfo? info) => step.Default ?? (info is { Fire: true } ? FxTint.Fire : null);
    internal bool Begun, Done;
    /// <summary>It began before this game knew of it: too late to show one that plays once.</summary>
    internal bool Missed;
    internal double Began, Ends;                // on the play's clock
    internal double Left, Lands;                // a flight, by the play's age
    internal WorldPosition Launch;
    internal readonly Paint Paint = new();
}

/// <summary>What the drawing side remembers of one part.</summary>
internal sealed class Paint
{
    internal VfxHandle Handle;
    internal bool On, Attached;
    /// <summary>A loop on somebody who went out of this game's sight. It starts again when they are back.</summary>
    internal bool Away;
    internal float Scale;
    internal double Since;
    internal WorldPosition At;
    internal Quaternion Turn;
    internal Shades Shades;
}

/// <summary>The five factors Kiln takes for one play.</summary>
internal record struct Shades(Color Tint, float Size, float Speed, float Brightness, float Count);

/// <summary>Where a part is now: at a place, or on somebody.</summary>
internal record struct Pose(WorldPosition At, Quaternion? Turn, float Scale, Spot? On, Slot Slot, Vector3 Offset);

internal sealed class Show
{
    internal const int Dials = 14, Tint = 15;               // Tint: the mask of the colours
    private static readonly float[] Natural = [1, 1, 1, 1, 1, 1, 1, 1, 0, 0, 0, 0, 0, 0];
    private const double Tiny = 1e-6;                       // what adding up ticks loses
    private const float Ahead = 10;                         // metres along a line at scale 1
    internal const float Slowest = 0.05f, Most = 16;        // our shaders and Kiln go no further
    internal const float Smallest = 0.01f;                  // our shaders divide by the size

    internal uint Id;
    internal string Effect = "";
    internal string? Owner;
    /// <summary>A copy of a server's play: the server says when it ends.</summary>
    internal bool Copy;
    /// <summary>A copy that came when the play was already running.</summary>
    internal bool Late;
    internal List<List<FxStep>> Groups { get; private set; } = [];     // one after the other
    internal int Main;                                      // so many are the play itself, the others came with Then
    internal Spot From = new();
    internal Spot? To;
    internal WorldPosition[] Via = [];
    internal Track[] Tracks { get; private set; } = new Track[Dials];
    internal PulseOp? Pulse;
    internal double PulseFrom;
    internal Quaternion? Turn;
    private Quaternion _turnOld;
    private double _turnFrom, _turnOver;
    private FxEase _turnEase;
    internal (Quaternion Old, double Since, double Over, FxEase Ease)? Turning => Turn is not null && Age < _turnFrom + _turnOver ? (_turnOld, Age - _turnFrom, _turnOver, _turnEase) : null;
    internal void Turns(Quaternion old, double since, double over, FxEase ease) => (_turnOld, _turnFrom, _turnOver, _turnEase) = (old, Age - since, over, ease);
    /// <summary>Where whoever it plays on looked when it started, degrees. The way of a line that has no other end; a turn wins over it.</summary>
    internal float? Faces;
    /// <summary>It has not begun, and nobody has said yet where it goes.</summary>
    internal bool Unturned => Age == 0 && Faces is null && Turn is null && To is null && !From.Who.IsNone;
    internal bool Tinted, Raised;                           // a tint, a height was asked for
    internal double Wait, FadeIn, FadeOut, Lifetime = double.PositiveInfinity;

    // where it stands
    internal double Age, Clock, GroupClock;                 // Clock runs with the play's speed, Age does not
    internal float Angle;                                   // what the spin has come to, degrees
    internal int Group;
    internal bool Arrived;                                  // what plays now came after a line or a flight: it stands at the end
    internal double StopAt = double.PositiveInfinity, StopFade;
    internal bool Over, Cut, MainOver;                      // Cut: gone at once, nothing fades out by itself
    internal bool Lost;                                     // whoever it played on is gone
    /// <summary>One too many: nobody sees it. It only keeps the time for what its mod does at its end.</summary>
    internal bool Unseen;
    /// <summary>This game cannot tell where anybody stands. Kiln still follows them; only lines and flights need to know.</summary>
    internal bool Blind;
    /// <summary>It was turned or shifted while it played.</summary>
    internal bool Shifted;
    internal Part[] Parts = [];
    /// <summary>What <see cref="FxPlay.Move(FxMotion)"/> gave the whole play, and when on its clock.</summary>
    internal Motion? Override;
    internal double OverrideAt;
    /// <summary>On a player's game: the server's mods' own effects in this play, which this game may not have added itself.</summary>
    internal Dictionary<string, FxInfo>? Effects;
    internal float[] Now { get; private set; } = (float[])Natural.Clone();

    internal Show() { for (var i = 0; i < Dials; i++) Tracks[i].To = Natural[i]; }

    internal Show(FxPlan plan, FxLook look, FxPlace from, FxPlace? to) : this()
    {
        foreach (var g in plan.Groups) Groups.Add([.. g]);
        Main = Groups.Count;
        From = new(from);
        if (to is { } end) To = new(end);
        Turn = look.Turn;
        (Wait, FadeIn, FadeOut) = (Seconds(look.Delay), Seconds(look.FadeIn), Seconds(look.FadeOut));
        if (look.Lifetime is { } life) Lifetime = Seconds(life);
        var (mask, values) = Read(look);
        for (var i = 0; i < Dials; i++) if ((mask >> i & 1) != 0) Tracks[i].To = values[i];
        (Tinted, Raised) = ((mask & Tint) != 0, (mask & 1 << (int)Dial.Up) != 0);
    }

    internal static double Seconds(TimeSpan? t) => t is { } s ? Math.Max(0, s.TotalSeconds) : 0;

    /// <summary>What is known about an effect of this play.</summary>
    internal FxInfo? Info(string name) => Effects?.GetValueOrDefault(name) ?? Catalog.Info(name);
    private bool Endless(FxStep s) => s.Look.Lifetime is null && s.Fly is null && Info(s.Name) is { Loops: true };
    private bool Crossing(FxStep s) => s.Fly is not null || s.Along > 0 || Info(s.Name) is { Line: true };

    // ---- motions ----

    private Motion? Moves(FxStep step) => Override ?? step.Moves;

    /// <summary>It is carried from place to place or turned, so it cannot be attached to somebody.</summary>
    internal bool Carries(Part part) => Shifted || Angle != 0 || Tracks[(int)Dial.Spin].To != 0 || part.Step.Look.Spin is { } own && own != 0
        || Moves(part.Step) is { Moving: true };

    /// <summary>What a part's motion holds now. Its keys count milliseconds from the start of the step, or from when the play was given it, at the
    /// speed of the step and of the play.</summary>
    private Motion.Held Held(Part part)
    {
        if (Moves(part.Step) is not { } motion) return Motion.Held.Still;
        var since = Override is null ? part.Began : Math.Max(part.Began, OverrideAt);
        return motion.At(Math.Max(0, Clock - since) * Math.Max(part.Step.Look.Speed ?? 1, Slowest) * 1000);
    }

    /// <summary>The dials a look names. A number that cannot be is brought into what Kiln and the shaders take: 0 to 16, and never quite 0 where it
    /// would divide.</summary>
    internal static (int Mask, float[] Values) Read(FxLook look)
    {
        var values = new float[Dials];
        var mask = 0;
        if (look.Tint is { } t) { Put(Dial.Red, t.R / 255f); Put(Dial.Green, t.G / 255f); Put(Dial.Blue, t.B / 255f); Put(Dial.Default, 0); }
        Factor(Dial.Size, look.Size, Smallest);
        Factor(Dial.Speed, look.Speed, Slowest);
        Factor(Dial.Brightness, look.Brightness, 0);
        Factor(Dial.Count, look.Count, 0);
        Plain(Dial.Up, look.Up);
        Plain(Dial.Ahead, look.Ahead);
        Plain(Dial.Side, look.Side);
        Plain(Dial.Yaw, look.Yaw);
        Plain(Dial.Pitch, look.Pitch);
        Plain(Dial.Spin, look.Spin);
        return (mask, values);

        void Put(Dial d, float v) { values[(int)d] = v; mask |= 1 << (int)d; }
        void Factor(Dial d, float? v, float least) { if (v is { } n && !float.IsNaN(n)) Put(d, Math.Clamp(n, least, Most)); }
        void Plain(Dial d, float? v) { if (v is { } n && float.IsFinite(n)) Put(d, n); }
    }

    // ---- time ----

    /// <summary>It ends by itself.</summary>
    internal bool Finite => !double.IsPositiveInfinity(Lifetime) || !Groups.Take(Main).Any(g => g.Any(Endless));

    /// <summary>How long one part lasts on its play's clock; without end for a loop.</summary>
    internal static double Length(FxInfo info, FxLook own) =>
        own.Lifetime is { } life ? Seconds(life) : info.Loops ? double.PositiveInfinity : info.Seconds / Math.Max(own.Speed ?? 1, Slowest);

    /// <summary>Goes on by <paramref name="dt"/> seconds: begins what is due, ends what is over, goes on to the next group.</summary>
    internal void Advance(double dt, Func<EntityId, WorldPosition?> where)
    {
        if (Over) return;
        From.Look(where, dt);
        To?.Look(where, dt);
        if ((!From.Placed || To is { Placed: false }) && !(Blind && To is null))      // not there, or not yet
        {
            if (From.Gone || To is { Gone: true }) Over = Lost = true;
            return;
        }
        if (Wait > 0)
        {
            Wait -= dt;
            if (Wait > Tiny) return;
            (dt, Wait) = (Math.Max(0, -Wait), 0);
        }
        Age += dt;
        Dialled();
        Clock += dt * Now[(int)Dial.Speed];
        Angle = (float)((Angle + dt * Now[(int)Dial.Spin]) % 360);

        if (Age >= StopAt) { (Over, Cut) = (true, true); return; }
        if (!Copy && Alone()) { Over = Lost = true; return; }
        for (; ; Late = false)
        {
            if (Parts.Length == 0) Parts = [.. Groups[Group].Select(s => new Part(s, Info(s.Name)))];
            var over = true;
            foreach (var part in Parts)
            {
                if (!part.Begun && !Stopping && Clock + Tiny >= GroupClock + Seconds(part.Step.Look.Delay)) Begin(part);
                if (part.Begun && !part.Done) part.Done = Flies(part) ? Age + Tiny >= part.Lands : Clock + Tiny >= part.Ends;
                over &= part.Done;
            }
            var end = Group < Main && Age + Tiny >= Lifetime;
            if (!over && !end) { Late = false; return; }
            if (Stopping) { Over = true; return; }          // what has not started never starts
            Arrived |= Reaches();
            Group = end ? Main : Group + 1;
            MainOver |= Group >= Main;
            if (Group >= Groups.Count) { Over = true; Cut = end && FadeOut > 0; return; }
            GroupClock = Clock;
            Ended.AddRange(Parts);
            Parts = [];
        }
    }

    // the dials as they stand at this age
    private void Dialled()
    {
        for (var i = 0; i < Dials; i++) Now[i] = Tracks[i].Now(Age);
        if (Pulse is not { } p) return;
        var beats = (Age - PulseFrom) / p.Every;
        if (p.Times > 0 && beats >= p.Times) { Pulse = null; return; }
        var wave = (float)(1 - Math.Cos(beats * Math.Tau)) / 2;
        for (var i = 0; i < Dials; i++) if ((p.Mask >> i & 1) != 0) Now[i] += (p.Values[i] - Now[i]) * wave;
    }

    /// <summary>Parts of a group that is over; the drawing side lets go of them.</summary>
    internal readonly List<Part> Ended = [];

    private void Begin(Part part)
    {
        part.Begun = true;
        part.Began = GroupClock + Seconds(part.Step.Look.Delay);
        part.Ends = part.Info is { } info ? part.Began + Length(info, part.Step.Look) : part.Began;
        part.Missed = Late && Clock - part.Began > 0.25 && part.Info is { Loops: false };
        if (!Flies(part)) return;
        // The way is measured once: a bolt that follows somebody arrives when it was going to, on the server and in every game.
        var (a, b) = Ends();
        part.Launch = a;
        part.Left = Late ? Age - (Clock - part.Began) / Math.Max(Now[(int)Dial.Speed], Slowest) : Age;
        part.Lands = part.Left + Flight(part.Step, a, b);
    }

    // seconds
    private double Flight(FxStep step, WorldPosition a, WorldPosition b)
    {
        double way = 0;
        foreach (var p in Via) { way += a.DistanceTo(p); a = p; }
        return (way + a.DistanceTo(b)) / Math.Max(step.Fly!.Value, 0.01);
    }

    internal static bool Flies(Part part) => part.Step.Fly is not null;
    private bool Stopping => !double.IsPositiveInfinity(StopAt);

    // something of what plays now goes from one end to the other, so it ends at the far one
    private bool Reaches()
    {
        foreach (var p in Parts) if (Flies(p) || p.Info is { Line: true }) return true;
        return false;
    }

    // Whoever it plays on is gone: it ends with them. A bolt in the air flies on to where they were.
    private bool Alone()
    {
        if (Blind && To is null || !From.Gone && To is not { Gone: true }) return false;
        var line = false;
        foreach (var p in Parts)
        {
            if (Flies(p) && p.Begun && !p.Done) return false;
            line |= p.Info is { Line: true };
        }
        return (Arrived && To is not null ? To : From).Gone || line && To is { Gone: true };
    }

    /// <summary>How much of a part is seen, 0 to 1: its own coming and going and the play's.</summary>
    internal float Seen(Part part)
    {
        double v = 1;
        if (FadeIn > 0 && Group < Main) v = Math.Min(v, Age / FadeIn);
        if (FadeOut > 0 && Group < Main) v = Math.Min(v, (Lifetime - Age) / FadeOut);
        if (StopFade > 0) v = Math.Min(v, 1) * Math.Max(0, (StopAt - Age) / StopFade);
        var speed = Math.Max(Now[(int)Dial.Speed], Slowest);
        if (Seconds(part.Step.Look.FadeIn) is > 0 and var up) v = Math.Min(v, (Clock - part.Began) / speed / up);
        var down = part.Step.Look.FadeOut is { } own ? Seconds(own) : Group < Main ? FadeOut : 0;
        if (down > 0) v = Math.Min(v, (Flies(part) ? part.Lands - Age : (part.Ends - Clock) / speed) / down);
        return (float)Math.Clamp(v, 0, 1);
    }

    // ---- what happens to it ----

    internal void Apply(Op op)
    {
        switch (op)
        {
            case ChangeOp c:
                for (var i = 0; i < Dials; i++)
                {
                    if ((c.Mask >> i & 1) == 0) continue;
                    var from = Tracks[i].Now(Age);
                    Shifted |= Parts.Length > 0 && i >= (int)Dial.Up && (from != c.Values[i] || Tracks[i].To != c.Values[i]);     // told what it is already, it stays as it is
                    Tracks[i] = new() { From = from, To = c.Values[i], At = Age, Over = c.Over, Ease = c.Ease };
                }
                Shifted |= Parts.Length > 0 && c.Turn is not null && c.Turn != Turn;
                Tinted |= (c.Mask & Tint) != 0;
                Raised |= (c.Mask & 1 << (int)Dial.Up) != 0;
                if (c.Turn is { } turn) (_turnOld, _turnFrom, _turnOver, _turnEase, Turn) = (TurnNow() ?? (Crosses ? Facing : null) ?? Quaternion.Identity, Age, c.Over, c.Ease, turn);
                if (c.FadeOut is { } fade) FadeOut = fade;
                if (c.Lifetime is { } life) Lifetime = life;
                break;
            case PulseOp p:
                (Pulse, PulseFrom) = (p.Every > 0 && p.Mask != 0 ? p : null, Age);
                Shifted |= p.Mask >> (int)Dial.Up != 0;
                break;
            case MoveOp m:
                From.Glide(m.From, Age, m.Over, m.Ease);
                if (m.To is { } to) (To ??= new()).Glide(to, Age, m.Over, m.Ease);
                break;
            case MotionOp m:
                (Override, OverrideAt) = (m.Motion, Clock);
                break;
            case ThenOp t:
                if (t.Effects is not null) foreach (var (name, info) in t.Effects) (Effects ??= new(StringComparer.Ordinal))[name] = info;
                for (var i = 0; i < t.Groups.Length; i++)
                {
                    if (Groups.Count <= Main + i) Groups.Add([]);
                    Groups[Main + i].AddRange(t.Groups[i]);
                }
                break;
            case StopOp s:
                var over = s.Fade < 0 ? FadeOut : s.Fade;
                if (over <= 0 || Wait > 0) (Over, Cut) = (true, s.Fade == 0);
                // told again to be quicker about it, it goes on from as much as is left
                else if (Age + over < StopAt) (StopAt, StopFade) = (Age + over, StopFade > 0 ? over * StopFade / Math.Max(StopAt - Age, 1e-3) : over);
                break;
        }
    }

    // ---- place ----

    internal static WorldPosition Plus(WorldPosition p, Vector3 v) => new(p.X + v.X, p.Y + v.Y, p.Z + v.Z);
    internal static Vector3 Way(WorldPosition a, WorldPosition b) => new((float)(b.X - a.X), (float)(b.Y - a.Y), (float)(b.Z - a.Z));
    internal static WorldPosition Between(WorldPosition a, WorldPosition b, double t) => new(a.X + (b.X - a.X) * t, a.Y + (b.Y - a.Y) * t, a.Z + (b.Z - a.Z) * t);

    internal static Quaternion Towards(Vector3 way) =>
        way.LengthSquared() is > 1e-10f and < float.PositiveInfinity and var l ? Quaternion.CreateFromYawPitchRoll(MathF.Atan2(way.X, way.Z), -MathF.Asin(Math.Clamp(way.Y / MathF.Sqrt(l), -1, 1)), 0) : Quaternion.Identity;

    // degrees as our recipes count them: yaw turns ahead to the right, pitch lifts it
    private static Quaternion Degrees(float yaw, float pitch) => Quaternion.CreateFromYawPitchRoll(yaw * MathF.PI / 180, -pitch * MathF.PI / 180, 0);

    private Quaternion? TurnNow() => Turn is { } turn && Age < _turnFrom + _turnOver ? Quaternion.Slerp(_turnOld, turn, Track.Eased(_turnEase, (Age - _turnFrom) / _turnOver)) : Turn;

    private Quaternion? Facing => Faces is { } f ? Degrees(f, 0) : null;

    /// <summary>How the whole play looks; null when nobody said.</summary>
    /// <param name="line">For a line without a second end: on somebody it goes the way they looked.</param>
    private Quaternion? Frame(bool line = false)
    {
        var (yaw, pitch, turn) = (Now[(int)Dial.Yaw] + Angle, Now[(int)Dial.Pitch], TurnNow() ?? (line ? Facing : null));
        return yaw == 0 && pitch == 0 ? turn : (turn ?? Quaternion.Identity) * Degrees(yaw, pitch);
    }

    private Vector3 Shift(Part part)
    {
        var own = part.Step.Look;
        return new Vector3(own.Side ?? 0, own.Up ?? 0, own.Ahead ?? 0) * Now[(int)Dial.Size] + new Vector3(Now[(int)Dial.Side], Now[(int)Dial.Up], Now[(int)Dial.Ahead]);
    }

    // No game call tells where a hand is, so the ends of lines and flights use the places of a body, as More Spells does. What plays on
    // somebody goes to the real slot.
    private static Vector3 Body(Slot slot) => slot switch
    {
        Slot.Root => default,
        Slot.HandR or Slot.HandPalmR => new(0.38f, 1.25f, 0.45f),
        Slot.HandL or Slot.HandPalmL => new(-0.38f, 1.25f, 0.45f),
        Slot.Head => new(0, 1.65f, 0),
        Slot.Pelvis => new(0, 0.95f, 0),
        Slot.KneeR => new(0.15f, 0.5f, 0),
        Slot.KneeL => new(-0.15f, 0.5f, 0),
        Slot.FootR => new(0.15f, 0.08f, 0),
        Slot.FootL => new(-0.15f, 0.08f, 0),
        _ => new(0, 1.15f, 0),
    };

    /// <summary>Where an effect of this kind belongs on a body.</summary>
    private static (Slot Slot, float Up) Belongs(FxInfo? info) => info?.Up is { } up ? (Slot.Root, up) : info?.Where switch
    {
        "cast" => (Slot.HandR, 0),
        "aura" or "orb" => (Slot.Root, 1.0f),
        "hit" or "bolt" => (Slot.Root, 1.05f),
        "beam" or "cone" => (Slot.Root, 1.15f),
        _ => (Slot.Root, 0),
    };

    private WorldPosition Point(Spot spot, Slot unsaid, Quaternion facing)
    {
        var at = spot.Now(Age);
        if (spot.Who.IsNone) return at;
        var body = Body(spot.Slot ?? (spot.Offset == default ? unsaid : Slot.Root)) + spot.Offset;
        return Plus(at, Vector3.Transform(body with { Y = 0 }, facing) + new Vector3(0, body.Y, 0));
    }

    /// <summary>The two ends now. Without a second one it is 10 m ahead, where the play looks.</summary>
    internal (WorldPosition A, WorldPosition B) Ends()
    {
        if (To is null)
        {
            var frame = Frame(line: true) ?? Quaternion.Identity;
            var a = Point(From, Slot.HandR, frame);
            return (a, Plus(a, Vector3.Transform(Vector3.UnitZ * Ahead, frame)));
        }
        var way = Way(From.Now(Age), To.Now(Age)) with { Y = 0 };
        return (Point(From, Slot.HandR, Towards(way)), Point(To, Slot.Chest, Towards(-way)));
    }

    private WorldPosition Path(Part part, WorldPosition end, double t)
    {
        var arc = new Vector3(0, (float)((part.Step.Arc ?? 0) * 4 * t * (1 - t)), 0);
        if (Via.Length == 0) return Plus(Between(part.Launch, end, t), arc);
        // a smooth curve through every point, about the same speed all along
        WorldPosition[] p = [part.Launch, .. Via, end];
        var lengths = new double[p.Length];
        for (var i = 1; i < p.Length; i++) lengths[i] = lengths[i - 1] + p[i - 1].DistanceTo(p[i]);
        var at = t * lengths[^1];
        var k = 1;
        while (k < p.Length - 1 && at > lengths[k]) k++;
        var u = (float)Math.Clamp((at - lengths[k - 1]) / Math.Max(lengths[k] - lengths[k - 1], 1e-6), 0, 1);
        var (b, c) = (Way(p[k - 1], p[k]), p[k - 1]);
        var (into, outof) = (k > 1 ? Way(p[k - 2], p[k]) / 2 : b, k < p.Length - 1 ? Way(p[k - 1], p[k + 1]) / 2 : b);
        var (u2, u3) = (u * u, u * u * u);
        return Plus(Plus(c, into * (u3 - 2 * u2 + u) + b * (3 * u2 - 2 * u3) + outof * (u3 - u2)), arc);
    }

    // the share of its way
    private double Flown(Part part) => part.Lands > part.Left ? Math.Clamp((Age - part.Left) / (part.Lands - part.Left), 0, 1) : 1;

    /// <summary>Where a part is and how it is turned.</summary>
    /// <param name="part">The part.</param>
    /// <param name="carried">What plays on somebody is given as a place too, for the drawing side to carry along.</param>
    internal Pose Place(Part part, bool carried = false)
    {
        // A way goes where the play looks, on somebody the way they looked when it started.
        var frame = Frame(line: Moves(part.Step) is { Moving: true });
        var (own, held) = (part.Step.Look, Held(part));
        var (yaw, pitch) = ((own.Yaw ?? 0) + held.Yaw + (float)((own.Spin ?? 0) * (Clock - part.Began)), (part.Info?.Pitch ?? 0) + (own.Pitch ?? 0) + held.Pitch);
        var (shift, way) = (Shift(part), held.Place * (part.Step.Fixed ? 1 : Now[(int)Dial.Size]));
        Quaternion? Turned(Quaternion? f)
        {
            if (yaw == 0 && pitch == 0) return f;
            if (!part.Step.Fixed || held.Yaw == 0) return (f ?? Quaternion.Identity) * Degrees(yaw, pitch);
            // the words of the only effect are in the frame already; its keys add to them, as they do beside others
            var (y, p) = (Now[(int)Dial.Yaw] + Angle, Now[(int)Dial.Pitch]);
            return (f ?? Quaternion.Identity) * Quaternion.Conjugate(Degrees(y, p)) * Degrees(y + yaw, p + pitch);
        }

        if (Flies(part) || part.Info is { Line: true })
        {
            var (a, b) = Ends();
            var toward = Towards(Way(a, b));
            var aside = Vector3.Transform(shift + way, toward);
            var roll = Quaternion.CreateFromAxisAngle(Vector3.UnitZ, -(Angle + (float)((own.Spin ?? 0) * (Clock - part.Began))) * MathF.PI / 180);
            if (!Flies(part)) return new(Plus(a, aside), toward * roll, (float)Math.Max(a.DistanceTo(b), 0.05) / Ahead, null, default, default);
            var t = Flown(part);
            var at = Path(part, b, t);
            var on = t < 0.995 ? Way(at, Path(part, b, t + 0.005)) : Way(Path(part, b, t - 0.005), at);
            return new(Plus(at, aside), Towards(on) * roll, 1, null, default, default);
        }
        // The words of the only effect are the play's and turn all of it. Its keyframed way they leave alone, as the words of one of several do.
        if (!part.Step.Fixed) shift += way;
        Vector3 Apart(Quaternion? look) => part.Step.Fixed ? Vector3.Transform(way, look ?? Quaternion.Identity) : default;
        var looks = TurnNow() ?? Facing;

        var spot = Stands(part);
        if (spot is { Who.IsNone: false })
        {
            var slot = part.Step.Slot ?? spot.Slot;
            var up = 0f;
            if (slot is null && !Raised && own.Up is null && spot.Offset == default) (slot, up) = Belongs(part.Info);
            var offset = shift + spot.Offset + new Vector3(0, up, 0);
            if (!carried) return new(spot.At, Turned(frame), 1, spot, slot ?? Slot.Root, offset);
            var body = Body(slot ?? Slot.Root);
            return new(Plus(spot.Now(Age), Vector3.Transform((body + offset) with { Y = 0 }, frame ?? Quaternion.Identity) + new Vector3(0, body.Y + offset.Y, 0) + Apart(looks)), Turned(frame), 1, null, default, default);
        }
        if (To is null && spot is not null) return new(Plus(spot.Now(Age), Vector3.Transform(shift, frame ?? Quaternion.Identity) + Apart(looks)), Turned(frame), 1, null, default, default);
        // on the way between the ends; without a second one it looks where the play looks, as its line does
        var (from, to) = Ends();
        var faces = To is null ? Frame(line: true) : Turn is not null ? frame : Towards(Way(from, to)) * (frame ?? Quaternion.Identity);
        var apart = Apart(To is null || Turn is not null ? looks : Towards(Way(from, to)));
        return new(Plus(Between(from, to, Along(part)), Vector3.Transform(shift, faces ?? Quaternion.Identity) + apart), Turned(faces), 1, null, default, default);
    }

    private float Along(Part part) => part.Step.Along ?? (Arrived ? 1 : 0);

    /// <summary>The end a part stands at; null for a line, for what flies and for what stands on the way. The far end counts only when it was given.</summary>
    internal Spot? Stands(Part part) => Flies(part) || part.Info is { Line: true } ? null : Along(part) switch { <= 0 => From, >= 1 => To, _ => null };

    /// <summary>Where the play ends, for what comes after it: at the far end of a line, a beam's as well as a bolt's.</summary>
    internal WorldPosition Here()
    {
        if (Arrived || Reaches()) return Ends().B;
        return Plus(From.Now(Age), new(0, Now[(int)Dial.Up], 0));
    }

    // ---- what it says of itself ----

    private bool Crosses => Groups.Any(g => g.Any(Crossing));

    /// <summary>A copy for who asks how it is now. What was said since the last message is in it, and what only smooths the step to it is done: who reads a
    /// value and says it again a little larger, in every tick, gets as far as they said.</summary>
    internal Show Asked(IReadOnlyList<Op> waiting, Func<EntityId, WorldPosition?> where)
    {
        var s = (Show)MemberwiseClone();
        (s.Tracks, s.Now, s.From, s.To, s.Groups) = ([.. Tracks], new float[Dials], From.Copy(), To?.Copy(), [.. Groups.Select(g => g.ToList())]);
        foreach (var op in waiting) s.Apply(op);
        for (var i = 0; i < Dials; i++) s.Tracks[i].Settle();
        if (s._turnOver <= Track.Short) s._turnOver = 0;
        foreach (var spot in new[] { s.From, s.To })
        {
            if (spot is { Placed: false }) spot.Look(where, 0);         // it has not begun yet
            spot?.Settle();
        }
        s.Dialled();
        return s;
    }

    private bool Placed => From.Placed && To is not { Placed: false };

    /// <summary>The look of the whole play. What a step has of its own comes on top of it.</summary>
    internal FxLook Look()
    {
        float Dialled(Dial d) => Now[(int)d];
        return new()
        {
            Tint = TintNow(),
            Size = Dialled(Dial.Size), Speed = Dialled(Dial.Speed), Brightness = Dialled(Dial.Brightness), Count = Dialled(Dial.Count),
            Turn = TurnNow(), Yaw = Dialled(Dial.Yaw), Pitch = Dialled(Dial.Pitch), Spin = Dialled(Dial.Spin),
            Up = Raised || Dialled(Dial.Up) != 0 ? Dialled(Dial.Up) : null, Ahead = Dialled(Dial.Ahead), Side = Dialled(Dial.Side),
            Lifetime = double.IsPositiveInfinity(Lifetime) ? null : Span(Lifetime), FadeOut = FadeOut > 0 ? Span(FadeOut) : null,
        };
    }

    // The tint that was asked for. While steps go from their own colours to it there is no one colour to tell: then it is the one they go to.
    private Color? TintNow()
    {
        var own = Group < Groups.Count && Groups[Group].Any(s => Moves(s) is { Tinted: true } || s.Look.Tint is null && Part.Own(s, Info(s.Name)) is not null);
        var there = own ? 1 - Now[(int)Dial.Default] : 1;
        if (there < 1 / 255f) return null;
        var tint = new Color(Asked(Dial.Red), Asked(Dial.Green), Asked(Dial.Blue));
        return own || Tinted || tint != FxTint.White ? tint : null;

        byte Asked(Dial d) => Byte(1 + (Now[(int)d] - 1) / there);
    }

    /// <summary>Where it is: a bolt on its way, a line at its start, what came after one of them at its far end.</summary>
    internal WorldPosition? Position()
    {
        if (!Placed) return null;
        foreach (var p in Parts) if (Flies(p) && p.Begun) return Path(p, Ends().B, Flown(p));
        if (Arrived) return Ends().B;
        return To is not null || Group < Groups.Count && Groups[Group].Any(Crossing) ? Ends().A : From.Now(Age);
    }

    /// <summary>Both ends; null for what is no line.</summary>
    internal (WorldPosition From, WorldPosition To)? Line() => Placed && (To is not null || Crosses) ? Ends() : null;

    /// <summary>How long until all of it is over, at the speed it has now; <see cref="TimeSpan.MaxValue"/> for what ends when it is told to.</summary>
    internal TimeSpan Rest()
    {
        var speed = Math.Max(Now[(int)Dial.Speed], Slowest);
        double main = 0, after = 0;
        for (var g = Group; g < Groups.Count; g++)
        {
            var longest = 0.0;
            if (g == Group && Parts.Length > 0)
            {
                foreach (var p in Parts)
                    if (!p.Done) longest = Math.Max(longest, !p.Begun ? Whole(p.Step) - (Clock - GroupClock) / speed : Flies(p) ? p.Lands - Age : (p.Ends - Clock) / speed);
            }
            else foreach (var s in Groups[g]) longest = Math.Max(longest, Whole(s));
            if (g < Main) main += longest; else after += longest;
        }
        if (Group < Main) main = Math.Min(main, Math.Max(0, Lifetime - Age));
        return Span(Math.Max(0, Wait) + main + after);

        double Whole(FxStep s)
        {
            var wait = Seconds(s.Look.Delay) / speed;
            if (s.Fly is null) return wait + (Info(s.Name) is { } info ? Length(info, s.Look) / speed : 0);
            if (!Placed) return wait;
            var (a, b) = Ends();
            return wait + Flight(s, a, b);
        }
    }

    private static TimeSpan Span(double seconds) => seconds >= TimeSpan.MaxValue.TotalSeconds ? TimeSpan.MaxValue : TimeSpan.FromSeconds(seconds);

    // ---- look ----

    // Loops that are born at one stroke and stay, or hand over from one sprite to the next in a time of their own: speed does not change how many
    // there are. A test reads it off the block files.
    internal static readonly HashSet<string> Steady = ["aura-chain", "aura-guardians", "aura-swords", "bolt-shard", "ground-silk", "orb-blade"];

    /// <summary>How many sprites a play asks Kiln for. Slower sprites live longer: a loop that kept its birth rate would pile up, and a faster one
    /// would thin out.</summary>
    internal static float Crowd(FxInfo? info, float count, float speed) => info is { Loops: true, Steady: false } && !Steady.Contains(info.Name) ? count * speed : count;

    private static byte Byte(float v) => (byte)Math.Clamp(MathF.Round(v * 255), 0, 255);

    /// <summary>What Kiln is told: the step's own values and the play's together.</summary>
    internal Shades Shade(Part part)
    {
        var (own, held) = (part.Step.Look, Held(part));
        float Dialled(Dial d) => Now[(int)d];
        var speed = (own.Speed ?? 1) * Dialled(Dial.Speed);
        var count = Crowd(part.Info, Limit((own.Count ?? 1) * Dialled(Dial.Count) * held.Count), speed);
        // The play's tint, and of the step's default colour as much as is left: straight from the one to the other. A motion's colour takes the
        // place of the step's.
        var (made, left) = (held.Tint ?? part.Default ?? FxTint.White, Dialled(Dial.Default));
        byte Mixed(Dial d, byte c) => Byte(Dialled(d) + left * (c / 255f - 1));
        var tint = held.Tint is null && own.Tint is { } said ? said : new Color(Mixed(Dial.Red, made.R), Mixed(Dial.Green, made.G), Mixed(Dial.Blue, made.B));
        // The tint's alpha fades sprites and not the light, the brightness fades both. Half of the way each, so sprites fade evenly and dark
        // ones do not turn black, and the light goes with them.
        var half = MathF.Sqrt(Seen(part));
        // A sprite of size 0 is nowhere, and what is nowhere dies for good. So what a motion makes that small keeps a little size and fades instead.
        var size = (own.Size ?? 1) * Dialled(Dial.Size) * held.Size;
        return new(tint with { A = Byte(half * Math.Clamp(size / Smallest, 0, 1)) }, Math.Clamp(size, Smallest, Most), Limit(speed),
            Limit((own.Brightness ?? 1) * Dialled(Dial.Brightness) * held.Brightness) * half, Limit(count));

        static float Limit(float v) => Math.Clamp(v, 0, Most);
    }
}
