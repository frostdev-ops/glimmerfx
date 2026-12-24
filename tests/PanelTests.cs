// SPDX-License-Identifier: MIT
#pragma warning disable KILNX033  // the game look's colours by name
using System.Globalization;
using System.Numerics;
using System.Text.Json;
using System.Text.RegularExpressions;
using GlimmerFX;
using Kiln;
using Kiln.TestKit;
using Xunit;

namespace GlimmerFX.Tests;

/// <summary>A sheet of paper in place of the game's window: it knows where everything is, can be clicked by name, and can be written down for
/// tools/panel_layout.py to draw.</summary>
internal sealed class Paper : ICanvas
{
    internal sealed record Mark(string What, Box At, string Text = "", string Colour = "", float Size = 0, string Align = "", bool Bold = false);

    private readonly Paper? _on;
    private readonly float _x, _y;
    internal readonly List<Mark> Marks;
    internal readonly Dictionary<string, Box> Areas;
    internal readonly List<string> Cut, Shown;

    internal Paper(float width, float height, float grow = 1) => (Width, Height, Grow, Marks, Areas, Cut, Shown) = (width, height, grow, [], [], [], []);
    private Paper(Paper on, Box at, float width, float height)
    {
        (_on, _x, _y, Width, Height, Grow, Marks, Areas, Cut, Shown) = (on, on._x + at.X, on._y + at.Y, width, height, on.Grow, on.Marks, on.Areas, on.Cut, on.Shown);
        Room = new(_x, _y, at.W, at.H);
    }

    /// <summary>What is clicked in this frame, and what the pointer is on.</summary>
    internal string? Click { get => _on is null ? field : _on.Click; set; }
    internal string? Point { get => _on is null ? field : _on.Point; set; }
    internal Color? Mixed { get => _on is null ? field : _on.Mixed; set; }
    internal (string Id, int Index)? Chosen { get => _on is null ? field : _on.Chosen; set; }
    internal Box? Room { get; }

    public float Width { get; }
    public float Height { get; }
    public float Grow { get; }

    private Box Put(Box at) => new(_x + at.X, _y + at.Y, at.W, at.H);
    private void Add(Mark mark) => Marks.Add(mark with { At = Put(mark.At) });
    private static string Ink(UiToken token, float alpha = 1) => $"{token} {alpha.ToString(CultureInfo.InvariantCulture)}";

    public Touch Area(string id, Box at, bool off = false)
    {
        Assert.True(Areas.TryAdd(id, Put(at)), $"{id} is there twice");
        Assert.True(at is { W: > 6, H: > 6, X: >= -0.01f, Y: >= -0.01f } && at.Right <= Width + 0.01f && at.Bottom <= Height + 0.01f, $"{id} is at {at}, outside {Width} x {Height}");
        return new(Click == id && !off, Point == id, false);
    }

    public bool Tile(Box at, bool chosen, Touch touch)
    {
        Fill(at, chosen ? UiToken.Selected : touch.Hovered ? UiToken.Hover : UiToken.Panel);
        Edge(at, UiToken.Edge);
        if (chosen) Fill(new(at.X, at.Y, 3, at.H), UiToken.SelectedBar);
        return false;
    }

    public void Fill(Box at, UiToken colour, float alpha = 1) => Add(new("fill", at, Colour: Ink(colour, alpha)));
    public void Fill(Box at, Color colour) => Add(new("fill", at, Colour: PanelModel.Hex(colour)));
    public void Edge(Box at, UiToken colour, float thick = 1) => Add(new("edge", at, Colour: Ink(colour), Size: thick));

    private static float SizeOf(Lettering how) => how switch { Lettering.Name => 23, Lettering.Small => 15, Lettering.Caption => 14, _ => 18 };

    public void Say(float x, float y, string text, Lettering how, UiToken ink, float most, TextAlign align = TextAlign.Left)
    {
        if (Long(text, how) > most) Cut.Add(text);
        Shown.Add(text);
        Add(new("text", new(x, y, most, SizeOf(how)), how == Lettering.Caption ? text.ToUpperInvariant() : text, Ink(ink), SizeOf(how), align.ToString(), how is Lettering.Name or Lettering.Caption));
    }

    public float Tell(Box at, string text, UiToken ink)
    {
        Shown.Add(text);
        var lines = MathF.Ceiling(Long(text, Lettering.Text) * 17 / 18 / at.W * 1.06f);
        if (lines * 17 * 1.1f * Grow > at.H + 2) Cut.Add(text);
        Add(new("tell", at, text, Ink(ink), 17));
        return lines * 19;
    }

    // about as wide as the game's letters are on average; capitals and small print are set wider
    public float Long(string text, Lettering how) => text.Length * SizeOf(how) * Grow * (how == Lettering.Caption ? 0.66f : 0.47f);

    public void Picture(Box at, FxInfo info) => Add(new("picture", at, info.Name));

    public bool Choice(string id, Box at, ref int index, IReadOnlyList<string> choices)
    {
        Shown.AddRange(choices);
        Assert.InRange(index, 0, choices.Count - 1);
        Add(new("choice", at, choices[index], Size: 20));
        if (Chosen is not { } c || c.Id != id) return false;
        index = c.Index;
        return true;
    }

    public bool Mixer(Box at, ref Color colour)
    {
        Add(new("mixer", at, PanelModel.Hex(colour)));
        if (Mixed is not { } c) return false;
        colour = c;
        return true;
    }

    public void Scroll(string id, Box at, float high, Action<ICanvas> draw)
    {
        Add(new("scroll", at, id, Size: high));
        draw(new Paper(this, at, at.W - 14, high));
        Add(new("end", at));
    }

    public void Reveal() => Shown.Add("!reveal");
}

/// <summary>The panel with the server behind it, both ends of the wire in one process: every button does what it says, and it says the same as /fx.</summary>
[Collection("library")]
public sealed class PanelTests : WithNotebook
{
    // the room in the window, without its frame and title
    private const float Wide = PanelPage.WindowWidth - 44, High = PanelPage.WindowHeight - 92;

    private readonly PanelModel _m = new();
    private readonly PanelPage _page;
    private readonly PanelDesk _desk;
    private readonly FxTry _try;
    private readonly List<PanelState> _told = [];
    private readonly List<string> _asked = [];
    private bool _may = true, _here = true;
    private WorldPosition? _looksAt = Here with { X = Here.X + 5 };

    public PanelTests()
    {
        (Game.Caller, Game.Server) = ("glimmerfx", true);
        Game.Mods.Add("glimmerfx");
        Game.Players.Add(new(1, Ann, null, false));
        _page = new(_m);
        _try = new(Ann, _ => _here ? (Here, Quaternion.Identity) : null, _ => _looksAt);
        _desk = new(_ => _try, _ => _may, _ => _here, (_, state) =>
        {
            var w = new NetWriter();
            PanelWire.Write(state, w);
            var r = new NetReader(w.ToArray());
            var read = PanelWire.ReadState(ref r);
            Assert.Equal(state, read);
            _told.Add(read);
            _m.Hear(read);
        });
        _m.Refresh();
        Assert.True(_desk.Show(Ann));
    }

    /// <summary>One frame of the page, then what the game's tick does with it, and the server's.</summary>
    private Paper Frame(string? click = null, string? point = null, PanelText? text = null, float grow = 1, float high = High, Color? mixed = null, (string, int)? chosen = null)
    {
        var paper = new Paper(Wide, high, grow) { Click = click, Point = point, Mixed = mixed, Chosen = chosen };
        Wish = _page.Draw(paper, text ?? PanelText.En, Game.Now, "F4");
        if (click is not null) Assert.True(paper.Areas.ContainsKey(click), $"there is no {click}");
        Run(0.02);
        return paper;
    }

    private PanelWish Wish { get; set; }

    private void Run(double seconds)
    {
        for (var end = Game.Now + seconds; Game.Now < end - 1e-9;)
        {
            foreach (var ask in _m.Due(Game.Now))
            {
                var w = new NetWriter();
                PanelWire.Write(ask, w);
                var r = new NetReader(w.ToArray());
                Assert.Equal(ask, PanelWire.ReadAsk(ref r));
                _asked.Add(ask.Line ?? "closed");
                _desk.Ask(Ann, ask);
            }
            _desk.Tick();
            _try.Tick(Game.Now);
            Game.Until(Game.Now + 0.01);
        }
    }

    private string Playing => _try.Now is { IsPlaying: true } now ? now.Effect.Trim() : "";

    public static TheoryData<string> Languages => ["en", "fr", "de"];
    private static PanelText In(string language) => PanelText.For(language + "-xx");

    [Theory, MemberData(nameof(Languages))]
    public void The_page_is_built_and_nothing_is_cut_or_on_top_of_something(string language)
    {
        var text = In(language);
        Frame("fx-hit-star");
        foreach (var (grow, high) in ((float, float)[])[(1, High), (1.4f, High), (1, 620)])
            foreach (var step in (string?[])[null, "mix", "mix-keep"])
            {
                var paper = Frame(step, text: text, grow: grow, high: high);
                Assert.All(paper.Shown, s => Assert.DoesNotMatch("^[a-z]+/", s));      // a key that nobody wrote
                if (grow == 1) Assert.True(paper.Cut.Count == 0, $"{language}, cut: {string.Join(" | ", paper.Cut)}");
                var whole = paper.Areas.Where(a => !a.Key.StartsWith("fx-")).ToArray();
                for (var i = 0; i < whole.Length; i++)
                    for (var j = i + 1; j < whole.Length; j++)
                        Assert.False(Over(whole[i].Value, whole[j].Value), $"{whole[i].Key} lies over {whole[j].Key}");
            }
        _m.Reset();

        static bool Over(Box a, Box b) => a.X < b.Right - 0.01f && b.X < a.Right - 0.01f && a.Y < b.Bottom - 0.01f && b.Y < a.Bottom - 0.01f;
    }

    [Theory, MemberData(nameof(Languages))]
    public void A_mods_effects_and_motions_stand_in_the_panel(string language)
    {
        Fx.Stage = Game;
        Game.Caller = "user";
        Assert.True(Fx.AddEffect("user:slash", new() { Seconds = 5 }));
        Assert.True(Fx.AddMotion("user:swoop", new() { Place = [new(0, 0, 2, 0)] }));
        Game.Caller = "glimmerfx";
        _m.Refresh();
        Assert.Contains(PanelModel.Own, _m.Places);
        var text = In(language);
        Frame(text: text);
        Frame(chosen: ("place", _m.Places.ToList().IndexOf(PanelModel.Own) + 1));
        Frame("fx-user:slash");
        var paper = Frame(chosen: ("motion", 1), text: text);
        Assert.True(paper.Cut.Count == 0, $"{language}, cut: {string.Join(" | ", paper.Cut)}");
        Run(0.4);
        Assert.Equal("user:swoop", _m.Motion);
        Assert.Contains("motion=user:swoop", _asked[^1]);
        Assert.Equal("user:slash motion=user:swoop", Playing);
        Assert.Contains("\"name\": \"user:slash\"", PanelTake.Block(_m, out var note));
        Assert.Contains("motion", note);
        Frame(chosen: ("motion", 0));
        Run(0.4);
        Assert.Equal("user:slash", Playing);
    }

    [Theory, MemberData(nameof(Languages))]
    public void Help_for_every_button_fits(string language)
    {
        Frame("fx-ground-bloom");
        var paper = Frame(text: In(language));
        foreach (var id in paper.Areas.Keys)
        {
            var over = Frame(point: id, text: In(language));
            Assert.True(over.Cut.Count == 0, $"{language}, {id}: {string.Join(" | ", over.Cut)}");
            Assert.True(over.Marks.LastOrDefault() is { What: "tell", Text.Length: > 1 }, $"{id} says nothing: {over.Marks.LastOrDefault()}");
        }
    }

    [Theory]
    [InlineData("hit-star", "star")]
    [InlineData("aura-gather-beast", "gather-|beast")]
    [InlineData("dawn-sanctuary", "dawn-|sanctuary")]
    [InlineData("aura-gather-beast-later", "gather-|beast-later")]
    public void A_long_name_stands_on_two_lines(string name, string lines)
    {
        var (dash, sequence) = (name.IndexOf('-'), name.StartsWith("dawn", StringComparison.Ordinal));
        var paper = new Paper(Wide, High);
        Assert.Equal(lines.Split('|'), PanelPage.Lines(sequence ? name : name[(dash + 1)..], s => paper.Long(s, Lettering.Small) <= 80));
    }

    /// <summary>The words about an effect have two lines under its name, in every language and for every effect.</summary>
    [Theory, MemberData(nameof(Languages))]
    public void Every_effect_can_be_read_about(string language)
    {
        var text = In(language);
        List<string> cut = [];
        foreach (var info in Fx.All)
        {
            _m.Choose(info.Name);
            var paper = new Paper(Wide, High);
            _page.Draw(paper, text, Game.Now, "F4");
            cut.AddRange(paper.Cut.Select(c => $"{info.Name}: {c}"));
        }
        Assert.True(cut.Count == 0, $"{language}, cut:\n{string.Join('\n', cut.Distinct())}");
        _m.Reset();
    }

    [Fact]
    public void Every_effect_has_a_tile_and_plays_when_it_is_clicked()
    {
        var paper = Frame();
        Assert.Equal(Fx.All.Select(i => "fx-" + i.Name).Order(), paper.Areas.Keys.Where(k => k.StartsWith("fx-")).Order());
        foreach (var name in (string[])["hit-star", "aura-motes", "beam-hold", "bolt-star", "sky-rain"])
        {
            Frame("fx-" + name);
            Assert.Equal(name, Playing.Split(' ')[0]);
            Assert.Equal(name, _m.Effect);
        }
        Assert.Contains(Frame().Shown, s => s == "sky-rain");
    }

    [Fact]
    public void Only_the_one_who_asks_sees_it()
    {
        Game.Players.Add(new(2, Ben, null, false));
        Frame("fx-hit-star");
        Assert.NotEmpty(Game.Sent);
        Assert.All(Game.Sent, s => Assert.Equal(1ul, s.To));
    }

    [Fact]
    public void The_filters_make_the_list_shorter()
    {
        var paper = Frame(chosen: ("place", 1));
        paper = Frame();
        Assert.All(Tiles(paper), n => Assert.Equal(Catalog.Wheres[0], Fx.Info(n)!.Where));
        var frost = _m.Elements.ToList().IndexOf("frost") + 1;
        Frame(chosen: ("element", frost));
        Assert.Equal(["cast-frost"], Tiles(Frame()).Where(n => n.EndsWith("-frost")));
        Assert.All(Tiles(Frame()), n => Assert.Contains("frost", Fx.Info(n)!.Tags));
        Frame(chosen: ("place", 0));
        Frame("next");
        var first = _m.Effect;
        Frame("next");
        Assert.NotEqual(first, _m.Effect);
        Assert.Contains("frost", _m.Info!.Tags);
        Frame("previous");
        Assert.Equal(first, _m.Effect);

        static string[] Tiles(Paper p) => [.. p.Areas.Keys.Where(k => k.StartsWith("fx-")).Select(k => k[3..])];
    }

    [Fact]
    public void Play_keep_playing_and_stop()
    {
        Assert.Empty(_asked);
        Frame("play");                                  // nothing chosen: a button that is off
        Assert.Empty(_asked);
        Frame("fx-hit-star");
        Assert.Equal("hit-star ahead", Assert.Single(_asked));
        Run(2);
        Assert.False(_m.Playing);
        Frame("play");
        Assert.True(_m.Playing);
        Frame("repeat");
        Assert.True(_m.Repeats && _try.Repeats);
        Game.Sent.Clear();
        Run(5);
        Assert.InRange(Game.Sent.Count(s => Notes.Read(s.Note).Show is not null), 3, 4);
        Frame("repeat");
        Assert.False(_try.Repeats);
        Frame("repeat");
        Frame("stop");
        Assert.False(_try.Repeats || _m.Repeats);
        Run(3);
        Assert.Equal(0, Fx.Everybody.Running);
    }

    [Fact]
    public void Where_it_plays()
    {
        Frame("fx-hit-star");
        Assert.Equal(Here.Z + 3, Last().From.At.Z, 3);
        Frame("way-There");
        Assert.Equal(Here.X + 5, Last().From.At.X, 3);
        Frame("way-OnMe");
        Assert.Equal(Ann, Last().From.Who);
        Frame("way-LineThere");
        Assert.Equal(Here.X + 5, Last().To!.At.X, 3);
        _looksAt = null;                                // nobody knows where they look: in front of them then
        Frame("play");
        Assert.Equal(Here.Z + 11, Last().To!.At.Z, 3);
        Frame("fx-hit-frost");                          // not a line: it goes back to a place
        Assert.Null(Last().To);
        Frame("fx-beam-hold");
        Assert.NotNull(Last().To);
        Frame("fx-bolt-star");                          // what is thrown is seen flying
        Assert.Equal("bolt-star fly=20 line there", _asked[^1]);
        Assert.Equal("Fx.Fly(\"bolt-star\", from, to);", PanelTake.CSharp(_m));
        Frame("fx-aura-motes");
        Assert.Equal("aura-motes ahead", _asked[^1]);

        Show Last() => Game.Sent.Select(s => Notes.Read(s.Note).Show).Last(s => s is not null)!;
    }

    [Fact]
    public void Knobs_change_what_plays_once_they_rest()
    {
        Frame("fx-aura-motes");
        var before = _asked.Count;
        Frame("size-8");
        Frame("more-size");
        Frame("more-size");
        Assert.Equal(before, _asked.Count);             // still being turned
        Run(0.3);
        Assert.Equal("size=2.1 over=150", _asked[^1]);
        Assert.Equal(before + 1, _asked.Count);
        Assert.Equal("size=2.1", _try.Adjustments);
        Assert.Equal("aura-motes", Playing);
        Frame("less-brightness");
        Frame("tint-frost");
        Run(0.3);
        Assert.Equal("tint=frost brightness=0.95 over=150", _asked[^1]);
        Frame("tint-none");                             // a colour cannot be taken away while it plays: it begins anew
        Run(0.3);
        Assert.Equal("aura-motes size=2.1 brightness=0.95 ahead", _asked[^1]);
        Frame("up-4");
        Run(0.3);
        Assert.Equal("up=1 over=150", _asked[^1]);
        Frame("up-2");                                  // and neither can a height
        Run(0.3);
        Assert.DoesNotContain("up=", _asked[^1]);
        Frame("fx-hit-star");                           // the next effect keeps them, to compare
        Assert.Equal("size=2.1 brightness=0.95", _try.Adjustments);
        Frame("reset");
        Assert.Equal("", _try.Adjustments);
        Assert.True(_m.AllAtStart);
    }

    [Fact]
    public void The_limits_of_the_catalog_are_marks_and_no_gates()
    {
        Frame("fx-hit-star");
        var count = Fx.Info("hit-star")!.Ranges["count"];                // the numbers are the catalog's own
        Assert.Contains(PanelText.En.Number(count.From), PanelPage.Limits(PanelModel.Knobs[3], count, PanelText.En));
        Assert.Contains(PanelText.De.Number(count.From), PanelPage.Limits(PanelModel.Knobs[3], count, PanelText.De));
        Frame("count-10");                              // 4: past what was tried
        Run(0.3);
        Assert.Equal("count=4", _try.Adjustments);
        Assert.Contains(Frame().Marks, m => m is { What: "text", Text: "4" } && m.Colour.StartsWith("Ember"));

        var only = Fx.All.First(i => i.Ranges.GetValueOrDefault("speed")?.Only.Count > 0);
        Frame("reset");
        Frame("fx-" + only.Name);
        Frame("more-speed");
        Assert.Equal(only.Ranges["speed"].Only.Where(v => v > 1).Min(), _m[PanelModel.Knobs[1]]);
        Frame("speed-6");                               // 1.25 all the same
        Assert.Equal(1.25f, _m[PanelModel.Knobs[1]]);

        var no = Fx.All.First(i => i.Ranges.GetValueOrDefault("tint")?.Why is not null);
        Frame("fx-" + no.Name);
        Assert.Contains(PanelText.En["panel/limited"], Frame().Shown);
        foreach (var why in Fx.All.SelectMany(i => i.Ranges.Values).Select(r => r.Why).OfType<string>().Distinct())
            Assert.True(PanelText.Fr.Why(why) != why && PanelText.De.Why(why) != why, $"not translated: {why}");
    }

    [Fact]
    public void Colours_of_ones_own()
    {
        Frame("fx-aura-motes");
        Frame("tint-frost");
        Frame("mix");
        Assert.Equal(FxTint.Frost, _m.Mixing);
        var teal = new Color(10, 200, 150);
        Frame(mixed: teal);
        Run(0.3);
        Assert.Equal("tint=#0ac896", _try.Adjustments);  // it is seen while it is mixed
        Frame("mix-back");
        Run(0.3);
        Assert.Equal("tint=frost", _try.Adjustments);
        Frame("mix");
        Frame(mixed: teal);
        Frame("mix-keep");
        Assert.True(_m.Unsaved);
        Assert.Contains("tint-mix-#0ac896", Frame().Areas.Keys);
        Frame("tint-gold");
        Frame("tint-mix-#0ac896");
        Run(0.3);
        Assert.Equal("tint=#0ac896", _try.Adjustments);
        Frame("mix");
        Frame("mix-forget");
        Assert.Empty(_m.Mixes);
        for (var i = 0; i < 20; i++) { Frame("mix"); Frame(mixed: new Color((byte)(i * 10), 0, 90)); Frame("mix-keep"); }
        Assert.Equal(PanelModel.MostMixes, _m.Mixes.Count);
        Assert.Equal(new Color(190, 0, 90), _m.Mixes[^1]);
        Frame();                                        // and they fit in their row
    }

    [Fact]
    public void Chat_and_panel_are_one()
    {
        Assert.Null(_try.Do("hit-frost tint=blood size=3 on me", _ => { }));
        Run(0.05);
        Assert.Equal(("hit-frost", "blood", 3f, FxTry.Way.OnMe), (_m.Effect, _m.Tint, _m[PanelModel.Knobs[0]], _m.Where));
        Assert.Contains("!reveal", _m.Reveal ? Frame().Shown : ["!reveal"]);
        Assert.Null(_try.Do("bolt-star fly=20 > hit-star line", _ => { }));
        Run(0.05);
        Assert.True(_m.Many);
        Frame();
        Frame("tint-frost");
        Run(0.3);
        Frame("play");
        Assert.Contains("tint=frost line", _asked[^1]);
        Assert.Equal("", _m.Wrong);
        Assert.Null(PanelTake.Block(_m, out var note));
        Assert.Contains("several", note);
        Assert.Null(_try.Do("hit-star side=2", _ => { }));
        Run(0.05);
        Assert.Equal("side=2", _m.More);
        Assert.Contains(Frame().Shown, s => s.Contains("side=2"));
    }

    [Fact]
    public void Nothing_is_left_when_it_closes_and_nothing_is_sent_while_it_is_closed()
    {
        Frame("fx-aura-motes");
        Frame("repeat");
        Run(1);
        Assert.NotEqual(0, Fx.Everybody.Running);
        Frame("size-3");                                // not sent yet, and it never will be
        _desk.Ask(Ann, _m.Closed());
        Run(3);
        Assert.Equal((0, 0), (Fx.Everybody.Running, _desk.Open));
        Assert.False(_try.Repeats);
        var (asked, told, sent) = (_asked.Count, _told.Count, Game.Sent.Count);
        _try.Do("hit-star", _ => { });                  // chat alone: the closed panel hears nothing of it
        Run(3);
        Assert.Equal((asked, told), (_asked.Count, _told.Count));
        Assert.Equal(sent + 1, Game.Sent.Count);
        Assert.True(_desk.Show(Ann));                   // and it opens again with what chat did
        Assert.Equal("hit-star", _m.Effect);
        Frame("play");
        Assert.True(_m.Playing);
    }

    [Fact]
    public void Somebody_who_leaves_or_may_not_leaves_nothing_behind()
    {
        Frame("fx-aura-motes");
        Frame("repeat");
        _may = false;
        Frame("play");
        Assert.Equal(PanelDesk.Refused, _m.Wrong);
        Assert.Contains(PanelText.En["panel/refused"], Frame().Shown);
        Run(3);
        Assert.Equal((0, 0), (Fx.Everybody.Running, _desk.Open));

        _may = true;
        Assert.True(_desk.Show(Ann));
        Frame("play");
        Frame("repeat");
        _here = false;
        Run(3);
        Assert.Equal((0, 0), (Fx.Everybody.Running, _desk.Open));
        Assert.False(_desk.Show(Ann));
        for (uint i = 0; i < 1000; i++) _desk.Ask(Ann, new(i, "hit-star"));     // a flood is cut off
        _desk.Ask(Ann, new(1, new string('x', 5000)));
        _desk.Tick();
    }

    /// <summary>A sequence has colours of its own; the tint row reaches all of it, and what is taken along says so.</summary>
    [Fact]
    public void A_sequence_takes_a_tint_too()
    {
        Frame("fx-dawn-sanctuary");
        Frame("way-OnMe");
        Run(0.3);
        Color[] own = [.. Worn()];
        Assert.True(own.Length > 1 && own.Distinct().Count() > 1);
        Assert.Contains(PanelText.En["panel/own-colours"], Frame().Shown);
        Assert.Equal("""Fx.Play("dawn-sanctuary", who);""", PanelTake.CSharp(_m));
        Frame("tint-violet");
        Run(0.4);
        Assert.Equal("tint=violet over=150", _asked[^1]);
        Assert.All(Worn(), c => Assert.Equal(FxTint.Violet, c));                // while it plays
        Frame("play");
        Run(0.1);
        Assert.All(Worn(), c => Assert.Equal(FxTint.Violet, c));                // and from the start
        Assert.Equal("""Fx.Play("dawn-sanctuary tint=violet", who);""", PanelTake.CSharp(_m));
        Assert.Contains("(\"dawn-sanctuary tint=violet\", who.Value)", PanelTake.Contract(_m));
        Assert.Null(PanelTake.Block(_m, out _));
        Frame("tint-none");
        Run(0.3);
        Assert.Equal(own, Worn());                                              // back to its own

        IEnumerable<Color> Worn()
        {
            // as the player's game has it: the last play, and what was changed since
            var sent = Game.Sent.Select(s => Notes.Read(s.Note)).ToList();
            var at = sent.FindLastIndex(s => s.Show is not null);
            var show = sent[at].Show!;
            show.Advance(0.1, _ => Here);
            foreach (var change in sent.Skip(at + 1)) if (change.Op is ChangeOp op) show.Apply(op);
            show.Advance(0.5, _ => Here);
            return show.Groups[0].Select(s => show.Shade(new(s, null)).Tint with { A = 255 });
        }
    }

    [Fact]
    public void What_is_taken_along_works_as_it_is_written()
    {
        Frame("fx-hit-star");
        Frame("take");
        Assert.Equal(PanelWish.Take, Wish);
        Frame("tint-frost");
        Frame("size-8");
        Assert.Equal("""Fx.Play("hit-star tint=frost size=2", at);""", PanelTake.CSharp(_m));
        Assert.Equal("""
            var play = Context.Libraries.Bind(Kiln.Contracts.Glimmerfx.Server.Play);
            play.TryCall(Context.Libraries.World, ("hit-star tint=frost size=2", at.X, at.Y, at.Z));
            """.ReplaceLineEndings("\n"), PanelTake.Contract(_m));
        Assert.Equal("""{"vfx": { "name": "glimmerfx:hit-star", "tint": "#8fd9ff", "size": 2 }}""", $"{{{PanelTake.Block(_m, out var note)}}}");
        Assert.Equal("", note);
        Frame("reset");
        Frame("fx-aura-motes");
        Frame("way-OnMe");
        Frame("speed-2");
        Frame("up-4");
        Assert.Equal("""Fx.Play("aura-motes speed=0.5 up=1", who);""", PanelTake.CSharp(_m));
        Assert.Equal("""{"vfx": { "name": "glimmerfx:aura-motes", "offset": [0, 1, 0], "parameters": { "speed": 0.5, "count": 0.5 } }}""", $"{{{PanelTake.Block(_m, out note)}}}");
        Assert.Contains("count follows", note);
        // what burns has its colour from the library alone, so a block file has to say it
        _m.Choose("hit-flame");
        Assert.Contains("\"tint\": \"#ff7a2e\"", PanelTake.Block(_m, out _));
        Assert.DoesNotContain("tint", PanelTake.CSharp(_m));
        _m.Choose("aura-motes");
        // as the library plays it: a quarter is a quarter, and a loop that keeps its number keeps it
        _m.Turn(PanelModel.Knobs[1], 0.25f, 0);
        Assert.Contains("\"count\": 0.25", PanelTake.Block(_m, out _));
        foreach (var name in Show.Steady)
        {
            _m.Choose(name);
            _m.Turn(PanelModel.Knobs[1], 0.5f, 0);
            Assert.DoesNotContain("count", PanelTake.Block(_m, out note) + note);
        }
        // every effect, with everything turned: the texts are ones the library takes, and the block line is JSON
        foreach (var info in Fx.All)
        {
            _m.Choose(info.Name);
            foreach (var knob in PanelModel.Knobs) _m.Turn(knob, 1.35f, 0);
            _m.Dye("#40a0ff", 0);
            Assert.Null(Fx.Check(_m.Written));
            if (PanelTake.Block(_m, out _) is { } block) JsonDocument.Parse($"{{{block}}}").Dispose();
            else Assert.NotEmpty(info.Steps);
            Assert.Contains(_m.Written, PanelTake.All(_m, new(2026, 12, 22)));
        }
    }

    [Fact]
    public void Walking_leaves_a_strip()
    {
        Frame("fx-hit-star");
        Frame("walk");
        Assert.Equal(PanelWish.Walk, Wish);
        Frame("tint-frost");
        foreach (var text in (PanelText[])[PanelText.En, PanelText.Fr, PanelText.De])
        {
            var strip = new Paper(PanelPage.StripWidth - 44, PanelPage.StripHeight - 40);
            _page.Strip(strip, text, "F4", "Left", "Right", "Down");
            Assert.Contains("hit-star", strip.Shown);
            Assert.Contains("tint=frost", strip.Shown);
            Assert.Empty(strip.Areas);                  // it only shows
            Assert.True(strip.Cut.Count == 0, string.Join(" | ", strip.Cut));
            Assert.True(strip.Marks.All(m => m.At.Bottom <= strip.Height + 1), $"{text.Language}: lower than {strip.Height}");
        }
    }

    [Fact]
    public void Every_text_is_there_in_three_languages()
    {
        foreach (var text in (PanelText[])[PanelText.Fr, PanelText.De])
        {
            var missing = PanelText.English.Where(e => !text.Table.TryGetValue(e.Key, out var own) || own.En != e.Value || own.Text.Length == 0).Select(e => e.Key).ToArray();
            Assert.True(missing.Length == 0, $"{text.Language}, not translated or not from today's English: {string.Join(", ", missing)}");
            Assert.All(PanelText.English, e => Assert.Equal(Holes(e.Value), Holes(text[e.Key])));
        }
        var all = PanelText.English.Values.Concat(PanelText.Fr.Table.Values.Select(e => e.Text)).Concat(PanelText.De.Table.Values.Select(e => e.Text));
        Assert.All(all, s => Assert.DoesNotMatch("[\u2014\u2013!]", s));
        foreach (var word in Catalog.Wheres.Append(PanelModel.Sequences)) Assert.Contains("place/" + word, PanelText.English.Keys);
        foreach (var word in FxTint.All.Keys.Concat(Fx.All.Where(i => i.Owner is null).SelectMany(i => i.Tags))) Assert.Contains("colour/" + word, PanelText.English.Keys);
        Assert.Equal(("en", "fr", "de", "en"), (PanelText.For(null).Language, PanelText.For("fr-FR").Language, PanelText.For("de_at").Language, PanelText.For("pt-br").Language));

        static string[] Holes(string s) => [.. Regex.Matches(s, @"\{\d\}").Select(m => m.Value).Order()];
    }

    [Fact]
    public void The_pictures_are_there_and_small()
    {
        using var png = PanelStills.Open("panel/stills.png");
        Assert.InRange(png!.Length, 1, 1_000_000);
        var stills = new PanelStills();
        var without = Fx.All.Where(i => i.Steps.Count == 0 && stills.Cell(i.Name) is null).Select(i => i.Name).ToArray();
        // these have no still yet and get the panel's plain mark; take a name out when tools/panel_stills.py has its picture
        string[] waiting = ["aura-burst", "aura-burst-beast", "aura-gather", "aura-gather-beast", "aura-rise", "aura-scatter", "aura-scatter-beast", "blast-stomp",
            "cone-earth", "cone-mist", "ground-embers", "ground-land", "ground-skid", "ground-step", "ground-stride", "hit-blow"];
        Assert.Equal(waiting, without.Order(StringComparer.Ordinal));
        var (u0, v0, u1, v1) = stills.Cell("hit-star")!.Value;
        Assert.True(u0 >= 0 && v0 >= 0 && u1 <= 1 && v1 <= 1 && u1 > u0 && v1 > v0);
    }

    /// <summary>Writes the layout for tools/panel_layout.py when it is asked for: GLIMMERFX_LAYOUT is the folder.</summary>
    [Fact]
    public void The_layout_can_be_drawn()
    {
        Frame("fx-hit-star");
        Frame("tint-frost");
        Frame("size-8");
        Frame("count-10");
        Run(0.3);
        var sheets = new Dictionary<string, object>();
        foreach (var language in (string[])["en", "fr", "de"])
        {
            sheets[language] = Sheet(Frame(point: "count-9", text: In(language)));
            foreach (var place in (string[])["aura", PanelModel.Sequences])     // where the longest names are
            {
                _m.Filter(place: place);
                sheets[$"{language}-{place}"] = Sheet(Frame(text: In(language)));
            }
            _m.Filter(place: "");
            Frame("mix");
            sheets[language + "-mix"] = Sheet(Frame(text: In(language)));
            Frame("mix-back");
            var strip = new Paper(PanelPage.StripWidth - 44, PanelPage.StripHeight - 40);
            _page.Strip(strip, In(language), "F4", "Left", "Right", "Down");
            sheets[language + "-strip"] = Sheet(strip);
        }
        Assert.All(sheets.Values, Assert.NotNull);
        if (Environment.GetEnvironmentVariable("GLIMMERFX_LAYOUT") is { Length: > 0 } folder)
            File.WriteAllText(Path.Combine(folder, "layout.json"), JsonSerializer.Serialize(sheets));

        static object Sheet(Paper p) => new { p.Width, p.Height, Marks = p.Marks.Select(m => new object[] { m.What, m.At.X, m.At.Y, m.At.W, m.At.H, m.Text, m.Colour, m.Size, m.Align, m.Bold }).ToArray() };
    }
}

/// <summary>The panel in Kiln's own loader, where no game draws.</summary>
[Collection("library")]
public sealed class PanelModTests : IDisposable
{
    public void Dispose() => Failure.Tell();

    [Fact]
    public void The_window_the_strip_and_the_keys()
    {
        using var kiln = new KilnHarness(new() { Side = HarnessSide.HostingClient });
        var library = kiln.Load<GlimmerFXMod>();
        kiln.Step();
        kiln.Players.Join("Ada", position: new(10, 20, 30));
        kiln.Step();
        var folder = Directory.CreateTempSubdirectory("glimmerfx-panel-").FullName;
        File.WriteAllLines(Path.Combine(folder, "colours.txt"), ["#0ac896", "not a colour"]);
        var asked = new List<string?>();
        PanelGame? game = null;
        var inWorld = true;
        kiln.As(library, () => game = new(a => asked.Add(a.Line), folder, library.Context.Log, () => inWorld, work => work()));
        Assert.Null(KeyBindings.Find("glimmerfx.panel.walk"));         // nothing of it is there before it is first opened
        PanelState state = new(0, false, "hit-star", "tint=frost", FxTry.Way.Ahead, false, true, "");
        Say(state);
        Assert.False(game!.Up);                                     // only a server that opens it opens it
        Say(state with { Open = true });
        Assert.True(game.Up, kiln.DumpLogs());
        Assert.True(game.Screen!.IsOpen);
        Assert.Equal((true, false), (Key("walk").Enabled, Key("next").Enabled));

        Press("walk");
        Assert.Equal((true, true, false), (game.Up, game.Walking, game.Screen.IsOpen));
        Assert.True(Key("next").Enabled);
        Press("next");
        Assert.StartsWith("hit-", asked[^1]);
        Assert.EndsWith("tint=frost ahead", asked[^1]);
        Press("walk");
        Assert.Equal((false, true), (game.Walking, game.Screen.IsOpen));
        Assert.False(Key("next").Enabled);

        kiln.As(library, () => game.Screen.Close());                // Esc or the X
        Steps(1);
        Assert.False(game.Up);
        Assert.Null(asked[^1]);
        Assert.False(Key("walk").Enabled);
        var count = asked.Count;
        Steps(20);
        Assert.Equal(count, asked.Count);
        Say(state with { Open = true });
        Assert.True(game.Up && game.Screen.IsOpen);
        Press("walk");
        inWorld = false;                                            // out of the world: the strip goes too
        Steps(1);
        Assert.False(game.Up || game.Walking);
        Assert.True(library.IsLoaded, kiln.DumpLogs());

        // Kiln's test kit steps no player's world, so the test does it.
        void Steps(int count) => kiln.As(library, () => { for (var i = 0; i < count; i++) game!.Step(); });
        void Say(PanelState s) { kiln.As(library, () => game!.Receive(s)); Steps(2); }
        void Press(string key) { kiln.As(library, () => Key(key).OnPress!()); Steps(2); }
        static KeyBinding Key(string name) => KeyBindings.Find("glimmerfx.panel." + name)!;
    }

    [Theory]
    [InlineData(HarnessSide.DedicatedServer)]
    [InlineData(HarnessSide.HostingClient)]
    public void Where_no_panel_can_open_fx_answers_in_chat(HarnessSide side)
    {
        using var kiln = new KilnHarness(new() { Side = side });
        var library = kiln.Load<GlimmerFXMod>();
        kiln.Step();
        Assert.True(library.IsLoaded, library.Error ?? kiln.DumpLogs());
        var ada = kiln.Players.Join("Ada", rights: PlayerPermissions.KickBan, position: new(10, 20, 30));
        kiln.Step();
        var said = kiln.RunCommand(ada, "fx");
        Assert.True(said.Ok, $"{said.Error}\n{kiln.DumpLogs()}");
        Assert.Contains("/fx hit-star", string.Join('\n', said.Output));
        foreach (var line in (string[])["fx hit-star there", "fx beam-hold line there", "fx hit-star ahead"]) Assert.True(kiln.RunCommand(ada, line).Ok, kiln.DumpLogs());
        kiln.Step(20);
        Assert.True(library.IsLoaded, kiln.DumpLogs());
    }
}
