// SPDX-License-Identifier: MIT
using System.Globalization;
using System.Numerics;
using Kiln;

namespace GlimmerFX;

/// <summary>One player trying effects: what they look at, with which adjustments, and where in the list. <c>/fx</c> is its text side, the panel
/// (<c>Panel/PanelDesk.cs</c>) its other one: both say the same words to the same object.</summary>
/// <param name="who">The player.</param>
/// <param name="stands">Where somebody stands and how they are turned.</param>
/// <param name="looks">The point somebody looks at, for <c>there</c>; null when nobody knows, and then it is in front of them.</param>
internal sealed class FxTry(EntityId who, Func<EntityId, (WorldPosition At, Quaternion Turn)?> stands, Func<EntityId, WorldPosition?>? looks = null)
{
    internal enum Way { Ahead, OnMe, Line, There, LineThere }

    internal const string Usage = "[effect] [tint=frost size=2 ...] [ahead | there | on me | line | line there] | list [word] | next | previous | repeat | reset | info [effect] | stop";
    private const int ListMost = 40;

    private string _effect = "";
    private readonly List<(string Word, string Value)> _words = [];
    private Way _way;
    private string _filter = "";
    private bool _repeat;
    private FxPlay? _play;
    private double _again = double.NaN;

    /// <summary>The adjustments as text.</summary>
    internal string Adjustments => string.Join(' ', _words.Select(w => $"{w.Word}={w.Value}"));
    internal string Effect => _effect;
    internal Way Where => _way;
    internal FxPlay? Now => _play;
    internal bool Repeats => _repeat;

    /// <summary>Does what a line says. <paramref name="say"/> gets the answer; the return value is what is wrong, null when nothing is.</summary>
    internal string? Do(string line, Action<string> say)
    {
        var words = line.Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries).ToList();
        if (words.Count == 0) { Help(say); return null; }
        switch (words[0].ToLowerInvariant())
        {
            case "help" or "?": Help(say); return null;
            case "list" when words.Count == 2 && words[1].Equals("motions", StringComparison.OrdinalIgnoreCase): return Motions(say);
            case "list": return List(string.Join(' ', words.Skip(1)), say);
            case "stop": _repeat = false; End(); return null;
            case "next": return Step(1, say);
            case "previous" or "prev" or "back": return Step(-1, say);
            case "info": return About(words.Count > 1 ? words[1] : _effect, say);
            case "reset":
                _words.Clear();
                return _effect.Length == 0 ? null : Play(say);
            case "repeat":
                _repeat = words.Count > 1 ? words[1].Equals("on", StringComparison.OrdinalIgnoreCase) : !_repeat;
                say(_repeat ? "again and again; /fx repeat ends it" : "once from now on");
                return _repeat && _effect.Length > 0 ? Play(say) : null;
        }
        // where: "ahead", "there", "on me" and "line" may stand anywhere, they are no words of an effect
        Way? way = null;
        for (var i = words.Count - 1; i >= 0; i--)
            if (Is(i, "line")) { way = way == Way.There ? Way.LineThere : Way.Line; words.RemoveAt(i); }
            else if (Is(i, "there")) { way = way == Way.Line ? Way.LineThere : Way.There; words.RemoveAt(i); }
            else if (Is(i, "ahead")) { way = Way.Ahead; words.RemoveAt(i); }
            else if (i > 0 && Is(i, "me") && Is(i - 1, "on")) { way = Way.OnMe; words.RemoveRange(--i, 2); }
        if (words.Count == 0) { _way = way ?? _way; return _effect.Length == 0 ? "write an effect first: /fx hit-star" : Play(say); }

        if (words[0].Contains('=')) return Change(words, way, say);

        // several effects at once are taken as they are written; the words of a single one can be changed later
        var many = words.Any(w => w.Contains(';') || w.Contains('>'));
        var text = string.Join(' ', words);
        if (Fx.Check(text) is { } wrong) return wrong;
        _way = way ?? (Catalog.Plan(text, []).Groups.Any(g => g.Any(Catalog.Crosses)) ? Way.Line : Way.Ahead);
        _effect = many ? text : words[0];
        _words.Clear();
        if (!many) foreach (var w in words.Skip(1)) Put(w);
        return Play(say);

        bool Is(int i, string word) => words[i].Equals(word, StringComparison.OrdinalIgnoreCase);
    }

    /// <summary>In the server's tick: plays it again when that is wanted.</summary>
    internal void Tick(double now)
    {
        if (!_repeat || _effect.Length == 0) return;
        if (_play is { IsPlaying: true }) { _again = double.NaN; return; }
        if (double.IsNaN(_again)) _again = now + 0.5;       // a breath, so that one is seen to end and the next to begin
        else if (now >= _again && Play(null) is not null) _repeat = false;
    }

    internal void End() { _play?.Stop(); _play = null; }

    private void Put(string word)
    {
        var cut = word.IndexOf('=');
        var name = word[..cut].ToLowerInvariant();
        _words.RemoveAll(w => w.Word == name);
        _words.Add((name, word[(cut + 1)..]));
    }

    private string? Change(List<string> words, Way? way, Action<string> say)
    {
        if (_effect.Length == 0) return "write an effect first: /fx hit-star tint=frost";
        var wrong = new List<string>();
        var change = Words.Step("", string.Join(' ', words), WordUse.Look | WordUse.Start | WordUse.Step | WordUse.Change, wrong);
        if (wrong.Count > 0) return string.Join("\n", wrong);
        if (change.MotionName is { } named && Catalog.FindMotion(named, null).Data is null) return Catalog.NoSuchMotion(named);
        if (change.Pulse > 0) { _play?.Pulse(change.Look, TimeSpan.FromSeconds(change.Pulse), change.Times); return null; }
        foreach (var w in words)
            if (w.Split('=')[0].ToLowerInvariant() is not ("over" or "ease" or "pulse" or "times")) Put(w);
        // A place, a flight, a motion or a time is settled when it starts. Everything else changes what is there.
        var anew = way != null || change.MotionName != null || change.Slot != null || change.Fly != null || change.Arc != null || change.Along != null || change.Look.Delay != null || change.Look.FadeIn != null || change.Look.Radius != null;
        _way = way ?? _way;
        if (anew || _play is not { IsPlaying: true }) return Play(say);
        _play.To(change.Look, TimeSpan.FromSeconds(change.Over), change.Ease);
        say($"{_effect} {Adjustments}");
        return null;
    }

    private string? Play(Action<string>? say)
    {
        if (stands(who) is not { } me) return "this needs a player to stand in front of";
        End();
        _again = double.NaN;
        var many = _effect.Contains(';') || _effect.Contains('>');
        var text = many ? _effect : $"{_effect} {Adjustments}";
        // several effects take no words of a step; a motion is given to the whole of them once they play
        var look = many ? FxLook.From(string.Join(' ', _words.Where(w => w.Word != "motion").Select(w => $"{w.Word}={w.Value}"))) : new();
        var loops = Catalog.Plan(text, []).Groups.Any(g => g.Any(Catalog.Endless));
        var own = _words.Any(w => w.Word == "for");
        look = look with
        {
            Only = _words.Any(w => w.Word == "radius") ? null : [who],      // others have not asked for it
            Lifetime = own ? look.Lifetime : loops ? TimeSpan.FromSeconds(_repeat ? 4 : 60) : null,
        };
        var ahead = Vector3.Normalize(Vector3.Transform(Vector3.UnitZ, me.Turn) with { Y = 0 } + new Vector3(0, 0, 1e-6f));
        WorldPosition At(float metres, float up) => Show.Plus(me.At, ahead * metres + new Vector3(0, up, 0));
        var there = _way is Way.There or Way.LineThere ? looks?.Invoke(who) : null;
        _play = _way switch
        {
            Way.OnMe => Fx.Play(text, who, look),
            Way.Line or Way.LineThere => Fx.Line(text, At(1, 1.4f), there ?? At(11, 1.4f), look),
            Way.There when there is { } point => Fx.Play(text, point, look with { Turn = Fx.Towards(ahead) }),
            _ => Fx.Play(text, At(3, 0), look with { Turn = Fx.Towards(ahead) }),
        };
        if (many && _words.Find(w => w.Word == "motion").Value is { } motion && Catalog.FindMotion(motion, null).Data is { } moves) _play.Give(moves);
        if (say is null) return null;
        var info = many ? null : Fx.Info(_effect);
        say(info is null ? text : $"{text.Trim()}: {info.About}");
        if (info is not null)
            foreach (var (word, value) in _words)
                if (info.Ranges.TryGetValue(word, out var range) && !Fits(range, value)) say($"{word}: {(range.Why is null ? "it was made to look right at " : "")}{range}");
        return null;
    }

    private static bool Fits(FxRange range, string value) => range.Why is null
        && (!float.TryParse(value, NumberStyles.Float, CultureInfo.InvariantCulture, out var n) || (range.Only.Count > 0 ? range.Only.Contains(n) : n >= range.From && n <= range.To));

    private static string? Motions(Action<string> say)
    {
        var names = Catalog.MotionNames;
        if (names.Count == 0) return "no mod here has added a motion";
        foreach (var name in names.Take(ListMost)) say(name);
        if (names.Count > ListMost) say($"and {names.Count - ListMost} more");
        say("play one with an effect: /fx hit-star motion=" + names[0]);
        return null;
    }

    // "mods": what other mods have added
    private IReadOnlyList<FxInfo> Fit(string word) => [.. Fx.All.Where(i => word.Length == 0 || word == "mods" && i.Owner is not null || i.Name.Contains(word, StringComparison.OrdinalIgnoreCase)
        || i.Class.Equals(word, StringComparison.OrdinalIgnoreCase) || i.Where.Equals(word, StringComparison.OrdinalIgnoreCase) || i.Tags.Contains(word, StringComparer.OrdinalIgnoreCase))];

    private string? List(string word, Action<string> say)
    {
        var fit = Fit(word);
        if (fit.Count == 0) return $"nothing has \"{word}\" in its name, kind or tags; kinds are {string.Join(", ", Catalog.Wheres)}";
        _filter = word;
        foreach (var i in fit.Take(ListMost)) say($"{i.Name}: {i.About}");
        if (fit.Count > ListMost) say($"and {fit.Count - ListMost} more; a word makes the list shorter: /fx list frost, /fx list hit");
        return null;
    }

    private string? Step(int by, Action<string> say)
    {
        var fit = Fit(_filter);
        if (fit.Count == 0) return "the list is empty: /fx list";
        var at = fit.ToList().FindIndex(i => i.Name == _effect);
        at = at < 0 ? (by > 0 ? 0 : fit.Count - 1) : (at + by + fit.Count) % fit.Count;
        _effect = fit[at].Name;
        if (_way != Way.OnMe || fit[at].Line) _way = fit[at].Line ? Way.Line : Way.Ahead;
        say($"{at + 1} of {fit.Count}{(_filter.Length > 0 ? $" with \"{_filter}\"" : "")}");
        return Play(say);
    }

    private static string? About(string name, Action<string> say)
    {
        if (name.Length == 0) return "of which one? /fx info hit-star";
        if (Fx.Info(name) is not { } i) return Catalog.NoSuch(name);
        say($"{i.Name}: {i.About}");
        say(FormattableString.Invariant($"{i.Class}{(i.Where.Length > 0 ? ", " + i.Where : "")}, {i.Metres:0.#} m, {(i.Loops ? "until it is stopped" : FormattableString.Invariant($"{i.Seconds:0.#} s"))}{(i.Line ? ", from one point to another" : "")}{(i.Tags.Count > 0 ? "; " + string.Join(", ", i.Tags) : "")}"));
        foreach (var (word, range) in i.Ranges) say($"{word}: {range}");
        foreach (var step in i.Steps) say($"  {step}");
        return null;
    }

    private static void Help(Action<string> say)
    {
        say("/fx hit-star tint=frost size=2 plays it in front of you, for you alone. After it \"on me\", \"there\" (where you look), \"line\" or \"line there\".");
        say("/fx alone opens the panel, where the player's game can show it.");
        say("/fx tint=blood over=1000 changes the one that plays. /fx next, /fx previous, /fx list frost, /fx repeat, /fx reset, /fx info, /fx stop.");
        say("What other mods brought: /fx list mods and /fx list motions.");
        say($"Words: {string.Join(", ", Words.Known(WordUse.Look | WordUse.Start | WordUse.Step | WordUse.Change))}. Colours: #ffd080 or {string.Join(", ", FxTint.All.Keys)}.");
    }
}
