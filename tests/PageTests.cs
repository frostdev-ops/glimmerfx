// SPDX-License-Identifier: MIT
using System.Globalization;
using System.Numerics;
using System.Text.Json;
using GlimmerFX;
using Kiln;
using Xunit;

namespace GlimmerFX.Tests;

/// <summary>What the Effect Builder shows is what the library plays. page-plays.json has random plays with keyframes as the page exports them, and
/// what the page's own rules say at some moments of each: place, turn, scale, tint, alpha, size, speed, brightness and count of every effect.</summary>
[Collection("library")]
public sealed class PageTests : WithNotebook
{
    private sealed record Moment(double T, double[]?[] Parts);
    private sealed record Case(string Kind, string Play, string? File, Moment[] At);

    // the page's stage: a hand here, and a chest over there that looks back
    private static readonly Vector3 Hand = new(0.29f, 1.3f, 0.56f), Far = new(0, 1.2f, 10.55f);
    private static WorldPosition Off(Vector3 by) => new(Here.X + by.X, Here.Y + by.Y, Here.Z + by.Z);

    [Fact]
    public void A_play_is_the_same_on_the_page_and_in_the_library()
    {
        var cases = JsonSerializer.Deserialize<Case[]>(File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "page-plays.json")), JsonSerializerOptions.Web)!;
        var (wrong, seen, levels) = (new List<string>(), 0, 0);
        double place = 0, turn = 0, share = 0;
        foreach (var (c, n) in cases.Select((c, n) => (c, n)))
        {
            Fx.Reset();
            Catalog.Forget(_ => false);
            Game.Now = 0;
            Game.Faces[Ann] = 0;
            Game.Files["user/glimmer/page.json"] = c.File ?? """{ "glimmerfx": 1 }""";
            Assert.True(Fx.AddFile("glimmer/page.json"), $"{n}: {string.Join('\n', Said)}");
            var play = c.Kind switch { "on" => Fx.Play(c.Play, Ann), "line" => Fx.Line(c.Play, Off(Hand), Off(Far)), _ => Fx.Fly(c.Play, Off(Hand), Off(Far)) };
            Fx.Tick(server: false);
            foreach (var (t, parts) in c.At)
            {
                while (t - Game.Now > 0.4) { Game.Now += 0.4; Fx.Tick(server: false); }
                Game.Now = t;
                Fx.Tick(server: false);
                for (var i = 0; i < parts.Length; i++)
                {
                    if (parts[i] is not { } page) continue;
                    if (play.Show.Parts.ElementAtOrDefault(i) is not { Begun: true, Done: false } part) { wrong.Add($"{n} at {t}: {c.Play} [{i}] does not play"); continue; }
                    var (pose, shades) = (play.Show.Place(part, carried: true), play.Show.Shade(part));
                    seen++;
                    var by = pose.At.DistanceTo(Off(new((float)page[0], (float)page[1], (float)page[2])));
                    var round = 1 - Math.Abs(Quaternion.Dot(pose.Turn ?? Quaternion.Identity, new((float)page[3], (float)page[4], (float)page[5], (float)page[6])));
                    double[] mine = [pose.Scale, shades.Size, shades.Speed, shades.Brightness, shades.Count], theirs = [page[7], page[12], page[13], page[14], page[15]];
                    var off = mine.Zip(theirs, (a, b) => Math.Abs(a - b) / Math.Max(1, Math.Abs(b))).Max();
                    int[] colours = [shades.Tint.R, shades.Tint.G, shades.Tint.B, shades.Tint.A];
                    var level = colours.Select((v, k) => Math.Abs(v - (int)page[8 + k])).Max();
                    (place, turn, share) = (Math.Max(place, by), Math.Max(turn, round), Math.Max(share, off));
                    if (level == 1) levels++;       // the last step of rounding
                    if (by > 1e-3 || round > 1e-5 || off > 1e-3 || level > 1)
                        wrong.Add(string.Create(CultureInfo.InvariantCulture, $"{n} at {t}: {c.Kind} {c.Play} [{i}] {by:0.#####} m off, turn {round:0.#######}, numbers {string.Join(' ', mine)} and not {string.Join(' ', theirs)}, colour {string.Join(' ', colours)} and not {string.Join(' ', page[8..12])}"));
                }
            }
            play.Stop();
        }
        var sum = string.Create(CultureInfo.InvariantCulture, $"{cases.Length} plays, {seen} looks; most off: {place:0.######} m, turn {turn:0.########}, numbers {share:0.#######}; {levels} looks with a colour one level off");
        TestContext.Current.TestOutputHelper?.WriteLine(sum);
        Assert.True(wrong.Count == 0, $"{wrong.Count} of {sum}\n{string.Join('\n', wrong.DistinctBy(w => w.Split(' ')[0]).Take(50))}");
        Assert.True(seen > cases.Length, sum);
        Assert.Empty(Said);
    }
}
