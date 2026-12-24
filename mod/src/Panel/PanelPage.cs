// SPDX-License-Identifier: MIT
// The page of the panel: what stands where, and which button calls what. It draws on a canvas, in UI units (a pixel at 1920 x 1080) from the corner of
// the window's content. The game's canvas is PanelCanvas; the tests have one that clicks and one that draws the layout as a picture, so what they
// see is this code and not a copy of its numbers.
#pragma warning disable KILNX033  // the game look's colours by name
using Kiln;

namespace GlimmerFX;

internal readonly record struct Box(float X, float Y, float W, float H)
{
    internal float Right => X + W;
    internal float Bottom => Y + H;
    internal Box In(float by) => new(X + by, Y + by, W - 2 * by, H - 2 * by);
}

/// <summary>What the mouse, a key or a controller does with a part of the page.</summary>
internal readonly record struct Touch(bool Clicked, bool Hovered, bool Focused)
{
    internal bool Here => Hovered || Focused;
}

internal enum Lettering { Name, Text, Small, Caption }

internal interface ICanvas
{
    float Width { get; }
    float Height { get; }
    /// <summary>1, or more when the player wants larger text: rows with text grow with it.</summary>
    float Grow { get; }
    Touch Area(string id, Box at, bool off = false);
    /// <summary>A tile that can be pressed: its ground, edge and focus. True when what stands on it is to be drawn dark on light.</summary>
    bool Tile(Box at, bool chosen, Touch touch);
    void Fill(Box at, UiToken colour, float alpha = 1);
    void Fill(Box at, Color colour);
    void Edge(Box at, UiToken colour, float thick = 1);
    /// <summary>One line, cut with an ellipsis where it would be wider than <paramref name="most"/>.</summary>
    void Say(float x, float y, string text, Lettering how, UiToken ink, float most, TextAlign align = TextAlign.Left);
    /// <summary>A paragraph; says how high it was.</summary>
    float Tell(Box at, string text, UiToken ink);
    float Long(string text, Lettering how);
    void Picture(Box at, FxInfo info);
    bool Choice(string id, Box at, ref int index, IReadOnlyList<string> choices);
    bool Mixer(Box at, ref Color colour);
    /// <summary>A part that scrolls. <paramref name="draw"/> gets a canvas as wide as the room beside its rail and as high as <paramref name="high"/>.</summary>
    void Scroll(string id, Box at, float high, Action<ICanvas> draw);
    /// <summary>Scrolls to what was drawn last.</summary>
    void Reveal();
}

/// <summary>What the page cannot do itself.</summary>
internal enum PanelWish { None, Walk, Take, Close }

internal sealed class PanelPage(PanelModel m)
{
    /// <summary>The window, frame and title included. It stands at the right edge and leaves the middle of the screen free.</summary>
    internal const float WindowWidth = 500, WindowHeight = 1040;
    /// <summary>The strip that stays while one walks.</summary>
    internal const float StripWidth = 340, StripHeight = 230;

    private const float Gap = 8, Small = 4, PerRow = 5, Swatch = 24, PerLine = 16, ListLeast = 190;
    private static readonly FxTry.Way[] Ways = [FxTry.Way.Ahead, FxTry.Way.There, FxTry.Way.OnMe, FxTry.Way.LineThere];

    private string _help = "";
    private PanelWish _wish;

    /// <summary>One frame. Under the model's gate.</summary>
    internal PanelWish Draw(ICanvas c, PanelText t, double now, string walkKey)
    {
        (_wish, _help) = (PanelWish.None, "");
        float g = c.Grow, foot = Foot(g), top = 40 * g + Gap;
        if (c.Height >= top + ListLeast + foot) All(c, c.Height);
        else c.Scroll("page", new(0, 0, c.Width, c.Height), top + ListLeast + foot, inner => All(inner, top + ListLeast + foot));      // a small window or large text
        return _wish;

        void All(ICanvas c, float high)
        {
            Filters(c, t, now);
            var list = new Box(0, top, c.Width, high - top - foot);
            if (m.Mixing is null) List(c, t, list); else Mixer(c, t, list, now);
            var y = list.Bottom + Gap;
            y = About(c, t, y, g);
            y = Where(c, t, y, g);
            y = Colours(c, t, y, g, now);
            y = Knobs(c, t, y, g, now);
            y = Buttons(c, t, y, g, walkKey);
            Foot(c, t, y);
        }
    }

    private static float Foot(float g) => Gap + AboutHigh(g) + WhereHigh(g) + ColoursHigh(g) + KnobsHigh(g) + ButtonsHigh(g) + 58 * g;
    private static float AboutHigh(float g) => 84 * g + Gap;
    private static float WhereHigh(float g) => 2 * 30 * g + Small + Gap;
    private static float ColoursHigh(float g) => 22 * g + 3 * (Swatch + Small) + Gap;
    private static float KnobsHigh(float g) => PanelModel.Knobs.Length * 27 * g + Gap;
    private static float ButtonsHigh(float g) => 36 * g + Small + 32 * g + Gap;

    private void Help(Touch touch, string text) { if (touch.Here) _help = text; }

    // ---- which effects ----

    private void Filters(ICanvas c, PanelText t, double now)
    {
        // a third one when a mod has brought motions
        var columns = m.Motions.Count > 0 ? 3 : 2;
        var half = (c.Width - (columns - 1) * Gap) / columns;
        string[] places = ["", .. m.Places], elements = ["", .. m.Elements];
        var at = Array.IndexOf(places, m.Place);
        if (c.Choice("place", new(0, 0, half, 40 * c.Grow), ref at, [t["panel/all-places"], .. places.Skip(1).Select(p => t.Name("place", p))])) m.Filter(place: places[at]);
        at = Array.IndexOf(elements, m.Element);
        if (c.Choice("element", new(half + Gap, 0, half, 40 * c.Grow), ref at, [t["panel/all-elements"], .. elements.Skip(1).Select(e => t.Name("colour", e))])) m.Filter(element: elements[at]);
        if (columns < 3) return;
        string[] motions = ["", .. m.Motions];
        at = Math.Max(Array.IndexOf(motions, m.Motion), 0);
        if (c.Choice("motion", new(2 * (half + Gap), 0, half, 40 * c.Grow), ref at, [t["panel/no-motion"], .. m.Motions])) m.Move(motions[at], now);
    }

    private void List(ICanvas c, PanelText t, Box at)
    {
        var groups = m.Shown.GroupBy(PanelModel.PlaceOf).ToArray();
        c.Fill(at, UiToken.PanelDark);
        if (groups.Length == 0) { c.Tell(at.In(16), t["panel/nothing"], UiToken.Muted); return; }
        float caption = 26 * c.Grow, wide = c.Width - 2 * Small - 14, tile = (wide - (PerRow - 1) * Small) / PerRow, picture = tile * 2 / 3, line = 18 * c.Grow;
        // a name that is too long for its tile stands on two lines, and the row it is in grows by one line
        var rows = groups.Select(group => group.Select(info => (Info: info, Name: Lines(Short(info), s => c.Long(s, Lettering.Small) <= tile - 4))).Chunk((int)PerRow)
            .Select(row => (Tiles: row, High: picture + 2 * c.Grow + line * row.Max(x => x.Name.Length))).ToArray()).ToArray();
        var all = 2 * Small + rows.Sum(group => caption + group.Sum(row => row.High + Small));
        c.Scroll("effects", new(at.X + Small, at.Y, at.W - Small, at.H), all, l =>
        {
            float y = Small;
            for (var g = 0; g < groups.Length; g++)
            {
                l.Say(2, y + 5 * c.Grow, t.Name("place", groups[g].Key), Lettering.Caption, UiToken.CaptionGold, wide);
                y += caption;
                foreach (var (row, high) in rows[g])
                {
                    for (var n = 0; n < row.Length; n++)
                    {
                        var (info, name) = row[n];
                        var box = new Box(n * (tile + Small), y, tile, high);
                        var touch = l.Area("fx-" + info.Name, box);
                        var chosen = info.Name == m.Effect;
                        var dark = l.Tile(box, chosen, touch);
                        l.Picture(new(box.X + 1, box.Y + 1, box.W - 2, picture), info);
                        var ink = dark ? UiToken.FocusInk : chosen ? UiToken.Gold : UiToken.Sub;
                        for (var i = 0; i < name.Length; i++) l.Say(box.X + box.W / 2, box.Y + picture + 3 * c.Grow + i * line, name[i], Lettering.Small, ink, box.W - 4, TextAlign.Center);
                        if (chosen && m.Reveal) { l.Reveal(); m.Reveal = false; }
                        Help(touch, $"{info.Name}: {t.About(info)}");
                        if (touch.Clicked) m.Choose(info.Name);
                    }
                    y += high + Small;
                }
            }
        });
        m.Reveal = false;
    }

    /// <summary>A name on one line where it fits, else on two, broken at the hyphen that leaves the shorter longest line.</summary>
    internal static string[] Lines(string name, Func<string, bool> fits)
    {
        if (fits(name)) return [name];
        var at = Enumerable.Range(1, Math.Max(0, name.Length - 2)).Where(i => name[i] == '-').OrderBy(i => Math.Max(i + 1, name.Length - i - 1)).FirstOrDefault();
        return at > 0 ? [name[..(at + 1)], name[(at + 1)..]] : [name];
    }

    /// <summary>The name under a picture, without the place it already stands under.</summary>
    internal static string Short(FxInfo info)
    {
        var name = info.Name[(info.Name.IndexOf(':') + 1)..];
        return info.Where.Length > 0 && name.StartsWith(info.Where + "-", StringComparison.Ordinal) ? name[(info.Where.Length + 1)..] : name;
    }

    // ---- the one that is chosen ----

    private float About(ICanvas c, PanelText t, float y, float g)
    {
        float button = 34, words = c.Width - 2 * (button + Small) - Gap;
        if (Button(c, "previous", new(c.Width - 2 * button - Small, y, button, 28 * g), "<", t["help/previous"])) m.Step(-1);
        if (Button(c, "next", new(c.Width - button, y, button, 28 * g), ">", t["help/next"])) m.Step(1);
        if (m.Effect.Length == 0) c.Tell(new(0, y, words, 80 * g), t["panel/choose"], UiToken.Sub);
        else
        {
            c.Say(0, y, m.Effect, Lettering.Name, UiToken.Ink, words);
            if (m.Info is { } info)
            {
                var high = c.Tell(new(0, y + 28 * g, c.Width, 38 * g), t.About(info), UiToken.Sub);
                c.Say(0, y + 28 * g + Math.Min(high, 38 * g) + 1, Facts(info, t, s => c.Long(s, Lettering.Small) <= c.Width), Lettering.Small, UiToken.Muted, c.Width);
            }
            else c.Tell(new(0, y + 28 * g, c.Width, 38 * g), t["panel/many"], UiToken.Sub);
        }
        return y + AboutHigh(g);
    }

    /// <summary>Class, width, time, and then the elements, as many as the line has room for: a sequence has those of all its steps.</summary>
    internal static string Facts(FxInfo info, PanelText t, Func<string, bool> fits)
    {
        var line = string.Join(", ", t.Name("class", info.Class), t["panel/metres", t.Number(info.Metres)], info.Loops ? t["panel/endless"] : t["panel/seconds", t.Number(info.Seconds)]);
        foreach (var tag in info.Tags)
        {
            var more = $"{line}, {t.Name("colour", tag)}";
            if (!fits(more)) break;
            line = more;
        }
        return line;
    }

    private float Where(ICanvas c, PanelText t, float y, float g)
    {
        var half = (c.Width - Small) / 2;
        for (var i = 0; i < Ways.Length; i++)
        {
            var on = m.Where == Ways[i] || Ways[i] == FxTry.Way.LineThere && m.Where == FxTry.Way.Line;
            if (Button(c, "way-" + Ways[i], new(i % 2 * (half + Small), y + i / 2 * (30 * g + Small), half, 30 * g), t["way/" + Ways[i]], t["help/way-" + Ways[i]], on)) m.Put(Ways[i]);
        }
        return y + WhereHigh(g);
    }

    // ---- colour ----

    private float Colours(ICanvas c, PanelText t, float y, float g, double now)
    {
        var no = m.Info?.Ranges.GetValueOrDefault("tint")?.Why;
        c.Say(0, y + 2 * g, t["panel/colour"], Lettering.Caption, UiToken.CaptionGold, 200);
        c.Say(c.Width, y, no is not null ? t["panel/limited"] : m.Tint.Length == 0 ? t["panel/own-colours"] : t.Name("colour", m.Tint), Lettering.Small, no is not null ? UiToken.Warn : UiToken.Sub, c.Width - 210, TextAlign.Right);
        y += 22 * g;
        var step = (c.Width + Small) / PerLine;
        var n = 0;
        if (Dot(null, "none", t["help/own-colours"], m.Tint.Length == 0)) m.Dye("", now);
        foreach (var (name, colour) in FxTint.All)
            if (Dot(colour, name, t.Name("colour", name), m.Tint == name)) m.Dye(name, now);
        n = 2 * (int)PerLine;
        foreach (var own in m.Mixes)
            if (Dot(own, "mix-" + PanelModel.Hex(own), t["help/mixed", PanelModel.Hex(own)], m.Tint == PanelModel.Hex(own))) m.Dye(PanelModel.Hex(own), now);
        var from = PanelModel.MostMixes * step;
        if (Button(c, "mix", new(from, y + 2 * (Swatch + Small), c.Width - from, Swatch), t["button/mix"], t["help/mix"], m.Mixing is not null)) { if (m.Mixing is null) m.Mix(); else m.Drop(now); }
        return y + 3 * (Swatch + Small) + Gap;

        bool Dot(Color? colour, string id, string says, bool chosen)
        {
            var box = new Box(n % (int)PerLine * step, y + n / (int)PerLine * (Swatch + Small), step - Small, Swatch);
            n++;
            var touch = c.Area("tint-" + id, box);
            if (colour is { } fill) c.Fill(box, fill with { A = no is null ? (byte)255 : (byte)90 });
            else
            {
                // the effect's own colours: no colour of ours
                c.Fill(box, UiToken.PanelDark);
                c.Edge(box, UiToken.Edge);
                c.Fill(new(box.X + 5, box.Y + box.H / 2 - 1, box.W - 10, 2), UiToken.Sub);
            }
            if (chosen) { c.Edge(box, UiToken.PanelDark, 4); c.Edge(box, UiToken.Ink, 2); }
            else if (touch.Here) c.Edge(box, UiToken.Gold, 2);
            Help(touch, no is null ? says : $"{says}. {t["panel/limited-why", t.Why(no)]}");
            return touch.Clicked;
        }
    }

    private void Mixer(ICanvas c, PanelText t, Box at, double now)
    {
        c.Fill(at, UiToken.PanelDark);
        float button = 32 * c.Grow, wide = 150, side = Math.Min(at.H - 2 * Gap, at.W - wide - 60);
        var colour = m.Mixing!.Value;
        if (c.Mixer(new(at.X + Gap, at.Y + Gap, side, side), ref colour)) m.Mix(colour, now);
        float x = at.Right - wide - Gap, y = at.Y + Gap;
        c.Fill(new(x, y, wide, 40), colour);
        c.Say(x, y + 44, PanelModel.Hex(colour), Lettering.Small, UiToken.Sub, wide);
        y += 44 + 24 * c.Grow;
        if (Button(c, "mix-keep", new(x, y, wide, button), t["button/mix-keep"], t["help/mix-keep"])) m.Keep(now);
        else if (Button(c, "mix-back", new(x, y + button + Small, wide, button), t["button/mix-back"], t["help/mix-back"])) m.Drop(now);
        else if (m.CanForget && Button(c, "mix-forget", new(x, y + 2 * (button + Small), wide, button), t["button/mix-forget"], t["help/mix-forget"])) m.Forget(now);
    }

    // ---- knobs ----

    private float Knobs(ICanvas c, PanelText t, float y, float g, double now)
    {
        foreach (var knob in PanelModel.Knobs)
        {
            Row(knob, new(0, y, c.Width, 24 * g));
            y += 27 * g;
        }
        return y + Gap;

        void Row(Knob knob, Box row)
        {
            float label = 104, value = 46, sign = 26, x = row.X + label + sign + Small, end = row.Right - value - sign - Small;
            var (now_, range) = (m[knob], m.Info?.Ranges.GetValueOrDefault(knob.Word));
            var help = Limits(knob, range, t);
            var past = !Fits(range, now_);
            var name = c.Area("name-" + knob.Word, new(row.X, row.Y, label, row.H));
            Help(name, help);
            c.Say(row.X, row.Y + 2 * g, t["knob/" + knob.Word], Lettering.Text, range?.Why is null ? UiToken.Ink : UiToken.Muted, label - 4);
            if (Button(c, "less-" + knob.Word, new(row.X + label, row.Y, sign, row.H), "-", help)) m.Turn(knob, -1, now);
            if (Button(c, "more-" + knob.Word, new(row.Right - value - sign, row.Y, sign, row.H), "+", help)) m.Turn(knob, 1, now);
            c.Say(row.Right, row.Y + 2 * g, t.Number(now_), Lettering.Text, past ? UiToken.Ember : now_ == knob.Start ? UiToken.Sub : UiToken.Gold, value - 2, TextAlign.Right);

            var step = (end - x + 2) / knob.Steps.Length;
            var near = Array.IndexOf(knob.Steps, knob.Steps.MinBy(s => Math.Abs(s - now_)));
            for (var i = 0; i < knob.Steps.Length; i++)
            {
                var to = knob.Steps[i];
                var cell = new Box(x + i * step, row.Y, step - 2, row.H);
                var touch = c.Area($"{knob.Word}-{i}", cell);
                var bar = new Box(cell.X, cell.Y + cell.H / 2 - 5, cell.W, 10);
                // light where it was made to look right, a thin line where it was not: a mark, no gate
                if (Fits(range, to)) { c.Fill(bar, UiToken.Edge); c.Edge(bar, UiToken.FieldEdge); }
                else c.Fill(new(bar.X, bar.Y + 4, bar.W, 2), UiToken.Edge, 0.7f);
                if (to == knob.Start) c.Fill(new(cell.X + cell.W / 2 - 1, cell.Bottom - 5, 2, 4), UiToken.Sub);       // where it was made
                if (i == near) c.Fill(to == now_ ? bar : new(bar.X, bar.Y + 3, bar.W, 4), past ? UiToken.Ember : UiToken.Gold);
                if (touch.Here) c.Edge(new(cell.X - 1, bar.Y - 3, cell.W + 2, bar.H + 6), UiToken.Gold, 2);
                Help(touch, $"{t["knob/" + knob.Word]} {t.Number(to)}. {help}");
                if (touch.Clicked) m.Turn(knob, to, now);
            }
        }
    }

    internal static bool Fits(FxRange? range, float value) => range is null || range.Why is null && (range.Only.Count > 0 ? range.Only.Contains(value) : value >= range.From && value <= range.To);

    /// <summary>What a knob does, and where the effect was found to look right.</summary>
    internal static string Limits(Knob knob, FxRange? range, PanelText t)
    {
        var what = t["help/" + knob.Word];
        if (range is null) return what;
        if (range.Why is { } why) return $"{t["panel/no-use-why", t.Why(why)]} {what}";
        return $"{(range.Only.Count > 0 ? t["panel/only", string.Join(", ", range.Only.Select(t.Number))] : t["panel/range", t.Number(range.From), t.Number(range.To)])} {what}";
    }

    // ---- buttons ----

    private float Buttons(ICanvas c, PanelText t, float y, float g, string walkKey)
    {
        var third = (c.Width - 2 * Small) / 3;
        var none = m.Effect.Length == 0;
        if (Button(c, "play", new(0, y, third, 36 * g), t["button/play"], t["help/play"], off: none, main: true)) m.Play();
        if (Button(c, "repeat", new(third + Small, y, third, 36 * g), t["button/repeat"], t["help/repeat"], m.Repeats, none)) m.Repeat(!m.Repeats);
        if (Button(c, "stop", new(2 * (third + Small), y, third, 36 * g), t["button/stop"], t["help/stop"], off: !m.Playing && !m.Repeats)) m.Stop();
        y += 36 * g + Small;
        if (Button(c, "walk", new(0, y, third, 32 * g), t["button/walk", walkKey], t["help/walk", walkKey])) _wish = PanelWish.Walk;
        if (Button(c, "reset", new(third + Small, y, third, 32 * g), t["button/reset"], t["help/reset"], off: m.AllAtStart)) m.Reset();
        if (Button(c, "take", new(2 * (third + Small), y, third, 32 * g), t["button/take"], t["help/take"], off: none)) _wish = PanelWish.Take;
        return y + 32 * g + Gap;
    }

    private bool Button(ICanvas c, string id, Box at, string label, string help, bool on = false, bool off = false, bool main = false)
    {
        var touch = c.Area(id, at, off);
        var dark = c.Tile(at, on, touch);
        if (main && !off) c.Edge(at, UiToken.Trim, 2);
        var high = main ? 19f : 18f;
        c.Say(at.X + at.W / 2, at.Y + (at.H - high * 1.2f * c.Grow) / 2, label, Lettering.Text, off ? UiToken.Muted : dark ? UiToken.FocusInk : on ? UiToken.Gold : UiToken.Ink, at.W - 8, TextAlign.Center);
        Help(touch, help);
        return touch.Clicked && !off;
    }

    /// <summary>One place for all help: what is under the pointer or has the focus, or else what was wrong or done last. Nothing pops up over the
    /// world, and a controller sees it too.</summary>
    private void Foot(ICanvas c, PanelText t, float y)
    {
        var (text, ink) = (_help, UiToken.Sub);
        if (text.Length == 0) (text, ink) = m.Wrong.Length > 0 ? (m.Wrong == PanelDesk.Refused ? t["panel/refused"] : m.Wrong, UiToken.Bad) : m.Note.Length > 0 ? (m.Note, UiToken.Ok) : m.More.Length > 0 ? (t["panel/more", m.More], UiToken.Muted) : ("", UiToken.Sub);
        if (text.Length > 0) c.Tell(new(0, y, c.Width, c.Height - y), text, ink);
    }

    // ---- while walking ----

    /// <summary>The strip: what plays and which keys there are. It takes no mouse and no key from the game.</summary>
    internal void Strip(ICanvas c, PanelText t, string walkKey, string previousKey, string nextKey, string playKey)
    {
        var g = c.Grow;
        float picture = 60, x = 90 + Gap;
        if (m.Info is { } info) c.Picture(new(0, 0, 90, picture), info);
        c.Say(x, 0, m.Effect.Length > 0 ? m.Effect : t["panel/none"], Lettering.Name, UiToken.Ink, c.Width - x);
        c.Tell(new(x, 26 * g, c.Width - x, 38 * g), m.Words, UiToken.Gold);
        var y = Math.Max(picture, 64 * g) + Gap;
        foreach (var (key, what) in ((string, string)[])[($"{previousKey}  {nextKey}", "strip/step"), (playKey, "strip/play"), (walkKey, "strip/back")])
        {
            c.Say(0, y, key, Lettering.Text, UiToken.CaptionGold, 110);
            c.Say(118, y, t[what], Lettering.Text, UiToken.Sub, c.Width - 118);
            y += 24 * g;
        }
        if (m.Wrong.Length > 0) c.Say(0, y, m.Wrong == PanelDesk.Refused ? t["panel/refused"] : m.Wrong, Lettering.Small, UiToken.Bad, c.Width);
        else if (m.Repeats) c.Say(0, y, t["button/repeat"], Lettering.Small, UiToken.Muted, c.Width);
    }
}
