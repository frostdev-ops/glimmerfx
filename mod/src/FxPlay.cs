// SPDX-License-Identifier: MIT
using Kiln;

namespace GlimmerFX;

/// <summary>Who sees a play of the server.</summary>
internal sealed class Audience
{
    private readonly Lock _gate = new();
    private HashSet<EntityId>? _only, _except;
    internal float Radius = 120;

    internal void Take(FxLook look)
    {
        lock (_gate)
        {
            if (look.Radius is { } r && !float.IsNaN(r)) Radius = r;
            if (look.Only is { } only) _only = [.. only];
            if (look.Except is { } except) _except = [.. except];
        }
    }

    /// <summary>The look with who sees it.</summary>
    internal FxLook Give(FxLook look) { lock (_gate) return look with { Radius = Radius, Only = _only?.ToArray(), Except = _except?.ToArray() }; }

    internal void See(EntityId who, bool sees) { lock (_gate) (sees ? _only ??= [] : _except ??= []).Add(who); }

    internal bool Sees(EntityId who) { lock (_gate) return _only?.Contains(who) != false && _except?.Contains(who) != true; }
}

/// <summary>One play. Keep it to change or stop it, let go of it otherwise. Any thread; every call takes hold at the next tick.</summary>
public sealed class FxPlay
{
    private readonly Engine _engine;
    internal readonly Lock Gate = new();              // what is said and asked, and the Show while its tick changes it
    private readonly List<Op> _ops = [];
    private readonly List<Callback> _calls = [];
    private volatile bool _stopped;

    internal readonly Show Show;
    internal readonly Audience Audience;
    internal readonly uint World;
    internal readonly HashSet<ulong> Told = [];     // the players' games that have it
    internal double SendAt, SentAt = double.NegativeInfinity;
    internal bool Started;
    internal bool LeftOut;                          // its mod had too many
    internal object? Mod;                           // the load of the mod that asked: a mod that is loaded again is another one

    internal FxPlay(Engine engine, Show show, Audience audience, uint world) => (_engine, Show, Audience, World) = (engine, show, audience, world);

    /// <summary>What was asked for.</summary>
    public string Effect { get; internal init; } = "";

    /// <summary>False once it is over or stopped, or when it never started because its name is wrong. Counted from its length, so it is right on a
    /// server too, which draws nothing.</summary>
    public bool IsPlaying => !_stopped && !Show.Over && !Show.Unseen && World == Fx.Stage.World(_engine.Server);

    /// <summary>Changes what you name, now: <c>glow.Set(new() { Tint = FxTint.Fire })</c>. Everything else stays as it is. A tint
    /// reaches all of a sequence with a name; in a text with several effects, one that has a tint in the text keeps it. <see cref="FxLook.Delay"/> and
    /// <see cref="FxLook.FadeIn"/> are for the start alone; here they do nothing.</summary>
    public FxPlay Set(FxLook change) => To(change, TimeSpan.Zero, FxEase.Linear);

    /// <summary>The same, gradually. Every player's game computes the way there itself.</summary>
    public FxPlay To(FxLook change, TimeSpan over, FxEase ease = FxEase.Soft)
    {
        if (change is null) return this;
        var (mask, values) = Show.Read(change);
        Audience.Take(change);
        Do(new ChangeOp(mask, values, change.Turn, (float?)change.Lifetime?.TotalSeconds, (float?)change.FadeOut?.TotalSeconds, (float)Show.Seconds(over), ease));
        return this;
    }

    /// <summary>Swings to these values and back: <c>glow.Pulse(new() { Brightness = 1.6f }, every: TimeSpan.FromSeconds(1))</c>.</summary>
    /// <param name="to">The values at the height of a pulse.</param>
    /// <param name="every">From one pulse to the next. A pulse takes the place of the last one; <see cref="TimeSpan.Zero"/> ends it.</param>
    /// <param name="times">How many; 0 is for ever.</param>
    public FxPlay Pulse(FxLook to, TimeSpan every, int times = 0)
    {
        var (mask, values) = Show.Read(to ?? new());
        Do(new PulseOp(mask, values, (float)Show.Seconds(every), Math.Max(0, times)));
        return this;
    }

    /// <summary>To another place, at once or gradually. A line keeps its way and its length. Call it as often as you like: it glides from one place to
    /// the next.</summary>
    /// <returns>False for one that is over, or that plays on somebody: it follows them.</returns>
    public bool Move(WorldPosition to, TimeSpan over = default, FxEase ease = FxEase.Linear)
    {
        FxPlace place = to;
        if (!IsPlaying || place.Nowhere || !Show.From.Who.IsNone) return false;
        Spot? end = null;
        if (Show.To is { } old)
        {
            if (!old.Who.IsNone) return false;
            end = new(Show.Plus(to, Show.Way(Show.From.At, old.At)));
        }
        Do(new MoveOp(new(place), end, (float)Show.Seconds(over), ease));
        return true;
    }

    /// <summary>Gives a running play a motion of your own: from now on the whole play follows its keys, in the place of any <c>motion=</c> of its steps.
    /// An empty <see cref="FxMotion"/> ends it. Its time starts now.</summary>
    /// <returns>False for one that is over, or for a motion with something wrong in it.</returns>
    // behind Move(WorldPosition), so that play.Move(new(x, y, z)) still means a place
    [System.Runtime.CompilerServices.OverloadResolutionPriority(-1)]
    public bool Move(FxMotion motion)
    {
        if (!IsPlaying || motion is null) return false;
        var wrong = new List<string>();
        if (GlimmerFX.Motion.Of(motion, wrong) is { } made) Give(made);
        Fx.Say(wrong, Show.Owner);
        return wrong.Count == 0;
    }

    /// <summary>A motion that is checked already, for <c>motion=</c> in a change.</summary>
    internal void Give(Motion motion) => Do(new MotionOp(motion));

    /// <summary>Other ends for a line, as often as you like: a beam to where somebody aims.</summary>
    /// <returns>False for one that is over, or that is no line.</returns>
    public bool MoveLine(FxPlace from, FxPlace to)
    {
        if (!IsPlaying || from.Nowhere || to.Nowhere || Show.To is null) return false;
        Do(new MoveOp(new(from), new(to), 0, FxEase.Linear));
        return true;
    }

    // ---- how it is now ----

    /// <summary>How it looks at this moment, also in the middle of a change or a pulse; null when it is not <see cref="IsPlaying"/>. It has everything you
    /// can set, and what you said a moment ago counts already: <c>glow.Set(new() { Size = glow.Look?.Size * 1.1f })</c>. <see cref="FxLook.Tint"/>,
    /// <see cref="FxLook.Turn"/>, <see cref="FxLook.Up"/>, <see cref="FxLook.Lifetime"/> and <see cref="FxLook.FadeOut"/> are null when nobody gave one,
    /// so there is no tint while a sequence or a fire wears its own colours; on the way from them it is the tint they go to. What a step of a sequence has of its own
    /// comes on top; how far it has faded or spun is not in it.</summary>
    public FxLook? Look => Ask(s => _engine.Server ? Audience.Give(s.Look()) : s.Look());

    /// <summary>Where it is at this moment: the place it was given or moved to, where somebody stands, a bolt on its way, the start of a line, and for
    /// what came after a bolt or a line the far end. <see cref="FxLook.Up"/>, <see cref="FxLook.Ahead"/> and <see cref="FxLook.Side"/> are not in it. Null
    /// when it is not <see cref="IsPlaying"/>, or while nobody knows where whoever it plays on stands.</summary>
    public WorldPosition? Position => Ask<WorldPosition?>(s => s.Position());

    /// <summary>Both ends of a line or a flight at this moment, at the hand and the chest of somebody; null for what is no line, and when
    /// <see cref="Position"/> is.</summary>
    public (WorldPosition From, WorldPosition To)? Ends => Ask<(WorldPosition From, WorldPosition To)?>(s => s.Line());

    /// <summary>How long until it is over, with what comes after it (<see cref="Then(string)"/>), if its speed stays as it is.
    /// <see cref="TimeSpan.MaxValue"/> for what runs until <see cref="Stop"/>; null when it is not <see cref="IsPlaying"/>.</summary>
    public TimeSpan? TimeLeft => Ask<TimeSpan?>(s => s.Rest());

    private T? Ask<T>(Func<Show, T?> what)
    {
        lock (Gate)
        {
            if (!IsPlaying) return default;
            var now = Show.Asked(_ops, _engine.Where);
            if (_engine.Server && now.Unturned && Told.Count == 0) now.Faces = Fx.Stage.Facing(now.From.Who);
            return what(now);
        }
    }

    /// <summary>What plays when this is over, where it ended: <c>Fx.Fly("bolt-star", a, b).Then("hit-star")</c>. It takes over this one's look, its
    /// tint too; its own words win. Say it right after you start the play. Several of them start together.</summary>
    public FxPlay Then(string effect)
    {
        var wrong = new List<string>();
        var plan = Catalog.Plan(effect ?? "", wrong, Show.Owner);
        Fx.Say(wrong, Show.Owner);
        var own = new FxStep("") { Look = plan.Own };
        if (plan.Groups.Length > 0) Do(new ThenOp([.. plan.Groups.Select((g, i) => g.Select(s => s.In(i == 0 ? own : own with { Look = own.Look with { Delay = null } })).ToArray())]));
        return this;
    }

    /// <summary>Calls you when this is over, with the place: a bolt has arrived, a sequence has ended. In the server's tick, or in the client's for a
    /// play of a client. It comes on time even when the effect's name is wrong, so what your mod does at that moment never depends on a picture. Not
    /// after <see cref="Stop"/>, not when whoever it plays on is gone, and not when the world closes.</summary>
    public FxPlay Then(Action<WorldPosition> call)
    {
        if (call is null || _stopped) return this;
        lock (Gate)
        {
            // one too many of its mod: it is not shown, but it ends when it would have ended
            if (LeftOut && Show.Over && !Show.Unseen && Show.Finite) _engine.Count(this);
            if (!Show.MainOver && !Show.Over) { _calls.Add(new(call)); return this; }
        }
        if (!Show.Lost) _engine.Call(Show.Owner, new(call), Show.Here());       // it is over already
        return this;
    }

    /// <summary>Ends it: what has not started never starts.</summary>
    /// <param name="fade">How long it takes to go out. Without it, the way the effect was made; <see cref="TimeSpan.Zero"/>: gone at once. Said again
    /// while it goes out, a shorter time counts.</param>
    public void Stop(TimeSpan? fade = null)
    {
        if (_stopped && fade is null) return;
        _stopped = true;
        Do(new StopOp(fade is { } f ? (float)Show.Seconds(f) : -1), last: true);
    }

    internal void Do(Op op, bool last = false)
    {
        lock (Gate)
        {
            if (_stopped && !last) return;
            // Only the last of what is asked for in between two sends counts, of each kind and for each value.
            var at = _ops.Count - 1;
            while (at >= 0 && Apart(_ops[at], op)) at--;
            if (at >= 0 && Instead(_ops[at], op) is { } both) _ops[at] = both;
            else _ops.Add(op);
            if (last) SendAt = 0;
        }
    }

    // Two that do not touch each other, so that it does not matter which one comes first: a place and a look, a size and a tint.
    private static bool Apart(Op a, Op b) => (a, b) switch
    {
        (ChangeOp was, ChangeOp now) => !(was.Over == 0 && now.Over == 0) && (was.Mask & now.Mask) == 0 && (was.Turn is null || now.Turn is null)
            && (was.Lifetime is null || now.Lifetime is null) && (was.FadeOut is null || now.FadeOut is null),
        _ => a.GetType() != b.GetType(),
    };

    // One that says what two say that came at the same moment; null when it takes both, as a jump that something glides on from.
    private static Op? Instead(Op a, Op b)
    {
        switch (a, b)
        {
            case (MoveOp was, MoveOp now) when was.Over > 0 || now.Over == 0: return was.To is null || now.To is not null ? now : null;
            case (PulseOp, PulseOp):
            case (MotionOp, MotionOp): return b;
            case (ChangeOp { Over: 0 } was, ChangeOp { Over: 0 } now):
                var values = (float[])was.Values.Clone();
                for (var i = 0; i < Show.Dials; i++) if ((now.Mask >> i & 1) != 0) values[i] = now.Values[i];
                return now with { Mask = was.Mask | now.Mask, Values = values, Turn = now.Turn ?? was.Turn, Lifetime = now.Lifetime ?? was.Lifetime, FadeOut = now.FadeOut ?? was.FadeOut };
            case (ChangeOp { Over: > 0 } was, ChangeOp now) when (was.Mask & ~now.Mask) == 0 && (was.Turn is null || now.Turn is not null):
                return now with { Lifetime = now.Lifetime ?? was.Lifetime, FadeOut = now.FadeOut ?? was.FadeOut };
            default: return null;
        }
    }

    /// <summary>What was asked for since the last time; null for nothing.</summary>
    internal List<Op>? Take()
    {
        if (_ops.Count == 0) return null;       // read without the lock: what comes in this very moment waits for the next tick
        lock (Gate)
        {
            List<Op> ops = [.. _ops];
            _ops.Clear();
            return ops;
        }
    }

    internal void Forget()
    {
        lock (Gate)
        {
            foreach (var call in _calls) call.Drop();
            _calls.Clear();
        }
    }

    /// <summary>Who waits for the end of this play; asked once.</summary>
    internal List<Callback> Calls()
    {
        lock (Gate)
        {
            List<Callback> calls = _stopped ? [] : [.. _calls];
            if (_stopped) foreach (var call in _calls) call.Drop();
            _calls.Clear();
            return calls;
        }
    }
}
