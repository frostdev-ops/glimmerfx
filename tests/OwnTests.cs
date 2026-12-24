// SPDX-License-Identifier: MIT
using System.IO.Compression;
using System.Numerics;
using System.Text;
using GlimmerFX;
using Kiln;
using Xunit;

namespace GlimmerFX.Tests;

/// <summary>A mod's own effects and motions, and the files that bring them.</summary>
[Collection("library")]
public sealed class OwnTests : WithNotebook
{
    private static readonly VfxId Slash = VfxId.Named("user", "slash");

    private void Own(double seconds = 0.8, string where = "hit", double? up = null) => Assert.True(Fx.AddEffect("user:slash", new() { Seconds = seconds, Where = where, Up = up }), string.Join('\n', Said));

    private static FxPlaceKey At(double ms, double side = 0, double up = 0, double ahead = 0, FxEase ease = FxEase.Linear) => new(ms, side, up, ahead, ease);

    private Notebook.Line Drawn => Assert.Single(Game.Lines, l => l.What is "at" or "on");
    private Notebook.Line Latest => Game.Lines.Last(l => l.What is "at" or "move");

    private static void Near(WorldPosition wanted, WorldPosition got, double by = 0.03) =>
        Assert.True(wanted.DistanceTo(got) <= by, $"{got} is not {wanted}");

    [Fact]
    public void Your_own_effect_plays_like_one_of_the_librarys()
    {
        Own();
        var play = Fx.Play("user:slash tint=frost size=2", Here);
        Game.Tick();
        Assert.Equal((Slash, FxTint.Frost, 2f), (Drawn.Vfx, Tint(Drawn.Values), Value(Drawn.Values, "size")));
        Game.Until(0.7);
        Assert.True(play.IsPlaying);
        Game.Until(0.9);
        Assert.False(play.IsPlaying);
        Assert.Equal(Slash, Fx.Id("user:slash"));
        Assert.Equal(("hit", 0.8f), (Fx.Info("user:slash")!.Where, Fx.Info("user:slash")!.Seconds));
        Assert.Equal("user:slash", Fx.Find(where: "hit")[^1].Name);          // the library's own come first
        Assert.Null(Fx.Check("hit-star; user:slash at=100"));
        Assert.Empty(Said);
    }

    [Fact]
    public void Your_own_effect_belongs_where_it_says_on_a_body_and_in_a_sequence()
    {
        Own(where: "aura", up: 1.4);
        Fx.Play("user:slash", Ann);
        Game.Tick();
        Assert.Equal((Slot.Root, 1.4f), (Drawn.Slot, Drawn.Offset.World.Y + Drawn.Offset.Local.Y));
        Assert.True(Fx.Add("user:double", "user:slash", "user:slash at=300 size=2"));
        Game.Lines.Clear();
        Fx.Play("user:double", Here);
        Game.Until(0.5);
        Assert.Equal(2, Game.Lines.Count(l => l.Vfx == Slash));
    }

    [Theory]
    [InlineData("slash", "hit", 1, "your mod's id")]
    [InlineData("glimmerfx:slash", "hit", 1, "your mod's id")]
    [InlineData("user:a b", "hit", 1, "your mod's id")]
    [InlineData("user:", "hit", 1, "your mod's id")]
    [InlineData("user:slash", "hitt", 1, "there is no \"where\" of \"hitt\"; there are hit")]
    [InlineData("user:slash", "hit", -1, "seconds is from 0")]
    [InlineData("user:slash", "hit", double.NaN, "seconds is from 0")]
    public void A_wrong_effect_is_said_and_left_out(string name, string where, double seconds, string why)
    {
        Assert.False(Fx.AddEffect(name, new() { Where = where, Seconds = seconds }));
        Assert.Contains(why, Assert.Single(Said));
        Assert.Null(Fx.Info(name));
    }

    [Fact]
    public void A_motion_takes_the_effect_along_its_keys()
    {
        Own(seconds: 1);
        Assert.True(Fx.AddMotion("user:swoop", new() { Place = [At(0), At(400, up: 2, ahead: 4), At(600, side: 1, up: 2, ahead: 4)] }));
        Fx.Play("user:slash motion=swoop", Here, new() { Turn = Fx.Towards(Vector3.UnitX) });
        Game.Tick();
        Near(Here, Drawn.At);
        Game.Until(0.2);
        Near(Here with { X = Here.X + 2, Y = Here.Y + 1 }, Latest.At, 0.06);     // ahead is +X: it turns with where the play looks
        Game.Until(0.6);
        Near(Here with { X = Here.X + 4, Y = Here.Y + 2, Z = Here.Z - 1 }, Latest.At, 0.06);
        Game.Until(0.9);
        Near(Here with { X = Here.X + 4, Y = Here.Y + 2, Z = Here.Z - 1 }, Latest.At, 0.06);     // after the last key it stays there
        Assert.Empty(Said);
    }

    [Theory]
    [InlineData(FxEase.Linear, 0.25)]
    [InlineData(FxEase.Soft, 0.15625)]
    [InlineData(FxEase.In, 0.0625)]
    [InlineData(FxEase.Out, 0.4375)]
    [InlineData(FxEase.Hold, 0)]
    public void Each_ease_goes_its_own_way_to_the_next_key(FxEase ease, double share)
    {
        var motion = Made(new() { Place = [At(100, ease: ease), At(500, up: 8)] });
        Assert.Equal(0, motion.At(0).Place.Y);          // before the first key: its value
        Assert.Equal(8 * share, motion.At(200).Place.Y, 4);
        Assert.Equal(8, motion.At(500).Place.Y);
    }

    [Fact]
    public void A_curved_way_goes_smoothly_through_its_keys()
    {
        var motion = Made(new() { Curved = true, Place = [At(0), At(100, side: 1), At(200, side: 1, up: 1), At(300, up: 1)] });
        Assert.Equal(new Vector3(1, 0, 0), motion.At(100).Place);
        // Catmull-Rom half way between the second and the third key: -1/16 of the outer two and 9/16 of the inner two
        Assert.Equal(1.125f, motion.At(150).Place.X, 5);
        Assert.Equal(0.5f, motion.At(150).Place.Y, 5);
    }

    [Fact]
    public void A_loop_begins_again_after_its_last_key_and_colours_mix_as_light()
    {
        var motion = Made(new() { Loop = true, Size = [new(0, 1), new(200, 3)], Tint = [new(0, new(0, 0, 0)), new(400, new(255, 255, 255))] });
        Assert.Equal(2, motion.At(500).Size);           // 500 of a loop of 400 is 100
        Assert.Equal(3, motion.At(300).Size);
        Assert.Equal(new Color(188, 188, 188), motion.At(200).Tint);    // half of the light, not half of the number
        Assert.Equal((1f, 1f, 0f), (motion.At(200).Brightness, motion.At(200).Count, motion.At(200).Yaw));
    }

    [Fact]
    public void A_loop_that_has_run_for_a_day_is_as_smooth_as_a_new_one()
    {
        var motion = Made(new() { Loop = true, Place = [At(0), At(1000, up: 8)], Size = [new(0, 1), new(700, 3)] });
        foreach (var ms in (double[])[0, 0.5, 16.25, 333.125, 999.875]) Assert.Equal(motion.At(ms), motion.At(86_400_000 + ms));
    }

    [Fact]
    public void What_a_motion_makes_as_small_as_nothing_is_not_seen_and_comes_back()
    {
        // a sprite of size 0 is nowhere, and Kiln takes away for good what is nowhere
        Own(seconds: 1);
        Assert.True(Fx.AddMotion("user:pop", new() { Size = [new(0, 0), new(400, 2)] }));
        Fx.Play("user:slash motion=pop tint=frost", Here);
        Game.Tick();
        Assert.Equal((0.01f, FxTint.Frost with { A = 0 }), (Value(Drawn.Values, "size"), Tint(Drawn.Values)));
        Game.Until(0.2);
        Assert.Equal(1, Game.Set("size"), 2);
        Assert.Equal(FxTint.Frost, Game.Last("tint").Tint);
    }

    [Fact]
    public void A_steady_loop_keeps_its_sprites_at_any_speed()
    {
        foreach (var (name, steady, count) in new[] { ("user:ring", true, 2f), ("user:motes", false, 1f) })
        {
            Assert.True(Fx.AddEffect(name, new() { Seconds = 0, Steady = steady }));
            Game.Lines.Clear();
            Fx.Play(name + " speed=0.5 count=2", Here);
            Game.Tick();
            Assert.Equal((0.5f, count), (Value(Drawn.Values, "speed"), Drawn.Values!.Has("count") ? Value(Drawn.Values, "count") : 1));
        }
    }

    [Fact]
    public void Following_a_motion_leaves_nothing_to_clean_up()
    {
        Own(seconds: 0);
        var play = Fx.Play("user:slash motion=m", Here);
        Assert.True(play.Move(new FxMotion
        {
            Loop = true, Curved = true, Place = [At(0), At(400, up: 2), At(900, side: 1)], Turn = [new(0, 0, 0), new(900, 90, 10)],
            Size = [new(0, 1), new(500, 2)], Brightness = [new(0, 1), new(500, 2)], Count = [new(0, 1), new(500, 2)], Tint = [new(0, FxTint.Red), new(500, FxTint.Blue)],
        }));
        Said.Clear();
        Game.Until(0.2);
        var (show, sum) = (play.Show, 0f);
        long Used(int ticks)
        {
            var before = GC.GetAllocatedBytesForCurrentThread();
            for (var i = 0; i < ticks; i++)
            {
                show.Advance(0.016, _ => null);
                foreach (var part in show.Parts) sum += show.Place(part, carried: true).Scale + show.Shade(part).Size;
            }
            return GC.GetAllocatedBytesForCurrentThread() - before;
        }
        Used(100);
        Assert.Equal(Used(10), Used(1000));         // what a call costs once, and nothing for a tick
        Assert.True(sum > 0);
    }

    private Motion Made(FxMotion motion)
    {
        var wrong = new List<string>();
        var made = Motion.Of(motion, wrong);
        Assert.True(made is not null, string.Join('\n', wrong));
        return made!;
    }

    [Fact]
    public void Size_brightness_and_tint_follow_the_keys_and_a_tint_for_the_play_wins()
    {
        Own(seconds: 1);
        Assert.True(Fx.AddMotion("user:grow", new()
        {
            Size = [new(0, 1), new(400, 3)], Brightness = [new(0, 0.5)], Tint = [new(0, FxTint.Red, FxEase.Hold), new(200, FxTint.Blue)],
        }));
        var play = Fx.Play("user:slash motion=grow tint=green size=2", Here);
        Game.Tick();
        Assert.Equal((FxTint.Red, 0.5f, 2f), (Tint(Drawn.Values), Value(Drawn.Values, "brightness"), Value(Drawn.Values, "size")));
        Game.Until(0.4);
        Assert.Equal(FxTint.Blue, Game.Last("tint").Tint);
        Assert.Equal(6, Game.Set("size"), 2);
        play.Set(new() { Tint = FxTint.Gold });
        Game.Until(0.6);
        Assert.Equal(FxTint.Gold, Game.Last("tint").Tint);
    }

    [Fact]
    public void Speed_runs_the_keys_faster()
    {
        Own(seconds: 2);
        Assert.True(Fx.AddMotion("user:rise", new() { Place = [At(0), At(1000, up: 10)] }));
        Fx.Play("user:slash motion=rise speed=2", Here);
        Game.Until(0.25);
        Near(Here with { Y = Here.Y + 5 }, Latest.At, 0.25);
    }

    [Fact]
    public void On_somebody_it_is_carried_from_the_start_and_goes_the_way_they_looked()
    {
        Own(seconds: 1);
        Assert.True(Fx.AddMotion("user:out", new() { Place = [At(0), At(400, ahead: 4)] }));
        Game.Faces[Ann] = 90;       // +X
        Game.Server = false;
        Fx.Play("user:slash motion=out", Ann);
        Game.Tick();
        Assert.Equal("at", Drawn.What);         // Kiln could not move what is attached
        Near(Here with { Y = Here.Y + 1.05 }, Drawn.At);
        Game.People[Ann] = Here with { Z = Here.Z + 3 };
        Game.Until(0.5);
        // a client alone cannot tell where somebody looks: +Z then
        Near(Here with { Y = Here.Y + 1.05, Z = Here.Z + 7 }, Latest.At, 0.05);
    }

    [Theory]
    [InlineData("user:slash motion=out size=2 yaw=90 spin=360")]
    [InlineData("user:slash motion=out size=2 yaw=90 spin=360; hit-star")]       // alone or beside others: the same way
    public void The_words_of_an_effect_turn_it_and_not_its_way(string text)
    {
        Own(seconds: 1);
        Assert.True(Fx.AddMotion("user:out", new() { Place = [At(0), At(400, ahead: 4)] }));
        Fx.Play(text, Here, new() { Turn = Fx.Towards(Vector3.UnitX) });
        Game.Until(0.5);
        var last = Game.Lines.Last(l => l.What == "move" && l.Handle == Game.Lines.First(o => o.Vfx == Slash).Handle);
        Near(Here with { X = Here.X + 4 }, last.At);
        Assert.True(Math.Abs(last.Turn!.Value.W) > 0.999, $"{last.Turn}");      // all the way round: 90 of the play, 90 said, 180 spun
    }

    [Fact]
    public void A_running_play_takes_a_motion_and_gives_it_up()
    {
        Own(seconds: 5);
        var play = Fx.Play("user:slash", Here);
        Game.Until(0.5);
        Assert.True(play.Move(new FxMotion { Place = [At(0), At(1000, up: 10)] }));
        Game.Until(1.0);
        Near(Here with { Y = Here.Y + 5 }, Latest.At, 0.15);       // its time starts when it is given
        Assert.True(play.Move(new FxMotion()));
        Game.Until(1.2);
        Near(Here, Latest.At);
        Assert.True(play.Move(new(Here.X, Here.Y, Here.Z + 1)));     // still a place
        Assert.False(play.Move(new FxMotion { Size = [new(0, -1)] }));
        Assert.Contains("size[0]: -1 is out of range", Assert.Single(Said));
    }

    [Fact]
    public void A_wrong_motion_is_said_with_its_place()
    {
        Assert.False(Fx.AddMotion("user:bad", new() { Place = [At(100), At(100)], Turn = [new(-1, 0, 0)], Count = [.. Enumerable.Range(0, 33).Select(i => new FxKey(i, 1))] }));
        Assert.Equal(3, Said.Count);
        Assert.Contains(Said, s => s.Contains("place[1]: the keys of a track go in the order of their times"));
        Assert.Contains(Said, s => s.Contains("turn[0]: a time is from 0"));
        Assert.Contains(Said, s => s.Contains("count: 33 keys; 32 is the most"));
        Said.Clear();
        Assert.True(Fx.AddMotion("user:swoop", new()));
        Assert.Contains("there is no motion \"user:swop\"; close to it: user:swoop", Fx.Check("hit-star motion=swop"));
        Assert.Null(Fx.Check("hit-star motion=none; hit-star motion=swoop"));
    }

    [Fact]
    public void A_sequence_does_not_take_the_place_of_the_effect_it_plays()
    {
        Own();
        Assert.False(Fx.Add("user:slash", "user:slash", "hit-star at=100"));
        Assert.Contains("your effect of that name is one of its steps", Assert.Single(Said));
        Assert.Empty(Fx.Info("user:slash")!.Steps);
        Assert.Contains("\"where\":\"hit\"", Catalog.Json("user:slash"));
    }

    [Fact]
    public void What_the_log_repeats_of_a_name_is_one_line_and_no_page()
    {
        Assert.False(Fx.AddEffect("user:a\n\u001b[31mb" + new string('x', 5000), new() { Seconds = 1 }));
        var line = Assert.Single(Said);
        Assert.True(line.Length < 1100 && !line.Any(char.IsControl), line);
    }

    [Fact]
    public void What_a_mod_added_goes_when_it_is_unloaded_or_loaded_again()
    {
        Own();
        Assert.True(Fx.AddMotion("user:a", new()));
        Assert.True(Fx.AddMotion("user:b", new()));
        Catalog.Forget(Fx.Stage.Loaded);
        Game.Loading = new();                   // loaded again: it adds what it still has
        Own();
        Assert.True(Fx.AddMotion("user:a", new()));
        Catalog.Forget(Fx.Stage.Loaded);
        Assert.Equal(["user:a"], Catalog.MotionNames);
        Assert.NotNull(Fx.Info("user:slash"));
        Game.Mods.Clear();
        Catalog.Forget(Fx.Stage.Loaded);
        Assert.Empty(Catalog.MotionNames);
        Assert.Null(Fx.Info("user:slash"));
    }

    [Fact]
    public void The_chat_command_lists_and_plays_what_mods_brought()
    {
        Own(seconds: 5);
        Assert.True(Fx.AddMotion("user:swoop", new() { Place = [At(0, up: 2)] }));
        var said = new List<string>();
        var one = new FxTry(Ann, _ => (Here, Quaternion.Identity));
        Assert.Null(one.Do("list motions", said.Add));
        Assert.Contains("user:swoop", said);
        said.Clear();
        Assert.Null(one.Do("list mods", said.Add));
        Assert.Contains(said, s => s.StartsWith("user:slash:"));
        Game.Server = true;
        Assert.Null(one.Do("user:slash motion=user:swoop", said.Add));
        Fx.Tick(server: true);
        Assert.Equal("user:slash motion=user:swoop", one.Now!.Effect);
        Assert.Null(one.Do("user:slash; hit-star", said.Add));
        Assert.Null(one.Do("motion=user:swoop", said.Add));
        Assert.Contains("there is no motion \"nope\"", one.Do("motion=nope", said.Add) ?? string.Join('\n', Said));
        one.End();
    }

    // ---- the server and the players ----

    private static readonly EntityId Zed = new(9);

    // What the server sends, read by a player's game that has added nothing itself.
    private List<byte[]> FromServer(Func<FxPlay> start, Action<FxPlay>? then = null)
    {
        Game.Server = true;
        Game.People[Zed] = Here with { X = Here.X + 2 };
        Game.Players.Add(new(1, Zed, null, false));
        var play = start();
        Game.Server = false;
        Fx.Tick(server: true);
        if (then is not null)
        {
            then(play);
            Game.Now += 0.5;
            Fx.Tick(server: true);
        }
        return [.. Game.Sent.Select(s => s.Note)];
    }

    [Fact]
    public void A_players_game_gets_own_effects_and_motions_with_the_play()
    {
        Own(seconds: 2);
        Assert.True(Fx.AddMotion("user:rise", new() { Place = [At(0), At(1000, up: 10)] }));
        var notes = FromServer(() => Fx.Play("user:slash motion=rise", Here));
        Catalog.Forget(_ => false);             // the player's game never added them
        Fx.Local.Receive(Assert.Single(notes));
        Fx.Tick(server: false);
        Assert.Equal(Slash, Drawn.Vfx);
        for (var i = 0; i < 50; i++) { Game.Now += 0.01; Fx.Tick(server: false); }
        Near(Here with { Y = Here.Y + 5 }, Latest.At, 0.15);
        Assert.Empty(Said);
    }

    [Fact]
    public void A_motion_given_later_reaches_the_players_and_one_who_comes_late()
    {
        Own(seconds: 0);        // a loop: who comes late sees it too
        var notes = FromServer(() => Fx.Play("user:slash", Here), p => Assert.True(p.Move(new FxMotion { Loop = true, Size = [new(0, 2)], Place = [At(0, up: 3)] })));
        Assert.Equal(2, notes.Count);
        Game.Players.Add(new(2, Zed, null, false));
        Game.Now += 2;
        Fx.Tick(server: true);                  // somebody comes near
        var late = Game.Sent.Last();
        Assert.Equal(2UL, late.To);
        Catalog.Forget(_ => false);
        Fx.Local.Receive(late.Note);
        Fx.Tick(server: false);
        Near(Here with { Y = Here.Y + 3 }, Drawn.At);
        Assert.Equal(2, Value(Drawn.Values, "size"));
    }

    [Fact]
    public void What_comes_after_brings_its_own()
    {
        Own(seconds: 1);
        Assert.True(Fx.AddMotion("user:up", new() { Place = [At(0, up: 2)] }));
        var notes = FromServer(() => Fx.Play("hit-star", Here), p => p.Then("user:slash motion=up"));
        Catalog.Forget(_ => false);
        foreach (var note in notes) Fx.Local.Receive(note);
        for (var i = 0; i < 300; i++) { Fx.Tick(server: false); Game.Now += 0.01; }
        var after = Game.Lines.Single(l => l.Vfx == Slash);
        Near(Here with { Y = Here.Y + 2 }, after.At);
        Assert.Empty(Said);
    }

    [Fact]
    public void A_steady_effect_is_steady_for_the_players_too()
    {
        Assert.True(Fx.AddEffect("user:ring", new() { Seconds = 0, Steady = true }));
        var notes = FromServer(() => Fx.Play("user:ring speed=0.5 count=2", Here));
        Catalog.Forget(_ => false);
        Fx.Local.Receive(Assert.Single(notes));
        Fx.Tick(server: false);
        Assert.Equal(2, Value(Drawn.Values, "count"));
    }

    [Fact]
    public void A_damaged_note_costs_nothing_but_itself()
    {
        Own(seconds: 0);
        Assert.True(Fx.AddMotion("user:m", new() { Loop = true, Place = [At(0), At(300, up: 1), At(600)], Tint = [new(0, FxTint.Red), new(600, FxTint.Blue)] }));
        var notes = FromServer(() => Fx.Play("user:slash motion=m; hit-star at=200", Here), p => { p.Move(new FxMotion { Size = [new(0, 0), new(90, 2)] }); p.Then("user:slash motion=m for=300"); });
        Assert.Equal(3, notes.Count);
        Catalog.Forget(_ => false);
        var random = new Random(5);
        for (var round = 0; round < 3000; round++)
        {
            foreach (var note in notes)
            {
                var bad = (byte[])note.Clone();
                if (random.Next(4) == 0) bad = bad[..random.Next(bad.Length)];
                else for (var n = random.Next(1, 4); n > 0; n--) bad[random.Next(2, bad.Length)] = (byte)random.Next(256);
                Fx.Local.Receive(bad);
            }
            for (var i = 0; i < 2; i++) { Fx.Tick(server: false); Game.Now += 0.05; }
            if (round % 100 == 0) { Fx.Local.Clear(); Game.Lines.Clear(); }
        }
        Fx.Local.Clear();
        Game.Lines.Clear();
        foreach (var note in notes) Fx.Local.Receive(note);
        Fx.Tick(server: false);
        Assert.Equal(Slash, Drawn.Vfx);
    }

    [Theory]
    [InlineData(0, 0, 1)]                   // two keys at one time
    [InlineData(5, 1, 1)]
    [InlineData(0, float.NaN, 1)]
    [InlineData(0, 1, float.PositiveInfinity)]
    [InlineData(0, 1, 1e30f)]
    public void Keys_that_cannot_be_are_not_read(float first, float second, float to)
    {
        var w = new NetWriter();
        new Motion([null, null, new Motion.Track([first, second], [1, to], [default, default]), null, null, null], false, false).Write(w);
        var note = w.ToArray();
        Assert.Throws<NetFormatException>(() => { var r = new NetReader(note); Motion.Read(ref r); });
    }

    [Fact]
    public void A_plain_play_is_sent_without_anything_at_its_end()
    {
        // the last byte of a note of 0.1.0 says whether it pulses: a game that has 0.1.0 reads this one as it always did
        var note = FromServer(() => Fx.Play("hit-star", Here))[0];
        Assert.Equal(0, note[^1]);
        Assert.NotNull(Notes.Read(note).Show);
    }

    // ---- files ----

    private bool AddFile(string text)
    {
        Game.Files["user/glimmer/my.json"] = text;
        return Fx.AddFile("glimmer/my.json");
    }

    [Fact]
    public void A_file_brings_effects_motions_and_sequences_under_the_mods_name()
    {
        Assert.True(AddFile("""
            { "glimmerfx": 1, // as the Effect Builder writes it
              "sequences": {
                "twice": ["combo > slash at=300 tint=frost"],
                "combo": ["cast-spark", "user:slash motion=swoop at=200", "hit-star motion=swoop > slash"],
              },
              "motions": { "swoop": { "place": [{ "at": 0, "to": [0, 0, 0] }, { "at": 400, "to": [0, 1.5, 2], "ease": "soft" }], "curved": true,
                                      "turn": [{ "at": 0, "to": [0, 0], "ease": "line" }, { "at": 400, "to": [90, -10] }], "size": [{ "at": 0, "to": 2 }],
                                      "brightness": [{ "at": 0, "to": 1 }], "count": [{ "at": 0, "to": 1 }], "tint": [{ "at": 0, "to": "#40a0ff" }], "loop": false } },
              "effects": { "slash": { "seconds": 0.8, "where": "hit", "up": 1.2 } } }
            """), string.Join('\n', Said));
        Assert.Equal(["user:swoop"], Catalog.MotionNames);
        Assert.Equal((0.8f, "hit"), (Fx.Info("user:slash")!.Seconds, Fx.Info("user:slash")!.Where));
        Assert.Equal(["cast-spark", "user:slash motion=swoop at=200", "hit-star motion=swoop > user:slash"], Fx.Info("user:combo")!.Steps);
        Assert.Equal(["user:combo > user:slash at=300 tint=frost"], Fx.Info("user:twice")!.Steps);
        Fx.Play("user:twice", Here);
        Game.Until(5);
        Assert.Equal(3, Game.Lines.Count(l => l.Vfx == Slash));
        Assert.Empty(Said);
    }

    [Theory]
    [InlineData("""{ "glimmerfx": 1, "motion": {} }""", "there is no \"motion\" here; there are motions")]
    [InlineData("""{ "motions": {} }""", "it has to say \"glimmerfx\": 1")]
    [InlineData("""{ "glimmerfx": 2 }""", "written for a newer GlimmerFX")]
    [InlineData("""{ "glimmerfx": 1, }}""", "line 1, column")]
    [InlineData("""[1]""", "this has to be an object")]
    [InlineData("""{ "glimmerfx": 1, "effects": { "a": {} } }""", "effects.a: say how long it takes")]
    [InlineData("""{ "glimmerfx": 1, "effects": { "a": { "second": 1, "seconds": 1 } } }""", "effects.a: there is no \"second\" here; there are seconds")]
    [InlineData("""{ "glimmerfx": 1, "effects": { "a": { "seconds": "1" } } }""", "effects.a.seconds: this has to be a number")]
    [InlineData("""{ "glimmerfx": 1, "effects": { "a b": { "seconds": 1 } } }""", "effects.a b: a name is one word")]
    [InlineData("""{ "glimmerfx": 1, "effects": { "other:a": { "seconds": 1 } } }""", "without a mod's id")]
    [InlineData("""{ "glimmerfx": 1, "motions": { "m": { "place": [{ "at": 0, "to": [0, 0, 0] }, { "at": 1, "to": [0, 0, 0], "ease": "sof" }] } } }""", "motions.m.place[1].ease: there is no ease \"sof\"")]
    [InlineData("""{ "glimmerfx": 1, "motions": { "m": { "place": [{ "at": 0, "to": [0, 0] }] } } }""", "motions.m.place[0].to: \"to\" is 3 numbers here")]
    [InlineData("""{ "glimmerfx": 1, "motions": { "m": { "tint": [{ "at": 0, "to": "bleu" }] } } }""", "motions.m.tint[0].to: a colour is like")]
    [InlineData("""{ "glimmerfx": 1, "motions": { "m": { "size": [{ "to": 1 }] } } }""", "motions.m.size[0]: a key says when and what")]
    [InlineData("""{ "glimmerfx": 1, "motions": { "m": { "size": [{ "at": 5, "to": 1 }, { "at": 1, "to": 1 }] } } }""", "motions.m: \"user:m\" is not added: size[1]")]
    [InlineData("""{ "glimmerfx": 1, "sequences": { "s": ["hit-sta"] } }""", "there is no effect \"hit-sta\"")]
    [InlineData("""{ "glimmerfx": 1, "sequences": { "s": "hit-star" } }""", "sequences.s: this has to be a list of lines")]
    [InlineData("""{ "glimmerfx": 1, "sequences": { "a": ["b"], "b": ["a"] } }""", "is not added")]
    public void A_mistake_in_a_file_is_said_with_its_place(string text, string why)
    {
        Assert.False(AddFile(text));
        Assert.Contains(Said, s => s.Contains("glimmer/my.json") && s.Contains(why));
    }

    [Fact]
    public void A_file_that_is_no_text_is_said_so()
    {
        Game.Raw["user/glimmer/my.json"] = Encoding.Unicode.GetBytes("\ufeff{ \"glimmerfx\": 1 }");
        Assert.False(Fx.AddFile("glimmer/my.json"));
        Assert.Contains("save it as UTF-8", Assert.Single(Said));
        Game.Raw["user/glimmer/my.json"] = [0xef, 0xbb, 0xbf, .. "{ \"glimmerfx\": 1, \"motions\": { \"m\": {} } }"u8];
        Assert.True(Fx.AddFile("glimmer/my.json"));
        Assert.Equal(["user:m"], Catalog.MotionNames);
        Game.Raw.Clear();
        Assert.False(AddFile("""{ "glimmerfx": 1, "effects": { "a": { "seconds": 1, "about": "\ud83d" } } }"""));
        Assert.Contains("half a character", Said[^1]);
        Assert.False(AddFile($$"""{ "glimmerfx": 1, "sequences": { "s": [{{string.Join(", ", Enumerable.Repeat("\"hit-star\"", 65))}}] } }"""));
        Assert.Contains("sequences.s: 65 lines; 64 is the most", Said[^1]);
    }

    [Fact]
    public void What_is_fine_in_a_file_is_added_all_the_same()
    {
        Assert.False(AddFile("""{ "glimmerfx": 1, "effects": { "good": { "seconds": 1 }, "bad": {} }, "sequences": { "s": ["good"], "t": ["nothing-here"] } }"""));
        Assert.NotNull(Fx.Info("user:good"));
        Assert.NotNull(Fx.Info("user:s"));
        Assert.Null(Fx.Info("user:bad"));
        Assert.Null(Fx.Info("user:t"));
    }

    [Theory]
    [InlineData("../other/file.json")]
    [InlineData("glimmer/../../file.json")]
    [InlineData("/etc/passwd")]
    [InlineData("C:\\file.json")]
    [InlineData("glimmer//x.json")]
    [InlineData("")]
    public void Only_a_file_inside_the_mods_folder_is_read(string path)
    {
        Game.Files["user/" + path] = """{ "glimmerfx": 1 }""";
        Assert.False(Fx.AddFile(path));
        Assert.Contains("is not a file of your mod", Assert.Single(Said));
    }

    [Fact]
    public void A_file_is_read_from_a_folder_or_a_package()
    {
        var folder = Directory.CreateTempSubdirectory("glimmerfx-files-").FullName;
        Directory.CreateDirectory(Path.Combine(folder, "glimmer"));
        File.WriteAllText(Path.Combine(folder, "glimmer", "a.json"), "in the folder");
        File.WriteAllBytes(Path.Combine(folder, "glimmer", "big.json"), new byte[FxFile.MostBytes + 1]);
        var package = Path.Combine(folder, "mod.kiln");
        using (var zip = ZipFile.Open(package, ZipArchiveMode.Create))
        {
            using (var one = zip.CreateEntry("glimmer/a.json").Open()) one.Write("in the package"u8);
            using var big = zip.CreateEntry("glimmer/big.json").Open();
            big.Write(new byte[FxFile.MostBytes + 1]);
        }
        foreach (var (mod, text) in new[] { (folder, "in the folder"), (package, "in the package") })
        {
            Assert.Equal(text, Encoding.UTF8.GetString(FxFile.Bytes(mod, "glimmer/a.json", out _)!));
            Assert.Null(FxFile.Bytes(mod, "glimmer/big.json", out var big));
            Assert.Contains("larger than", big);
            Assert.Null(FxFile.Bytes(mod, "glimmer/none.json", out var none));
            Assert.Contains(FxFile.CopyLine, none);
        }
        Assert.Null(FxFile.Bytes(Path.Combine(folder, "gone"), "glimmer/a.json", out var why));
        Assert.Contains("not there", why);
        Directory.Delete(folder, recursive: true);
    }

    [Fact]
    public void The_contract_adds_a_file_and_gives_a_play_a_motion()
    {
        Game.Files["user/glimmer/my.json"] = """{ "glimmerfx": 1, "effects": { "slash": { "seconds": 5 } }, "motions": { "up": { "place": [{ "at": 0, "to": [0, 2, 0] }] } } }""";
        var contract = new Contract(() => "user");
        Assert.True(contract.AddFile("glimmer/my.json"));
        var play = contract.Play(("user:slash", Here.X, Here.Y, Here.Z));
        Game.Until(0.1);
        Assert.True(contract.Change((play, "motion=up")));
        Game.Until(0.3);
        Near(Here with { Y = Here.Y + 2 }, Latest.At);
        Assert.True(contract.Change((play, "motion=none")));
        Game.Until(0.5);
        Near(Here, Latest.At);
        Assert.Empty(Said);
        Assert.True(contract.Change((play, "motion=sideways")));
        Assert.Contains("there is no motion \"user:sideways\"", Assert.Single(Said));
        Assert.False(contract.AddFile("glimmer/none.json"));
    }
}
