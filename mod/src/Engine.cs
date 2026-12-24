// SPDX-License-Identifier: MIT
using Kiln;

namespace GlimmerFX;

/// <summary>Runs the plays of one side. The server's keeps time, tells the players' games and calls back; a player's game draws.
/// Anything may be asked from any thread: it is written down and taken up at the side's next tick.</summary>
internal sealed class Engine(bool server)
{
    /// <summary>So many plays of one mod at once, on each side. Far more than anybody sees; it stops a mod that starts a loop every tick.</summary>
    internal const int MostPlays = 256;
    private const double MostStep = 0.5, SendEvery = 0.1, LookEvery = 1;

    [ThreadStatic] private static string? t_for;
    /// <summary>The mod whose callback is running on this thread.</summary>
    internal static string? ActingFor => t_for;

    private readonly Lock _gate = new();
    private readonly List<FxPlay> _plays = [];              // changed in the tick only
    private readonly List<FxPlay> _new = [];
    private readonly Queue<byte[]> _notes = new();
    private readonly Queue<(string? Owner, Callback Call, WorldPosition At)> _calls = new();
    private readonly Dictionary<string, int> _counts = [];
    private readonly Dictionary<uint, FxPlay> _copies = []; // on a player's game: the server's plays by their number
    private readonly HashSet<string> _full = [];
    private readonly List<FxPlay> _over = [];
    private readonly Func<EntityId, WorldPosition?> _where = who => Fx.Stage.Where(server, who);
    private double _last = double.NaN, _looked;
    private uint _ids;
    private volatile bool _busy;

    internal bool Server => server;

    /// <summary>Where somebody stands, on this side; null outside its tick.</summary>
    internal Func<EntityId, WorldPosition?> Where => _where;

    /// <summary>How many plays run now, for the tests.</summary>
    internal int Running { get { lock (_gate) return _plays.Count + _new.Count; } }

    internal bool Add(FxPlay play)
    {
        lock (_gate)
        {
            if (play.Show.Owner is { } owner)
            {
                var count = _counts.GetValueOrDefault(owner);
                if (count >= MostPlays)
                {
                    if (_full.Add(owner)) Fx.Warn($"\"{owner}\" has {MostPlays} effects running at once; more are left out until some of them end. One that loops runs until Stop(): is it started again and again?");
                    return false;
                }
                _counts[owner] = count + 1;
            }
            play.Show.Id = ++_ids;
            _new.Add(play);
            _busy = true;
            return true;
        }
    }

    /// <summary>One that was left out all the same keeps the time for what its mod does at its end: a bolt that hurts still hurts when it arrives.</summary>
    internal void Count(FxPlay play)
    {
        lock (_gate)
        {
            (play.Show.Unseen, play.Show.Over) = (true, false);
            _new.Add(play);
            _busy = true;
        }
    }

    /// <summary>For a player's game: a note of the server.</summary>
    internal void Receive(byte[] note) { lock (_gate) { _notes.Enqueue(note); _busy = true; } }

    internal void Call(string? owner, Callback call, WorldPosition at) { lock (_gate) { _calls.Enqueue((owner, call, at)); _busy = true; } }

    /// <summary>Stops what a mod started; null: everything, and at once.</summary>
    internal void StopAll(string? owner)
    {
        FxPlay[] all;
        lock (_gate) all = [.. _plays, .. _new];
        foreach (var play in all) if (owner is null || play.Show.Owner == owner) play.Stop();
    }

    /// <summary>The world is gone, and everything in it.</summary>
    internal void Clear()
    {
        FxPlay[] all;
        lock (_gate)
        {
            all = [.. _plays, .. _new];
            _plays.Clear();
            _new.Clear();
            _notes.Clear();
            _calls.Clear();
            _copies.Clear();
            _counts.Clear();
            _full.Clear();
            _busy = false;
            (_last, _looked) = (double.NaN, 0);
        }
        foreach (var play in all) { play.Show.Over = true; play.Forget(); }
    }

    /// <summary>The library goes: everything ends now, for everybody.</summary>
    internal void Close()
    {
        FxPlay[] all;
        lock (_gate) all = [.. _plays];
        foreach (var play in all) Leave(play);
        Clear();
    }

    private void Leave(FxPlay play)
    {
        play.Show.Over = true;
        try
        {
            if (server && play.Told.Count > 0) Tell(play, Notes.Of(play.Show.Id, new StopOp(-1)), Fx.Wire.Peers());
            else Painter.Drop(play);
        }
        catch (Exception) { }       // no world is left to end it in
    }

    internal void Tick()
    {
        if (!_busy) { _last = double.NaN; return; }         // nothing plays: nothing to do
        var stage = Fx.Stage;
        var now = stage.Now;
        var dt = double.IsNaN(_last) ? 0 : Math.Clamp(now - _last, 0, MostStep);
        _last = now;
        var world = stage.World(server);

        FxPlay[] fresh;
        byte[][] notes;
        (string?, Callback, WorldPosition)[] calls;
        lock (_gate)
        {
            (fresh, notes, calls) = ([.. _new], [.. _notes], [.. _calls]);
            _new.Clear();
            _notes.Clear();
            _calls.Clear();
            _plays.AddRange(fresh);
        }
        foreach (var note in notes) Take(note, world);
        foreach (var (owner, call, at) in calls) Run(owner, "", call, at);

        IReadOnlyList<FxPeer>? peers = null;
        var look = now >= _looked;
        if (look) _looked = now + LookEvery;
        for (var i = 0; i < _plays.Count; i++)          // what a play starts now waits in _new
        {
            var play = _plays[i];
            try
            {
                if (play.World != world) { play.Show.Over = true; Painter.Drop(play); }
                else Step(play, now, play.Started ? dt : 0, look, stage, ref peers);
            }
            catch (Exception e)     // one play ends, the others go on
            {
                Leave(play);
                Fx.Say([$"\"{play.Effect}\" ended early: {e.Message}"], play.Show.Owner);
            }
            if (play.Show.Over) _over.Add(play);
        }
        lock (_gate)
        {
            foreach (var play in _over)
            {
                _plays.Remove(play);
                play.Forget();
                if (play.Show.Copy) _copies.Remove(play.Show.Id);
                else if (!play.Show.Unseen && play.Show.Owner is { } owner && _counts.TryGetValue(owner, out var n))
                {
                    if (n > 1) _counts[owner] = n - 1; else _counts.Remove(owner);
                    if (n <= MostPlays / 2) _full.Remove(owner);
                }
            }
            _over.Clear();
            _busy = _plays.Count + _new.Count + _notes.Count + _calls.Count > 0;
        }
    }

    private void Step(FxPlay play, double now, double dt, bool look, IStage stage, ref IReadOnlyList<FxPeer>? peers)
    {
        var show = play.Show;
        var tells = server && !show.Unseen;
        var first = !play.Started;
        play.Started = true;
        if (look && show.Owner is { } owner && Unloaded(play, owner, stage)) play.Stop();

        // Changes that come one after the other, such as a beam moved in every tick, go out ten times a second and glide in between.
        List<Op>? ops;
        lock (play.Gate)        // somebody may ask it how it is, from another thread
        {
            ops = first || now >= play.SendAt ? play.Take() : null;
            if (ops is not null)
            {
                var often = !first && now - play.SentAt < 3 * SendEvery;
                (play.SentAt, play.SendAt) = (now, now + SendEvery);
                for (var i = 0; i < ops.Count; i++)
                {
                    if (often) ops[i] = ops[i] switch
                    {
                        ChangeOp { Over: 0 } c => c with { Over = (float)SendEvery, Ease = FxEase.Linear },
                        MoveOp { Over: 0 } m => m with { Over = (float)SendEvery, Ease = FxEase.Linear },
                        _ => ops[i],
                    };
                    show.Apply(ops[i]);
                }
            }
            // Asked once, before anybody is told of it: it has to be the same way in every game.
            if (server && show.Unturned && play.Told.Count == 0) show.Faces = stage.Facing(show.From.Who);
        }
        // a new play is told as it was asked for, before its time begins
        if (tells && first && !show.Over) Reveal(play, peers ??= Fx.Wire.Peers(), _where);
        else if (tells && ops is not null) foreach (var op in ops) Tell(play, Notes.Of(show.Id, op), peers ??= Fx.Wire.Peers());

        var main = show.MainOver;
        if (!show.Over)
        {
            show.Blind = !server && !stage.Sees;
            lock (play.Gate) show.Advance(dt, _where);
            if (show.Lost && tells) Tell(play, Notes.Of(show.Id, new StopOp(-1)), peers ??= Fx.Wire.Peers());
        }
        if (!server && !show.Unseen) Painter.Draw(play, now, stage);
        show.Ended.Clear();
        if (show.MainOver && !main) foreach (var call in play.Calls()) Run(show.Owner, show.Effect, call, show.Here());
        if (tells && look && !first && !show.Over) Reveal(play, peers ??= Fx.Wire.Peers(), _where);
    }

    private static bool Unloaded(FxPlay play, string owner, IStage stage)
    {
        if (!stage.Loaded(owner)) return true;
        var now = stage.Load(owner);
        play.Mod ??= now;
        return !ReferenceEquals(play.Mod, now);
    }

    // ---- the server and the players ----

    /// <summary>Tells everybody who should see it and has not got it yet: at its start, and once a second those who joined or came near.</summary>
    private static void Reveal(FxPlay play, IReadOnlyList<FxPeer> peers, Func<EntityId, WorldPosition?> where)
    {
        var show = play.Show;
        byte[]? note = null;
        WorldPosition? a = null, b = null;
        play.Told.RemoveWhere(id => !peers.Any(p => p.Id == id));
        foreach (var peer in peers)
        {
            var told = play.Told.Contains(peer.Id);
            if (!play.Audience.Sees(peer.Player))
            {
                if (told && play.Told.Remove(peer.Id)) Fx.Send(peer, Notes.Of(show.Id, new StopOp(-1)));
                continue;
            }
            if (told) continue;
            if (play.Audience.Radius >= 0)
            {
                a ??= show.From.Placed ? show.From.Now(show.Age) : where(show.From.Who);
                b ??= show.To is { } to ? to.Placed ? to.Now(show.Age) : where(to.Who) : a;
                bool Near(WorldPosition? p) => p is { } q && peer.At is { } at && at.DistanceTo(q) <= play.Audience.Radius;
                if (!(peer.Here && peer.At is null) && !Near(a) && !Near(b)) continue;
            }
            // A joined game checks that it means the same person, so it is told where they are.
            lock (play.Gate) foreach (var spot in new[] { show.From, show.To }) if (spot is { Placed: false }) spot.Look(where, 0);
            Fx.Send(peer, note ??= Notes.Of(show));
            play.Told.Add(peer.Id);
        }
    }

    private static void Tell(FxPlay play, byte[] note, IReadOnlyList<FxPeer> peers)
    {
        foreach (var peer in peers) if (play.Told.Contains(peer.Id)) Fx.Send(peer, note);
    }

    private void Take(byte[] note, uint world)
    {
        try
        {
            var (id, show, op) = Notes.Read(note);
            if (show is not null)
            {
                var play = new FxPlay(this, show, new(), world) { Effect = show.Groups.FirstOrDefault()?.FirstOrDefault()?.Name ?? "" };
                foreach (var name in show.Groups.SelectMany(g => g).Select(s => s.Name).Where(n => show.Info(n) is null)) Fx.Say([$"the server plays \"{name}\", which this version of the library does not have"]);
                if (_copies.Remove(id, out var old)) old.Show.Over = true;
                _copies[id] = play;
                lock (_gate) _plays.Add(play);
            }
            else if (op is not null && _copies.TryGetValue(id, out var play)) play.Do(op);
            else if (id == 0) Fx.Say(["the server has a newer version of the library; some of its effects are not shown"]);
        }
        // a broken note costs what it was about, not what came with it
        catch (Exception e) { Fx.Say([$"a message of the server could not be read: {e.Message}"]); }
    }

    // ---- callbacks ----

    private static void Run(string? owner, string effect, Callback call, WorldPosition at)
    {
        var outer = t_for;
        t_for = owner;
        try { call.Run(at); }
        catch (Exception e) { Fx.Warn($"{(owner is null ? "a mod" : $"\"{owner}\"")} failed in what it does after \"{effect}\": {e}"); }
        finally { t_for = outer; call.Drop(); }
    }
}
