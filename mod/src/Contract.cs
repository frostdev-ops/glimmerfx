// SPDX-License-Identifier: MIT
using Kiln;

namespace GlimmerFX;

/// <summary>The library's contract: everything <see cref="Fx"/> does but callbacks, for mods that do not carry our DLL. A play is a number there. Kiln
/// switches a member off for good when it throws, so nothing here may.</summary>
internal sealed class Contract(Func<string?> caller)
{
    private readonly Dictionary<int, (FxPlay Play, string? Owner)> _plays = [];
    private readonly Lock _gate = new();
    private int _last, _tidy = 64;

    internal int Play((string effect, double x, double y, double z) a) => Keep(() => Fx.Play(a.effect, new WorldPosition(a.x, a.y, a.z)));
    internal int PlayOn((string effect, uint who) a) => Keep(() => Fx.Play(a.effect, new EntityId(a.who)));
    internal int Line((string effect, double x, double y, double z, double toX, double toY, double toZ) a) => Keep(() => Fx.Line(a.effect, new WorldPosition(a.x, a.y, a.z), new WorldPosition(a.toX, a.toY, a.toZ)));
    internal int LineFrom((string effect, uint who, double toX, double toY, double toZ) a) => Keep(() => Fx.Line(a.effect, new EntityId(a.who), new WorldPosition(a.toX, a.toY, a.toZ)));
    internal int Between((string effect, uint who, uint whom) a) => Keep(() => Fx.Line(a.effect, new EntityId(a.who), new EntityId(a.whom)));

    internal bool Change((int play, string change) a) => With(a.play, play =>
    {
        var wrong = new List<string>();
        var c = Words.Step("", a.change, WordUse.Look | WordUse.Change, wrong);
        var (motion, moves) = Catalog.FindMotion(c.MotionName, caller());
        if (motion is not null && moves is null) wrong.Add(Catalog.NoSuchMotion(motion));
        Fx.Say(wrong, caller());
        if (moves is not null) play.Give(moves);
        if (c.Pulse > 0) play.Pulse(c.Look, TimeSpan.FromSeconds(c.Pulse), c.Times);
        else if (a.change.Contains("pulse=", StringComparison.OrdinalIgnoreCase)) play.Pulse(new(), TimeSpan.Zero);
        else if (motion is null || Words.Text(c.Look).Length > 0) play.To(c.Look, TimeSpan.FromSeconds(c.Over), c.Ease);
        return true;
    });

    internal bool Move((int play, double x, double y, double z) a) => With(a.play, p => p.Move(new(a.x, a.y, a.z)));
    internal bool MoveLine((int play, double x, double y, double z, double toX, double toY, double toZ) a) => With(a.play, p => p.MoveLine(new WorldPosition(a.x, a.y, a.z), new WorldPosition(a.toX, a.toY, a.toZ)));
    internal bool Stop((int play, int fade) a) => With(a.play, p => { p.Stop(a.fade < 0 ? null : TimeSpan.FromMilliseconds(a.fade)); return true; });
    internal bool See((int play, uint who, bool sees) a) => With(a.play, p => { p.Audience.See(new(a.who), a.sees); return true; });
    internal bool Playing(int play) => With(play, _ => true);

    // how a play is now; empty, false or 0 when it is over
    internal string Look(int play) => With(play, p => p.Look is { } look ? Words.Text(look) : "", "");
    internal (bool known, double x, double y, double z) Position(int play) => With(play, p => p.Position is { } at ? (true, at.X, at.Y, at.Z) : default);
    internal (bool known, double x, double y, double z, double toX, double toY, double toZ) Ends(int play) => With(play, p => p.Ends is var (a, b) ? (true, a.X, a.Y, a.Z, b.X, b.Y, b.Z) : default);
    internal int TimeLeft(int play) => With(play, p => p.TimeLeft is not { } left ? 0 : left == TimeSpan.MaxValue ? -1 : (int)Math.Clamp(Math.Ceiling(left.TotalMilliseconds), 1, int.MaxValue));

    internal bool AddFile(string path) => Safe(() => Fx.AddFile(path), false);

    internal string Find((string where, string tag) a) => Safe(() => string.Join('\n', Fx.Find(a.where, a.tag).Select(i => i.Name)), "");
    internal string Pick((string where, string tag) a) => Safe(() => Fx.Pick(a.where, a.tag), "");
    internal string Info(string name) => Safe(() => Catalog.Json(name), "");

    private int Keep(Func<FxPlay> start) => Safe(() =>
    {
        var play = start();
        if (!play.IsPlaying) return 0;
        lock (_gate)
        {
            if (_plays.Count >= _tidy)
            {
                foreach (var old in _plays.Where(p => !p.Value.Play.IsPlaying).Select(p => p.Key).ToArray()) _plays.Remove(old);
                _tidy = Math.Max(64, _plays.Count * 2);
            }
            _last = _last == int.MaxValue ? 1 : _last + 1;
            _plays[_last] = (play, caller());
            return _last;
        }
    }, 0);

    // A number belongs to the mod that got it.
    private T With<T>(int number, Func<FxPlay, T> act, T otherwise = default!) => Safe(() =>
    {
        (FxPlay Play, string? Owner) found;
        lock (_gate) if (!_plays.TryGetValue(number, out found)) return otherwise;
        return found.Owner == caller() && found.Play.IsPlaying ? act(found.Play) : otherwise;
    }, otherwise);

    private static T Safe<T>(Func<T> act, T otherwise)
    {
        try { return act(); }
        catch (Exception e) { Fx.Say([$"a call of the contract failed: {e.Message}"]); return otherwise; }
    }
}
