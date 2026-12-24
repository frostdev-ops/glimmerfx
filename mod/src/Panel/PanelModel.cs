// SPDX-License-Identifier: MIT
// What the open panel knows and does, without a window: the page draws it and calls it, the game's side sends what it wants to say. It holds no
// logic of its own about playing: every button is a line for FxTry on the server.
using System.Globalization;
using Kiln;

namespace GlimmerFX;

/// <summary>One knob: its word in a line, the steps on its track and where it starts.</summary>
internal sealed record Knob(string Word, float Start, float Least, float Most, float Fine, float[] Steps);

internal sealed class PanelModel
{
    /// <summary>The knobs, top to bottom. There is none for how long a line is and none that promises anything about the light's time: Kiln cannot
    /// change either while an effect runs.</summary>
    internal static readonly Knob[] Knobs =
    [
        new("size", 1, 0.05f, 16, 0.05f, [0.25f, 0.35f, 0.5f, 0.7f, 0.85f, 1, 1.25f, 1.5f, 2, 3, 4]),
        new("speed", 1, 0.05f, 16, 0.05f, [0.25f, 0.35f, 0.5f, 0.7f, 0.85f, 1, 1.25f, 1.5f, 2, 3, 4]),
        new("brightness", 1, 0, 16, 0.05f, [0.25f, 0.35f, 0.5f, 0.7f, 0.85f, 1, 1.25f, 1.5f, 2, 3, 4]),
        new("count", 1, 0, 16, 0.05f, [0.25f, 0.35f, 0.5f, 0.7f, 0.85f, 1, 1.25f, 1.5f, 2, 3, 4]),
        new("up", 0, -20, 50, 0.1f, [-1, -0.5f, 0, 0.5f, 1, 1.5f, 2, 3, 4, 6, 8]),
    ];

    /// <summary>Rows of <see cref="Place"/>: every kind the library knows, and the sequences, which have none.</summary>
    internal const string Sequences = "seq";
    internal const int MostMixes = 12;
    /// <summary>A knob is sent once it has been left alone this long, or an effect of a second would start anew with every step.</summary>
    internal const double Quiet = 0.2;

    private readonly object _gate = new();
    private readonly Queue<string> _say = new();
    private readonly float[] _values = [.. Knobs.Select(k => k.Start)];
    /// <summary>The knobs as the server has them.</summary>
    private readonly float[] _told = [.. Knobs.Select(k => k.Start)];
    private uint _asked;
    private double _changed = double.NaN;
    private bool _anew;
    private string _more = "", _before = "";
    private IReadOnlyList<FxInfo>? _shown;

    internal string Place { get; private set; } = "";
    internal string Element { get; private set; } = "";
    internal string Effect { get; private set; } = "";
    /// <summary>A name or <c>#rrggbb</c>; empty: the effect's own colours.</summary>
    internal string Tint { get; private set; } = "";
    /// <summary>A mod's motion the effect follows; empty: none.</summary>
    internal string Motion { get; private set; } = "";
    internal FxTry.Way Where { get; private set; }
    internal bool Repeats { get; private set; }
    internal bool Playing { get; private set; }
    /// <summary>What was wrong with the last thing asked; the page shows it at the bottom, before <see cref="Note"/>.</summary>
    internal string Wrong { get; private set; } = "";
    /// <summary>What the last button did.</summary>
    internal string Note { get; set; } = "";
    /// <summary>The player's own colours, the newest last.</summary>
    internal List<Color> Mixes { get; } = [];
    /// <summary>The colour picker is open, with this colour.</summary>
    internal Color? Mixing { get; private set; }
    /// <summary>The list should bring the chosen effect into view.</summary>
    internal bool Reveal { get; set; }
    /// <summary>The colours changed and want to be kept.</summary>
    internal bool Unsaved { get; set; }

    /// <summary>The page is drawn on another thread than the game ticks on.</summary>
    internal object Gate => _gate;

    internal FxInfo? Info => Effect.Length == 0 || Many ? null : Fx.Info(Effect);
    /// <summary>Somebody wrote several effects into one line in chat. The panel can play that again and tint it, and takes it along as it is.</summary>
    internal bool Many => Effect.Contains(';') || Effect.Contains('>');
    /// <summary>What is thrown is shown flying: from me to where I look, as fast as <c>Fx.Fly</c>.</summary>
    internal bool Flies => Info is { Where: "bolt" } && Where is FxTry.Way.Line or FxTry.Way.LineThere && !_more.Contains("fly=");
    private const string Flight = "fly=20";
    /// <summary>Words from chat that the panel has no knob for.</summary>
    internal string More => _more;
    internal bool AllAtStart => Tint.Length == 0 && Motion.Length == 0 && _more.Length == 0 && Knobs.Select((k, i) => _values[i] == k.Start).All(b => b);

    // ---- the list ----

    private IReadOnlyList<FxInfo> _all = [];

    /// <summary>The places and the elements that have an effect.</summary>
    internal IReadOnlyList<string> Places { get; private set; } = [];
    internal IReadOnlyList<string> Elements { get; private set; } = [];
    /// <summary>The motions that mods have added.</summary>
    internal IReadOnlyList<string> Motions { get; private set; } = [];

    /// <summary>Reads the list. Once each time the panel opens: another mod may have brought effects since.</summary>
    internal void Refresh()
    {
        (_all, _shown, Motions) = (Fx.All, null, Catalog.MotionNames);
        Places = [.. _all.Select(PlaceOf).Distinct().OrderBy(Order)];
        Elements = [.. FxTint.All.Keys.Where(t => _all.Any(i => i.Tags.Contains(t)))];
    }

    /// <summary>The row for a mod's effects that do not say what they are for.</summary>
    internal const string Own = "own";
    internal static string PlaceOf(FxInfo i) => i.Where.Length > 0 ? i.Where : i.Owner is not null && i.Steps.Count == 0 ? Own : Sequences;
    private static int Order(string place) => Array.IndexOf(Catalog.Wheres, place) is >= 0 and var at ? at : Catalog.Wheres.Length + (place == Own ? 0 : 1);

    /// <summary>The effects that fit both filters, by place and then by name.</summary>
    internal IReadOnlyList<FxInfo> Shown => _shown ??= [.. _all.Where(i => (Place.Length == 0 || PlaceOf(i) == Place) && (Element.Length == 0 || i.Tags.Contains(Element)))
        .OrderBy(i => Order(PlaceOf(i))).ThenBy(i => i.Name, StringComparer.Ordinal)];

    internal void Filter(string? place = null, string? element = null)
    {
        (Place, Element, _shown) = (place ?? Place, element ?? Element, null);
        Reveal = true;
    }

    // ---- what the buttons do ----

    /// <summary>Another effect. Colour and knobs stay as they are: so one compares effects with each other.</summary>
    internal void Choose(string effect)
    {
        var line = Fx.Info(effect) is { } to && (to.Line || to.Where == "bolt");
        if (line != (Where is FxTry.Way.Line or FxTry.Way.LineThere)) Where = line ? FxTry.Way.LineThere : FxTry.Way.Ahead;
        if (Many) _more = "";
        Effect = effect;
        Play();
    }

    /// <summary>The next one of the list, or the one before.</summary>
    internal void Step(int by)
    {
        if (Shown.Count == 0) return;
        var at = Shown.ToList().FindIndex(i => i.Name == Effect);
        at = at < 0 ? (by > 0 ? 0 : Shown.Count - 1) : (at + by + Shown.Count) % Shown.Count;
        Reveal = true;
        Choose(Shown[at].Name);
    }

    internal void Play()
    {
        if (Effect.Length == 0) return;
        if (Many)
        {
            // the server still has the line that was typed; what was taken away goes with a reset
            if (_anew) Say("reset");
            Say(Words.Length == 0 ? Way : $"{Words} {Way}");
        }
        else Say($"{Written}{(Flies ? " " + Flight : "")} {Way}");
        Settled();
    }

    internal void Stop()
    {
        Settled();
        (Repeats, Playing) = (false, false);
        Say("stop");
    }

    internal void Repeat(bool on)
    {
        if (Unsent) Play();
        Repeats = on;
        Say(on ? "repeat on" : "repeat off");
    }

    internal void Put(FxTry.Way where)
    {
        Where = where;
        if (Effect.Length > 0) Play();
    }

    internal void Reset()
    {
        Settled();
        for (var i = 0; i < Knobs.Length; i++) _values[i] = Knobs[i].Start;
        (Tint, Motion, _more, Mixing) = ("", "", "", null);
        if (Effect.Length == 0 || Many) Say("reset"); else Play();
    }

    /// <summary>Another motion, or none: the effect starts anew with it.</summary>
    internal void Move(string motion, double now)
    {
        if (Motion == motion) return;
        (Motion, _anew, _changed) = (motion, true, now);
    }

    internal float this[Knob knob] => _values[Array.IndexOf(Knobs, knob)];

    internal void Turn(Knob knob, float value, double now)
    {
        value = MathF.Round(Math.Clamp(value, knob.Least, knob.Most), 2);
        if (this[knob] == value) return;
        _values[Array.IndexOf(Knobs, knob)] = value;
        // height 0 is not the same as no height: on somebody an effect has one of its own
        _anew |= knob.Start == 0 && value == 0;
        _changed = now;
    }

    /// <summary>A small step. Where only a few values look right it goes from one to the next of them.</summary>
    internal void Turn(Knob knob, int by, double now)
    {
        var (value, only) = (this[knob], Info?.Ranges.GetValueOrDefault(knob.Word)?.Only ?? []);
        if (only.Count > 0)
        {
            var next = by > 0 ? only.Where(o => o > value).DefaultIfEmpty(value).Min() : only.Where(o => o < value).DefaultIfEmpty(value).Max();
            Turn(knob, next, now);
            return;
        }
        // to the next line of the fine scale, also from a value between two
        var lines = value / knob.Fine;
        Turn(knob, (by > 0 ? MathF.Floor(lines + 0.01f) + 1 : MathF.Ceiling(lines - 0.01f) - 1) * knob.Fine, now);
    }

    internal void Dye(string tint, double now)
    {
        if (Tint == tint) return;
        _anew |= tint.Length == 0;      // a colour can be changed while it plays, but not taken away
        (Tint, _changed) = (tint, now);
    }

    // ---- colours of one's own ----

    internal static string Hex(Color c) => $"#{c.R:x2}{c.G:x2}{c.B:x2}";

    internal void Mix()
    {
        _before = Tint;
        Mixing = FxTint.Read(Tint) ?? (Info is { Tags: [var tag, ..] } && FxTint.Read(tag) is { } own ? own : FxTint.Blue);
    }

    internal void Mix(Color c, double now)
    {
        if (Mixing is null) return;
        Mixing = c;
        Dye(Hex(c), now);
    }

    /// <summary>Keeps the mixed colour. The oldest goes when there is no room.</summary>
    internal void Keep(double now)
    {
        if (Mixing is not { } c) return;
        Mixing = null;
        Dye(Hex(c), now);
        if (Mixes.Any(m => Hex(m) == Hex(c))) return;
        Mixes.Add(c);
        if (Mixes.Count > MostMixes) Mixes.RemoveAt(0);
        Unsaved = true;
    }

    internal void Drop(double now)
    {
        Mixing = null;
        Dye(_before, now);
    }

    /// <summary>Whether the colour in the picker was one of the player's own when it opened.</summary>
    internal bool CanForget => Mixing is not null && Mixes.Any(m => Hex(m) == _before);

    internal void Forget(double now)
    {
        Unsaved |= Mixes.RemoveAll(m => Hex(m) == _before) > 0;
        Mixing = null;
        Dye("", now);
    }

    // ---- to and from the server ----

    /// <summary>A knob was turned and the server does not know it yet.</summary>
    internal bool Unsent => !double.IsNaN(_changed);
    private void Settled()
    {
        (_changed, _anew, Note) = (double.NaN, false, "");
        _values.CopyTo(_told, 0);
    }

    private void Say(string line) => _say.Enqueue(line);

    private static string Text(float v) => v.ToString("0.##", CultureInfo.InvariantCulture);

    /// <summary>The adjustments that differ from how the effect was made.</summary>
    internal string Words => string.Join(' ', new[] { Tint.Length > 0 ? "tint=" + Tint : "", Motion.Length > 0 ? "motion=" + Motion : "" }.Concat(Knobs.Select((k, i) => _values[i] == k.Start ? "" : $"{k.Word}={Text(_values[i])}")).Append(_more).Where(w => w.Length > 0));

    /// <summary>What <c>Fx.Play</c> takes: the effect with its adjustments.</summary>
    internal string Written => Words.Length == 0 ? Effect : $"{Effect} {Words}";

    private string Way => Where switch { FxTry.Way.OnMe => "on me", FxTry.Way.Line => "line", FxTry.Way.There => "there", FxTry.Way.LineThere => "line there", _ => "ahead" };

    /// <summary>What is to be sent now, with its number.</summary>
    internal IReadOnlyList<PanelAsk> Due(double now)
    {
        if (Unsent && now - _changed >= Quiet)
        {
            if (Effect.Length == 0) Settled();
            else if (_anew) Play();
            else
            {
                var turned = Knobs.Where((k, i) => _values[i] != _told[i]).Select(k => $"{k.Word}={Text(this[k])}");
                Say(string.Join(' ', Tint.Length > 0 ? turned.Prepend("tint=" + Tint) : turned) + " over=150");
                Settled();
            }
        }
        if (_say.Count == 0) return [];
        var due = _say.Select(line => new PanelAsk(++_asked, line)).ToArray();
        _say.Clear();
        return due;
    }

    /// <summary>The question that ends it. What was not sent yet is not sent any more.</summary>
    internal PanelAsk Closed()
    {
        _say.Clear();
        Settled();
        (Repeats, Playing, Mixing, Wrong) = (false, false, null, "");
        return new(++_asked, null);
    }

    /// <summary>What the server says. While it has not heard the last question yet, only what is not in the player's hands counts.</summary>
    internal void Hear(PanelState s)
    {
        if (s.Open) _asked = s.Number;      // it begins, perhaps on another server than the last time
        if (s.Number < _asked || _say.Count > 0) return;
        (Playing, Repeats, Wrong) = (s.Playing, s.Repeats, s.Wrong);
        if (Unsent) return;
        if (s.Effect != Effect) (Effect, Reveal) = (s.Effect, true);
        if (s.Effect.Length > 0) Where = s.Where;
        Read(s.Words);
    }

    private void Read(string words)
    {
        var (tint, motion, more) = ("", "", new List<string>());
        for (var i = 0; i < Knobs.Length; i++) _values[i] = Knobs[i].Start;
        foreach (var word in words.Split(' ', StringSplitOptions.RemoveEmptyEntries))
        {
            var cut = word.IndexOf('=');
            var (name, value) = (word[..Math.Max(cut, 0)], word[(cut + 1)..]);
            var at = Array.FindIndex(Knobs, k => k.Word == name);
            if (name == "tint") tint = value;
            else if (name == "motion") motion = value;
            else if (at >= 0 && float.TryParse(value, NumberStyles.Float, CultureInfo.InvariantCulture, out var v)) _values[at] = v;
            else if (word != Flight || Info is not { Where: "bolt" }) more.Add(word);
        }
        (Tint, Motion) = (tint, motion);
        _more = string.Join(' ', more);
        _values.CopyTo(_told, 0);
    }
}
