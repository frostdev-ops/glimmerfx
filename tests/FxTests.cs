// SPDX-License-Identifier: MIT
using System.Numerics;
using System.Text.Json;
using GlimmerFX;
using Kiln;
using Xunit;

namespace GlimmerFX.Tests;

/// <summary>The game's place: writes down what the library asks for, and lets a test turn the clock and put people somewhere.</summary>
internal sealed class Notebook : IStage, IWire
{
    internal sealed record Line(string What, VfxHandle Handle, VfxId Vfx, WorldPosition At, Quaternion? Turn, float Scale, VfxParams? Values, TimeSpan? Lifetime, Offset Offset, Slot Slot, double When, string Name = "", float Value = 0, Color Tint = default);

    internal readonly List<Line> Lines = [];
    internal readonly HashSet<string> Mods = ["user"];
    internal readonly Dictionary<EntityId, WorldPosition> People = [];
    internal readonly Dictionary<EntityId, float> Faces = [];
    internal readonly HashSet<EntityId> OutOfSight = [];        // the server knows where they are, this player's game does not
    internal readonly List<FxPeer> Players = [];
    internal readonly List<(ulong To, byte[] Note)> Sent = [];
    internal uint Session = 1;
    private uint _next;

    public double Now { get; set; }
    public bool Server { get; set; }
    public string? Caller { get; set; } = "user";
    public bool Sees { get; set; } = true;
    public bool Loaded(string mod) => Mods.Contains(mod);
    internal object Loading = new();
    public object? Load(string mod) => Loading;
    public uint World(bool server) => Session;
    internal readonly Dictionary<string, string> Files = [];       // "mod/glimmer/x.json"
    internal readonly Dictionary<string, byte[]> Raw = [];         // the same, for what is no text
    public byte[]? Read(string mod, string path, out string? why)
    {
        why = null;
        if (Raw.TryGetValue($"{mod}/{path}", out var bytes)) return bytes;
        why = Files.TryGetValue($"{mod}/{path}", out var text) ? null : "there is no such file in your mod";
        return why is null ? System.Text.Encoding.UTF8.GetBytes(text!) : null;
    }
    public WorldPosition? Where(bool server, EntityId who) => (server || !OutOfSight.Contains(who)) && People.TryGetValue(who, out var at) ? at : null;
    public float? Facing(EntityId who) => Faces.TryGetValue(who, out var yaw) ? yaw : null;
    public IReadOnlyList<FxPeer> Peers() => [.. Players.Select(p => p with { At = Where(true, p.Player) })];
    public void Send(FxPeer to, byte[] note) => Sent.Add((to.Id, note));

    /// <summary>Lets the clock run in steps of a tick; both sides tick, the server first.</summary>
    internal void Until(double seconds)
    {
        while (Now < seconds - 1e-9) { Tick(); Now = Math.Round(Now + 0.01, 4); }
        Tick();
    }

    internal void Tick() { Fx.Tick(server: true); Fx.Tick(server: false); }

    internal IEnumerable<string> What => Lines.Select(l => l.What);
    internal Line Last(string what) => Lines.Last(l => l.What == what);
    internal IEnumerable<Line> Of(string effect) => Lines.Where(l => l.Vfx == VfxId.Named("glimmerfx", effect));
    internal float Set(string name) => Lines.Last(l => l.What == "set" && l.Name == name).Value;

    private VfxHandle Add(Line line) { Lines.Add(line); return line.Handle; }
    public VfxHandle At(VfxId vfx, WorldPosition at, Quaternion? turn, float scale, VfxParams values, TimeSpan? lifetime) => Add(new("at", new(++_next), vfx, at, turn, scale, values, lifetime, default, default, Now));
    public VfxHandle On(VfxId vfx, EntityId who, Slot slot, Offset offset, VfxParams values, TimeSpan? lifetime) => Add(new("on", new(++_next), vfx, default, null, 1, values, lifetime, offset, slot, Now));
    public void Stop(VfxHandle handle, bool immediate) => Add(new(immediate ? "cut" : "stop", handle, default, default, null, 1, null, null, default, default, Now));
    public void Move(VfxHandle handle, WorldPosition to, Quaternion? turn) => Add(new("move", handle, default, to, turn, 1, null, null, default, default, Now));
    public void Set(VfxHandle handle, string name, float value) => Add(new("set", handle, default, default, null, 1, null, null, default, default, Now, name, value));
    public void Set(VfxHandle handle, Color tint) => Add(new("tint", handle, default, default, null, 1, null, null, default, default, Now, Tint: tint));
}

/// <summary>tools/run passes on only the lines of a test run that say "Failed!", so a failure says there why.</summary>
internal static class Failure
{
    internal static void Tell()
    {
        var c = TestContext.Current;
        if (c.TestState?.ExceptionMessages is not { Length: > 0 } why) return;
        var where = c.TestState.ExceptionStackTraces?.FirstOrDefault()?.Split('\n').LastOrDefault(l => l.Contains("Tests.cs"))?.Split('/', '\\')[^1];
        foreach (var line in string.Join('\n', why).Split('\n').Take(60)) c.TestOutputHelper?.WriteLine($"Failed! {c.Test?.TestDisplayName.Split('.')[^1]} {where?.Trim()}: {line.TrimEnd()}");
    }
}

[CollectionDefinition("library", DisableParallelization = true)]
public sealed class LibraryCollection;      // the library is one for a process, and so are these tests

public abstract class WithNotebook : IDisposable
{
    protected static readonly WorldPosition Here = new(100, 50, 200);
    protected static readonly EntityId Ann = new(7), Ben = new(8);
    internal readonly Notebook Game = new();
    protected readonly List<string> Said = [];

    protected WithNotebook()
    {
        Fx.Reset();
        (Fx.Stage, Fx.Wire, Fx.Warn) = (Game, Game, Said.Add);
        Game.People[Ann] = Here;
        Game.People[Ben] = Here with { X = Here.X + 10 };
    }

    public void Dispose()
    {
        Failure.Tell();
        Fx.Reset();
        Catalog.Forget(_ => false);
        (Fx.Stage, Fx.Wire, Fx.Warn) = (new GameStage(), new GameWire(null), _ => { });
        GC.SuppressFinalize(this);
    }

    protected static float Value(VfxParams? p, string name) => p!.TryGet(name, out float v) ? v : float.NaN;
    protected static Color? Tint(VfxParams? p) => p!.TryGet("color", out Color v) ? v : null;
    protected static TimeSpan S(double seconds) => TimeSpan.FromSeconds(seconds);
}

/// <summary>What one player's game draws.</summary>
[Collection("library")]
public sealed class PlayTests : WithNotebook
{
    [Fact]
    public void One_effect_tinted_at_half_speed()
    {
        var play = Fx.Play("hit-star", Here, new() { Tint = new(64, 160, 255), Speed = 0.5f });
        Game.Tick();
        var line = Assert.Single(Game.Lines);
        Assert.Equal((VfxId.Named("glimmerfx", "hit-star"), Here), (line.Vfx, line.At));
        Assert.Equal(new Color(64, 160, 255), Tint(line.Values));
        Assert.Equal(0.5f, Value(line.Values, "speed"));
        Assert.False(line.Values!.Has("size"));         // what is as it was made is not said
        Assert.InRange(line.Lifetime!.Value.TotalSeconds, 2.2, 3.5);     // Kiln would end it after what it takes at speed 1
        Game.Until(2);
        Assert.True(play.IsPlaying);                    // 1.1 s at half speed
        Game.Until(2.3);
        Assert.False(play.IsPlaying);
        Assert.Single(Game.Lines);                      // it ended by itself: nothing to stop
        Assert.Equal(0, Fx.Local.Running);
    }

    [Fact]
    public void At_its_own_speed_or_faster_Kiln_knows_the_end()
    {
        Fx.Play("hit-star", Here);
        Fx.Play("hit-star speed=2", Here);
        Game.Tick();
        Assert.All(Game.Lines, l => Assert.Null(l.Lifetime));
    }

    [Theory]
    [InlineData("speed=2", 1)]          // the sprites are quicker, but Kiln bears them as slowly as ever
    [InlineData("speed=0.5", 2)]
    [InlineData("speed=0", 20)]         // as slow as it gets
    public void On_somebody_Kiln_is_told_the_end(string speed, float times)
    {
        Fx.Play("ground-spikes " + speed, Ann);
        Game.Tick();
        Assert.Equal((Fx.Info("ground-spikes")!.Seconds + 0.5) * times, Game.Lines.Single().Lifetime!.Value.TotalSeconds, 2);
    }

    [Fact]
    public void One_that_is_slowed_while_it_plays_gets_the_time_it_needs()
    {
        var play = Fx.Play("hit-star", Here);
        Game.Until(0.5);
        play.Set(new() { Speed = 0.5f });
        Game.Until(1.6);
        Assert.True(play.IsPlaying);                    // 0.6 s were left, now they take 1.2
        Game.Until(1.8);
        Assert.False(play.IsPlaying);
        Assert.Equal(["at", "set"], Game.What);
    }

    [Theory]
    [InlineData("aura-motes speed=0.25", 0.25f)]        // slower sprites live longer: as many are there as ever
    [InlineData("aura-motes speed=2 count=0.5", 1f)]
    [InlineData("aura-chain speed=0.5", 1f)]            // sixteen links, however slowly its glint goes round
    [InlineData("ground-silk speed=2 count=0.5", 0.5f)]
    [InlineData("hit-star speed=0.5", 1f)]
    public void A_loop_keeps_its_density_at_any_speed(string effect, float count)
    {
        Fx.Play(effect, Here);
        Game.Tick();
        var values = Game.Lines.Single().Values;
        Assert.Equal(count, values!.Has("count") ? Value(values, "count") : 1, 3);
    }

    /// <summary>Which loops do not pile up is read off their layers: those that are born once and stay, and those of motion-shapes that hand over
    /// in Kiln's time (loops() in the shader), cover more than all that is born bit by bit.</summary>
    [Fact]
    public void The_loops_that_keep_their_count_are_the_steady_ones()
    {
        var steady = new List<string>();
        foreach (var file in Directory.GetFiles(Path.Combine(Guide.Root, "mod", "blocks"), "*.json"))
        {
            var name = Path.GetFileNameWithoutExtension(file);
            if (Fx.Info(name) is not { Loops: true }) continue;
            using var block = JsonDocument.Parse(File.ReadAllText(file), new() { CommentHandling = JsonCommentHandling.Skip, AllowTrailingCommas = true });
            double stays = 0, flows = 0;
            foreach (var layer in block.RootElement.GetProperty("vfx").GetProperty(name).GetProperty("particles").EnumerateArray())
            {
                double Most(string key, double otherwise) => !layer.TryGetProperty(key, out var v) ? otherwise : v.ValueKind == JsonValueKind.Array ? v.EnumerateArray().Max(n => n.GetDouble()) : v.GetDouble();
                var (burst, rate, life, room, size) = (Most("burst", 0), Most("rate", 0), Most("lifetime", 1), Most("maxCount", 4096), Most("size", 1));
                var again = layer.TryGetProperty("loop", out var l) && l.GetBoolean();
                var once = rate == 0 && !again;
                if (once && (life < 2 || room == 1)) continue;          // gone before long, or a single picture, which no count changes
                var shader = layer.TryGetProperty("shader", out var s) ? s : default;
                double[] numbers = shader.ValueKind == JsonValueKind.Object ? [.. shader.GetProperty("constants").EnumerateArray().Select(n => n.GetDouble())] : [];
                var hands = numbers.Length > 0 && shader.GetProperty("file").GetString()!.EndsWith("motion-shapes.spv", StringComparison.Ordinal)
                    && ((int)numbers[0] is 10 or 15 or 19 or 21 || (int)numbers[0] == 0 && numbers[4] > 0);
                var covers = Math.Min(room, burst * (again ? life / Most("duration", 1) : 1) + rate * life) * size * size;
                if (once || hands) stays += covers; else flows += covers;
            }
            if (stays > flows) steady.Add(name);
        }
        Assert.Equal(Show.Steady.Order(StringComparer.Ordinal), steady.Order(StringComparer.Ordinal));
    }

    [Fact]
    public void One_that_plays_once_ends_sooner_when_told()
    {
        Fx.Play("hit-star for=300", Here);
        Fx.Play("hit-star for=300 > hit-star", Here);
        Game.Until(0.25);
        Assert.DoesNotContain("stop", Game.What);
        Game.Until(0.4);
        Assert.Equal(2, Game.What.Count(w => w == "stop"));
        Game.Until(3);
        Assert.Equal(2, Game.What.Count(w => w == "stop"));      // the second star had no such word
    }

    [Fact]
    public void The_same_in_words_and_words_give_way_to_code()
    {
        Fx.Play("hit-star tint=#40a0ff speed=0.5 up=1.3", Here);
        Fx.Play("glimmerfx:hit-star tint=frost", Here, new() { Tint = FxTint.Fire });
        Game.Tick();
        Assert.Equal(new Color(64, 160, 255), Tint(Game.Lines[0].Values));
        Assert.Equal((0.5f, Here.Y + 1.3), (Value(Game.Lines[0].Values, "speed"), Math.Round(Game.Lines[0].At.Y, 3)));
        Assert.Equal(FxTint.Fire, Tint(Game.Lines[1].Values));
        Assert.Empty(Said);
    }

    [Fact]
    public void A_loop_runs_on_somebody_until_it_is_stopped_and_keeps_its_density()
    {
        var play = Fx.Play("aura-motes", Ann, new() { Speed = 0.6f });
        Game.Tick();
        var line = Assert.Single(Game.Lines);
        Assert.Equal(("on", (TimeSpan?)Vfx.UntilStopped), (line.What, line.Lifetime));
        Assert.Equal(0.6f, Value(line.Values, "count"), 3);
        Game.Until(60);
        Assert.True(play.IsPlaying);
        Assert.False(play.Move(Here));                  // it follows them
        play.Stop();
        Assert.False(play.IsPlaying);                   // at once, not at the next tick
        play.Stop();
        Game.Until(61);
        Assert.Equal(["on", "stop"], Game.What);
    }

    [Theory]
    [InlineData("aura-motes", Slot.Root, 1.0f)]         // round the body
    [InlineData("hit-star", Slot.Root, 1.05f)]
    [InlineData("cast-frost", Slot.HandR, 0f)]          // in the hand
    [InlineData("ground-rim", Slot.Root, 0f)]           // at the feet
    [InlineData("hit-star up=0.2", Slot.Root, 0.2f)]    // unless one says otherwise
    [InlineData("hit-star slot=HandL", Slot.HandL, 0f)]
    public void An_effect_on_somebody_goes_where_it_belongs(string effect, Slot slot, float up)
    {
        Fx.Play(effect, Ann);
        Game.Tick();
        var line = Assert.Single(Game.Lines);
        Assert.Equal((slot, up), (line.Slot, line.Offset.World.Y));
    }

    [Fact]
    public void A_ring_lies_flat_without_being_told()
    {
        Fx.Play("ground-rim", Here);
        Game.Tick();
        Assert.Equal(-1, Vector3.Transform(Vector3.UnitZ, Game.Lines[0].Turn!.Value).Y, 3);
    }

    [Theory]
    [InlineData(5, 0, 0)]
    [InlineData(0, 3, -4)]
    [InlineData(-2, -6, 1)]
    [InlineData(0, 9, 0)]
    public void A_line_goes_from_here_to_there(float x, float y, float z)
    {
        Fx.Line("beam-hold", Here, new WorldPosition(Here.X + x, Here.Y + y, Here.Z + z), new() { Size = 0.5f });
        Game.Tick();
        var (line, way) = (Game.Lines[0], new Vector3(x, y, z));
        Assert.Equal(way.Length() / 10, line.Scale, 3);
        Assert.Equal(0.5f, Value(line.Values, "size"));
        Assert.True(Vector3.Distance(Vector3.Normalize(way), Vector3.Transform(Vector3.UnitZ, line.Turn!.Value)) < 0.001f);
    }

    [Fact]
    public void A_line_between_two_follows_both()
    {
        var beam = Fx.Line("beam-hold", Ann, Ben);
        Game.Until(1);
        var first = Assert.Single(Game.Lines);
        Assert.Equal(Here.Y + 1.25, first.At.Y, 2);                 // from a hand
        Game.People[Ben] = Here with { Z = Here.Z + 10 };           // about as far, another way
        Game.Until(1.1);
        var way = Vector3.Transform(Vector3.UnitZ, Game.Last("move").Turn!.Value);
        Assert.True(way.Z > 0.98f, $"it looks to {way}");
        Assert.Single(Game.Of("beam-hold"));
        Game.People[Ben] = Here with { Z = Here.Z + 20 };           // twice as far: laid anew, the old one goes out
        Game.Until(1.2);
        Assert.Equal(2, Game.Of("beam-hold").Count());
        Assert.InRange(Game.Of("beam-hold").Last().Scale, 1.8f, 2.1f);
        Assert.Equal(first.Handle, Game.Last("stop").Handle);
        Game.People.Remove(Ben);                                    // gone: the beam ends
        Game.Until(2);
        Assert.False(beam.IsPlaying);
        Assert.Equal(2, Game.What.Count(w => w == "stop"));
    }

    [Fact]
    public void What_comes_after_a_line_comes_at_its_far_end()
    {
        var called = default(WorldPosition);
        var to = Here with { X = Here.X + 8 };
        Fx.Line("beam-ray", Here, to).Then(at => called = at).Then("hit-star");
        Game.Until(Fx.Info("beam-ray")!.Seconds + 0.1);
        Assert.Equal((to, to), (called, Game.Of("hit-star").Single().At));
    }

    /// <summary>A sequence with a beam, played without a second end: its beam goes 10 m ahead, and so do the steps that stand on it.</summary>
    [Fact]
    public void A_step_on_a_line_stands_on_it_without_a_second_end_too()
    {
        var look = new FxLook { Turn = Fx.Towards(Vector3.UnitX) };
        Fx.Play("beam-shaft; wave-light along=0.5; hit-star along=1; aura-motes along=0 for=500", Here, look);
        Game.Tick();
        double X(string effect) => Math.Round(Game.Of(effect).Single().At.X - Here.X, 2);
        Assert.Equal((0, 5, 10, 0), (X("beam-shaft"), X("wave-light"), X("hit-star"), X("aura-motes")));
        Game.Lines.Clear();
        Fx.Play("beam-shaft; hit-star along=1; aura-motes for=500", Ann, look);
        Game.Tick();
        var (beam, hit) = (Game.Of("beam-shaft").Single(), Game.Of("hit-star").Single());
        Assert.Equal(("at", "on"), (hit.What, Game.Of("aura-motes").Single().What));
        Assert.True(hit.At.DistanceTo(Show.Plus(beam.At, Vector3.Transform(Vector3.UnitZ * 10, beam.Turn!.Value))) < 0.01);
    }

    [Fact]
    public void A_bolt_flies_then_bursts_then_calls()
    {
        var landed = new List<WorldPosition>();
        var to = Here with { X = Here.X + 20 };
        var play = Fx.Fly("bolt-star tint=frost", Here, to, metresPerSecond: 20, arc: 2).Then("hit-star size=2").Then(landed.Add);
        Game.Until(0.5);
        var half = Game.Last("move").At;
        Assert.Equal((110, 52), (Math.Round(half.X), Math.Round(half.Y)));      // halfway, at the top of its arc
        Assert.Empty(landed);
        Game.Until(0.98);
        Assert.Empty(Game.Of("hit-star"));
        Game.Until(1.03);
        Assert.Equal(to, Assert.Single(landed));
        var burst = Assert.Single(Game.Of("hit-star"));
        Assert.Equal(("at", to), (burst.What, burst.At));
        Assert.Equal((FxTint.Frost, 2f), (Tint(burst.Values), Value(burst.Values, "size")));      // it takes over the tint
        Assert.Equal(1, Game.What.Count(w => w == "stop"));                                          // the bolt, a loop
        Assert.True(play.IsPlaying);
        Game.Until(2.5);
        Assert.False(play.IsPlaying);
        Assert.Single(landed);
    }

    [Fact]
    public void A_bolt_follows_who_it_flies_to_and_arrives_on_time()
    {
        double when = 0;
        WorldPosition at = default;
        Fx.Fly("bolt-star", Here, Ben, metresPerSecond: 10).Then(p => (when, at) = (Game.Now, p));
        for (var t = 0.1; t < 1.5; t += 0.1) { Game.People[Ben] = Here with { X = Here.X + 10, Z = Here.Z + 5 * t }; Game.Until(t); }
        Assert.InRange(when, 0.98, 1.05);
        Assert.InRange(at.Z, Here.Z + 4.5, Here.Z + 5.5);
    }

    [Fact]
    public void A_path_goes_through_every_point()
    {
        Fx.Fly("bolt-star", [Here, Here with { X = 105, Z = 205 }, Here with { X = 110 }], metresPerSecond: 10);
        Game.Until(1.5);
        Assert.Contains(Game.Lines, l => l.What == "move" && l.At.DistanceTo(Here with { X = 105, Z = 205 }) < 0.2);
        Assert.True(Game.Last("move").At.DistanceTo(Here with { X = 110 }) < 0.2);
    }

    [Fact]
    public void What_happens_on_arrival_does_not_depend_on_a_picture()
    {
        var landed = 0;
        Fx.Fly("bolt-sun", Here, Here with { X = Here.X + 20 }).Then(_ => landed++);
        Fx.Play("hit-sun", Here).Then(_ => landed += 10);
        Game.Until(0.9);
        Assert.Equal(10, landed);       // nothing to wait for
        Game.Until(1.1);
        Assert.Equal(11, landed);       // when the bolt would have arrived
        Assert.Empty(Game.Lines);
        Assert.Equal(2, Said.Count);
    }

    [Fact]
    public void Changing_a_running_effect_leaves_the_rest_as_it_is()
    {
        var play = Fx.Play("aura-motes size=2", Here, new() { Tint = FxTint.Holy });
        Game.Tick();
        play.Set(new() { Tint = FxTint.Blood });
        Game.Tick();
        Assert.Equal(FxTint.Blood, Game.Last("tint").Tint);
        Assert.DoesNotContain("set", Game.What);        // its size stays 2
        Game.Until(1);
        play.To(new() { Size = 4 }, over: S(1), FxEase.Linear);
        Game.Until(1.5);
        Assert.Equal(3, Game.Set("size"), 1);
        Game.Until(2.2);
        Assert.Equal(4, Game.Set("size"));
        var lines = Game.Lines.Count;
        Game.Until(5);
        Assert.Equal(lines, Game.Lines.Count);          // nothing changes: nothing is said
    }

    [Fact]
    public void A_pulse_goes_there_and_back_and_ends()
    {
        var play = Fx.Play("aura-motes", Here);
        Game.Tick();
        play.Pulse(new() { Brightness = 3 }, every: S(1), times: 2);
        Game.Until(0.5);
        Assert.Equal(3, Game.Set("brightness"), 1);
        Game.Until(1);
        Assert.Equal(1, Game.Set("brightness"), 1);
        Game.Until(1.5);
        Assert.Equal(3, Game.Set("brightness"), 1);
        Game.Until(4);
        Assert.Equal(1, Game.Set("brightness"));
        play.Pulse(new() { Size = 2 }, every: S(1));
        Game.Until(4.5);
        play.Pulse(new(), TimeSpan.Zero);
        Game.Until(4.6);
        Assert.Equal(1, Game.Set("size"));
    }

    [Fact]
    public void Spin_turns_it_and_what_stands_aside_circles()
    {
        Fx.Play("orb-lamp ahead=2 spin=90", Ann);
        Game.Until(1);
        var at = Game.Last("move").At;
        Assert.Equal((102, 200), (Math.Round(at.X), Math.Round(at.Z)));         // a quarter round to the right
        Game.People[Ann] = Here with { X = 200 };
        Game.Until(1.02);
        Assert.InRange(Game.Last("move").At.X, 201, 203);                       // and still round them
        Assert.Equal("at", Game.Lines[0].What);
    }

    [Theory]
    [InlineData("hit-star; orb-lamp ahead=2 spin=90")]
    [InlineData("user:halo")]
    public void One_of_several_that_spins_turns_on_somebody_too(string text)
    {
        Fx.Add("user:halo", "orb-lamp ahead=2 spin=90");
        Fx.Play(text, Ann);
        Game.Until(1);
        Assert.Equal("at", Game.Of("orb-lamp").First().What);                   // Kiln cannot turn what it has attached, so we carry it
        var lamp = Game.Last("move");
        var way = Vector3.Transform(Vector3.UnitZ, lamp.Turn!.Value);
        Assert.Equal((1, 0), (Math.Round(way.X, 1), Math.Round(way.Z, 1)));     // a quarter round, on its spot: its place is the sequence's
        Assert.Equal(202, lamp.At.Z, 1);
        Game.People[Ann] = Here with { X = 200 };
        Game.Until(1.02);
        Assert.InRange(Game.Last("move").At.X, 199, 201);                       // and it goes with them
    }

    [Fact]
    public void What_plays_on_somebody_can_still_be_shifted()
    {
        var play = Fx.Play("aura-motes up=1", Ann);
        Game.Until(1);
        play.Set(new() { Up = 3 });
        Game.Until(1.3);
        Assert.Equal(["on", "at", "stop"], Game.What);          // carried by us from then on
        Assert.Equal(Here.Y + 3, Game.Last("at").At.Y, 2);
        Game.People[Ann] = Here with { X = 200 };
        Game.Until(1.4);
        Assert.Equal(200, Game.Last("move").At.X, 2);
    }

    [Fact]
    public void Fading_in_and_out()
    {
        var play = Fx.Play("aura-motes in=1000 out=500 for=3000", Here);
        Game.Tick();
        Assert.True(Value(Game.Lines[0].Values, "brightness") < 0.05f);
        Game.Until(0.5);
        Assert.Equal(MathF.Sqrt(0.5f), Game.Set("brightness"), 1);
        Assert.InRange(Game.Last("tint").Tint.A, 170, 190);                     // sprites by both, the light by its brightness
        Game.Until(2);
        Assert.Equal(1, Game.Set("brightness"));
        Game.Until(2.75);
        Assert.Equal(MathF.Sqrt(0.5f), Game.Set("brightness"), 1);
        Game.Until(3.1);
        Assert.False(play.IsPlaying);
        Assert.Equal("cut", Game.What.Last());                                  // there is nothing left to see
    }

    [Theory]
    [InlineData(-1, "stop", 0)]         // the way it was made
    [InlineData(0, "cut", 0)]           // at once
    [InlineData(1, "cut", 1)]           // over a second
    public void Three_ways_to_stop(double fade, string how, double after)
    {
        var play = Fx.Play("aura-motes", Here);
        Game.Until(1);
        play.Stop(fade < 0 ? null : S(fade));
        Assert.False(play.IsPlaying);
        Game.Until(3);
        Assert.Equal(how, Game.What.Last());
        Assert.Equal(1 + after, Game.Lines[^1].When, 1);
    }

    [Fact]
    public void What_goes_out_starts_nothing_more()
    {
        var two = Fx.Play("star-fall", Here);
        var after = Fx.Play("hit-star > wave-light", Here);
        Game.Until(0.2);
        two.Stop(S(2));
        Game.Until(0.9);
        after.Stop(S(1));
        Game.Until(4);
        Assert.Single(Game.Of("column-light"));
        Assert.Single(Game.Of("hit-star"));
        Assert.Empty(Game.Of("wave-light"));
        Assert.Equal(0, Fx.Local.Running);
    }

    [Fact]
    public void Told_again_to_stop_it_hurries()
    {
        var play = Fx.Play("aura-motes", Here);
        Game.Tick();
        play.Stop(S(10));
        Game.Until(5);
        var left = Game.Set("brightness");
        play.Stop();                                    // it is on its way
        play.Stop(S(20));
        Game.Until(5.2);
        Assert.InRange(Game.Set("brightness"), left - 0.03f, left);
        play.Stop(S(1));
        Game.Until(5.25);
        Assert.InRange(Game.Set("brightness"), left - 0.06f, left);      // from as bright as it is, only faster
        Game.Until(6);
        Assert.Equal(1, Fx.Local.Running);
        Game.Until(6.3);
        Assert.Equal((0, "cut"), (Fx.Local.Running, Game.What.Last()));
    }

    [Fact]
    public void Moving_glides_when_it_is_asked_for_again_and_again()
    {
        var play = Fx.Play("ground-rim", Here, new() { Delay = S(0.1) });
        Assert.True(play.Move(new(1, 2, 3)));
        Game.Tick();
        Assert.Empty(Game.Lines);
        Game.Until(0.1);
        Assert.Equal(new WorldPosition(1, 2, 3), Game.Lines[0].At);
        Assert.True(play.Move(new(11, 2, 3), over: S(1)));
        Game.Until(0.65);
        Assert.InRange(Game.Last("move").At.X, 5, 7);
        Game.Until(1.3);
        Assert.Equal(11, Game.Last("move").At.X, 3);

        var beam = Fx.Line("beam-hold", Here, Here with { X = 110 });
        Assert.False(play.MoveLine(Here, Here));
        Assert.True(beam.MoveLine(Here, Here with { Z = 210 }));
        Game.Until(1.5);
        Assert.Equal(210, Here.Z + 10 * Vector3.Transform(Vector3.UnitZ, Game.Of("beam-hold").Last().Turn!.Value).Z, 1);
    }

    [Fact]
    public void Who_is_out_of_sight_gets_their_loop_back()
    {
        Fx.Play("aura-motes", Ann);
        Game.Tick();
        Game.Sees = false;                              // a game build that cannot say where anybody is: Kiln still follows them
        Game.People.Remove(Ann);
        Fx.Play("aura-shield", Ann);
        Game.Until(5);
        Assert.Equal(2, Game.What.Count(w => w == "on"));
        Assert.DoesNotContain("stop", Game.What);
    }
}

/// <summary>Sequences, words, names and limits.</summary>
[Collection("library")]
public sealed class WordTests : WithNotebook
{
    [Fact]
    public void A_sequence_plays_its_effects_in_time_and_place()
    {
        Assert.True(Fx.Add("user:fall", "column-light size=0.6", "hit-star up=1.3 at=350", "wave-light at=500"));
        Fx.Play("user:fall", Here, new() { Tint = new(1, 2, 3), Size = 0.5f });
        Game.Until(0.34);
        Assert.Single(Game.Lines);
        Game.Until(0.36);
        Assert.Equal(2, Game.Lines.Count);
        Game.Until(1);
        Assert.Equal(["column-light", "hit-star", "wave-light"], Game.Lines.Select(l => Fx.All.First(i => VfxId.Named("glimmerfx", i.Name) == l.Vfx).Name));
        Assert.Equal(Here.Y + 0.65, Game.Lines[1].At.Y, 3);
        Assert.Equal(0.3f, Value(Game.Lines[0].Values, "size"), 3);
        Assert.All(Game.Lines, l => Assert.Equal(new Color(1, 2, 3), Tint(l.Values)));
    }

    [Fact]
    public void A_stopped_sequence_starts_nothing_more()
    {
        var play = Fx.Play("star-fall", Here);
        Game.Tick();
        play.Stop();
        Game.Until(1);
        Assert.Equal(["at", "stop"], Game.What);
    }

    [Fact]
    public void A_sequence_of_your_own()
    {
        Assert.True(Fx.Add("user:nova", "wave-light size=0.5", "aura-motes at=100 for=400 up=0.9 tint=#ff8000", "hit-star ahead=2 yaw=90"));
        var info = Fx.Info("user:nova")!;
        Assert.False(info.Loops);
        Assert.Equal(1.9f, info.Seconds, 2);
        Fx.Play("user:nova", Here, new() { Tint = new(0, 0, 9), Turn = Fx.Towards(Vector3.UnitX) });
        Game.Tick();
        Assert.Equal(Here.X + 2, Game.Lines[1].At.X, 3);                        // ahead is where the play looks
        Game.Until(0.15);
        Assert.Equal(new Color(0, 0, 9), Tint(Game.Lines[2].Values));           // the tint in the sequence is only its default
        Game.Until(0.6);
        Assert.Equal(["at", "at", "at", "stop"], Game.What);
        Game.Mods.Clear();                                                      // its names go with the mod
        Catalog.Forget(Game.Loaded);
        Assert.Null(Fx.Info("user:nova"));
    }

    // the colours Kiln was told last, one for each effect
    private Dictionary<string, Color> Worn(params string[] names) => names.ToDictionary(n => n, n =>
    {
        var line = Game.Of(n).Last(l => l.Values is not null);
        return Game.Lines.LastOrDefault(l => l.What == "tint" && l.Handle == line.Handle)?.Tint ?? Tint(line.Values) ?? FxTint.White;
    });

    /// <summary>Every way to say a tint, for our own sequences as well as for one that a mod added, and one inside another.</summary>
    [Fact]
    public void A_tint_reaches_all_of_a_sequence_with_a_name()
    {
        Assert.True(Fx.Add("user:one", "hit-star tint=gold", "wave-light", "hit-spark tint=#ff8000"));
        Assert.True(Fx.Add("user:two", "user:one", "hit-frost tint=frost"));
        Assert.True(Fx.Add("user:red", "user:one tint=red", "hit-frost tint=frost"));
        string[] three = ["hit-star", "wave-light", "hit-spark"], four = [.. three, "hit-frost"];
        Color orange = new(255, 128, 0);

        Is("user:one", null, three, FxTint.Gold, FxTint.White, orange);                          // nobody asks: its own colours
        Is("user:two", null, four, FxTint.Gold, FxTint.White, orange, FxTint.Frost);
        Is("user:red", null, four, FxTint.Red, FxTint.Red, FxTint.Red, FxTint.Frost);
        foreach (var name in (string[])["user:one", "user:two", "user:red"])
        {
            var parts = name == "user:one" ? three : four;
            Is(name + " tint=violet", null, parts, [.. parts.Select(_ => FxTint.Violet)]);
            Is(name, FxTint.Violet, parts, [.. parts.Select(_ => FxTint.Violet)]);
            Is(name + " tint=blood", FxTint.Violet, parts, [.. parts.Select(_ => FxTint.Violet)]);
            Is(name + " tint=white", null, parts, [.. parts.Select(_ => FxTint.White)]);         // white is a tint too
        }
        // in a text that is written at the call a word of its own wins, for a sequence that stands in it too
        Is("hit-frost tint=gold; wave-light", FxTint.Violet, ["hit-frost", "wave-light"], FxTint.Gold, FxTint.Violet);
        Is("user:one; hit-frost tint=gold", FxTint.Violet, four, FxTint.Violet, FxTint.Violet, FxTint.Violet, FxTint.Gold);
        Is("user:one tint=teal; hit-frost", FxTint.Violet, four, FxTint.Teal, FxTint.Teal, FxTint.Teal, FxTint.Violet);
        Is("user:one tint=teal; hit-frost", null, four, FxTint.Teal, FxTint.Teal, FxTint.Teal, FxTint.White);

        void Is(string effect, Color? tint, string[] parts, params Color[] want)
        {
            Game.Lines.Clear();
            var play = Fx.Play(effect, Here, new() { Tint = tint });
            Game.Tick();
            Assert.Equal(parts.Zip(want), Worn(parts).Select(w => (w.Key, w.Value)));
            play.Stop(TimeSpan.Zero);
            Game.Tick();
        }
    }

    public static TheoryData<string> OurSequences => [.. Fx.All.Where(i => i.Owner is null && i.Steps.Count > 0).Select(i => i.Name)];

    [Theory]
    [MemberData(nameof(OurSequences))]
    public void Our_sequences_take_a_tint(string name)
    {
        foreach (var tint in (Color?[])[null, FxTint.Violet])
        {
            Game.Lines.Clear();
            var play = Fx.Line(name, Here, Here with { X = 110 }, new() { Tint = tint });
            Game.Until(Game.Now + 6);
            play.Stop(TimeSpan.Zero);
            var told = Game.Lines.Where(l => l.Values is not null).ToArray();
            Assert.Equal(Fx.Info(name)!.Steps.Count, told.Length);
            var steps = Fx.Info(name)!.Groups![0].OrderBy(s => s.Look.Delay ?? default).Select(s => (VfxId.Named("glimmerfx", s.Name), tint ?? Part.Own(s, Fx.Info(s.Name)))).ToHashSet();
            Assert.Equal(steps, told.Select(l => (l.Vfx, Tint(l.Values))).ToHashSet());
        }
    }

    [Fact]
    public void What_comes_after_it_takes_its_tint_over()
    {
        Assert.True(Fx.Add("user:one", "hit-star tint=gold", "wave-light"));
        foreach (var (play, star, wave) in new (Func<FxPlay>, Color, Color)[]
        {
            (() => Fx.Play("hit-frost", Here).Then("user:one"), FxTint.Gold, FxTint.White),
            (() => Fx.Play("hit-frost tint=violet", Here).Then("user:one"), FxTint.Violet, FxTint.Violet),
            (() => Fx.Play("hit-frost tint=violet > user:one", Here), FxTint.Violet, FxTint.Violet),
            (() => Fx.Play("hit-frost tint=violet", Here).Then("user:one tint=teal"), FxTint.Teal, FxTint.Teal),
            (() => Fx.Play("hit-frost tint=violet", Here).Then("hit-star tint=gold; wave-light"), FxTint.Gold, FxTint.Violet),
            (() => Fx.Play("hit-frost", Here).Then("user:one").Set(new() { Tint = FxTint.Blood }), FxTint.Blood, FxTint.Blood),
        })
        {
            Game.Lines.Clear();
            play();
            Game.Until(Game.Now + 5);
            Assert.Equal((star, wave), (Tint(Game.Of("hit-star").Single().Values), Tint(Game.Of("wave-light").Single().Values) ?? FxTint.White));
        }
    }

    /// <summary>Each step goes from the colour it has to the one that is asked for, straight and without a jump, and a pulse goes back to it.</summary>
    [Fact]
    public void A_tint_comes_and_goes_without_a_jump()
    {
        Assert.True(Fx.Add("user:glow", "aura-motes tint=#ff8000", "aura-silk tint=#40a0ff", "aura-mark"));
        string[] parts = ["aura-motes", "aura-silk", "aura-mark"];
        Color[] own = [new(255, 128, 0), new(64, 160, 255), FxTint.White];
        var to = new Color(0, 0, 200);

        var play = Fx.Play("user:glow", Here);
        Game.Until(1);
        Near(0, 0);
        Assert.Null(play.Look!.Tint);                                           // it wears its own colours
        play.To(new() { Tint = to }, over: S(2), FxEase.Linear);
        var last = Worn(parts);
        for (var t = 1.0; t < 3.1; t += 0.05)
        {
            Game.Until(t);
            Near(Math.Clamp((t - 1) / 2, 0, 1), 5);
            foreach (var (name, was) in last) Assert.InRange(Far(was, Worn(parts)[name]), 0, 12);
            last = Worn(parts);
            if (t > 1.1) Assert.InRange(Far(to, play.Look!.Tint!.Value), 0, 2);    // the one that was asked for, not a mixture
        }
        Near(1, 0);

        // a pulse goes there and back
        play = Again();
        play.Pulse(new() { Tint = to }, every: S(2));
        var start = Game.Now;
        foreach (var (after, share) in new[] { (0.5, 0.5), (1.0, 1.0), (1.5, 0.5), (2.0, 0.0), (3.0, 1.0) })
        {
            Game.Until(start + after);
            Near(share, 6);
        }
        play.Pulse(new(), TimeSpan.Zero);
        Game.Until(Game.Now + 0.3);
        Near(0, 0);
        Assert.Null(play.Look!.Tint);

        // another one while it is on its way: on from the colour it has
        play = Again();
        play.To(new() { Tint = to }, over: S(1), FxEase.Linear);
        Game.Until(Game.Now + 0.5);
        play.To(new() { Tint = FxTint.Gold }, over: S(1), FxEase.Linear);
        last = Worn(parts);
        for (var i = 0; i < 24; i++)
        {
            Game.Until(Game.Now + 0.05);
            foreach (var (name, was) in last) Assert.InRange(Far(was, Worn(parts)[name]), 0, 24);
            last = Worn(parts);
        }
        Assert.All(last.Values, c => Assert.Equal(FxTint.Gold, c));

        // white is a colour as any other, and at once is at once
        play = Again();
        play.Set(new() { Tint = FxTint.White });
        Assert.Equal(FxTint.White, play.Look!.Tint);
        Game.Until(Game.Now + 0.5);
        Assert.All(Worn(parts).Values, c => Assert.Equal(FxTint.White, c));

        FxPlay Again()
        {
            play.Stop(TimeSpan.Zero);
            Game.Tick();
            Game.Lines.Clear();
            var next = Fx.Play("user:glow", Here);
            Game.Until(Game.Now + 1);
            return next;
        }
        static int Far(Color a, Color b) => Math.Max(Math.Abs(a.R - b.R), Math.Max(Math.Abs(a.G - b.G), Math.Abs(a.B - b.B)));
        void Near(double share, int off)
        {
            foreach (var ((name, is_), was) in Worn(parts).Zip(own))
            {
                byte Mix(byte a, byte b) => (byte)Math.Round(a + (b - a) * share);
                var want = new Color(Mix(was.R, to.R), Mix(was.G, to.G), Mix(was.B, to.B));
                Assert.True(Far(want, is_ with { A = 255 }) <= off, $"{name} at {share:0.00}: {is_}, not {want}");
            }
        }
    }

    public static TheoryData<string> WhatBurns => [.. Fx.All.Where(i => i.Fire).Select(i => i.Name)];

    /// <summary>What burns has the colours of real fire, a default like the colours of a sequence: any tint takes their place, white too.</summary>
    [Theory]
    [MemberData(nameof(WhatBurns))]
    public void Fire_burns_in_its_own_colours(string name)
    {
        Assert.True(Fx.Add("user:hearth", "hit-star tint=gold", name));
        foreach (var (effect, look, want) in new (string, Color?, Color)[]
        {
            (name, null, FxTint.Fire), ("user:hearth", null, FxTint.Fire), ($"hit-star; {name}", null, FxTint.Fire), ($"hit-star tint=gold; {name}", null, FxTint.Fire),
            (name + " tint=white", null, FxTint.White), (name, FxTint.White, FxTint.White), ("user:hearth tint=white", null, FxTint.White),
            (name + " tint=frost", null, FxTint.Frost), (name, FxTint.Frost, FxTint.Frost), ("user:hearth", FxTint.Frost, FxTint.Frost), ($"hit-star; {name} tint=blue", FxTint.Frost, FxTint.Blue),
        })
        {
            Game.Lines.Clear();
            var play = Fx.Play(effect, Here, new() { Tint = look });
            Assert.Equal(look ?? (effect.StartsWith(name + " tint=") || effect.StartsWith("user:hearth tint=") ? want : null), play.Look!.Tint);
            Game.Tick();
            Assert.Equal(want, Tint(Game.Of(name).Single().Values));
            play.Stop(TimeSpan.Zero);
            Game.Tick();
        }
    }

    [Fact]
    public void Fire_keeps_its_colour_while_it_fades_and_leaves_it_without_a_jump()
    {
        var play = Fx.Play("aura-flame", Here, new() { FadeIn = S(1), FadeOut = S(1) });
        Game.Until(0.5);
        Assert.True(Worn("aura-flame")["aura-flame"].A is > 100 and < 255);     // a fade by the alpha
        Assert.Equal(FxTint.Fire, Now());
        Game.Until(2);
        play.Pulse(new() { Tint = FxTint.Blue }, every: S(2));
        var last = Now();
        for (var i = 0; i < 200; i++) Step(18);
        Assert.Equal(FxTint.Fire, Now());                                       // there and back
        play.Pulse(new(), TimeSpan.Zero).To(new() { Tint = FxTint.Blue }, over: S(1));
        for (var i = 0; i < 110; i++) Step(18);
        Assert.Equal((FxTint.Blue, FxTint.Blue), (Now(), play.Look!.Tint!.Value));
        play.Stop();
        Game.Until(Game.Now + 0.5);
        Assert.Equal(FxTint.Blue, Now());

        Color Now() => Worn("aura-flame")["aura-flame"] with { A = 255 };
        void Step(int most)
        {
            Game.Until(Game.Now + 0.01);
            var now = Now();
            Assert.InRange(Math.Max(Math.Abs(now.R - last.R), Math.Max(Math.Abs(now.G - last.G), Math.Abs(now.B - last.B))), 0, most);
            last = now;
        }
    }

    [Fact]
    public void A_whole_shot_is_one_sequence()
    {
        Assert.True(Fx.Add("user:shot", "cast-frost slot=HandR", "bolt-frost fly=20 arc=1 tint=frost > hit-frost tint=frost; ground-frost up=-1"));
        Assert.True(Fx.Info("user:shot")!.Line);
        Fx.Line("user:shot", Ann, Here with { X = 120 });
        Game.Until(3);
        Assert.Equal("on", Game.Of("cast-frost").Single().What);
        Assert.Equal(120, Game.Of("hit-frost").Single().At.X, 1);
        Assert.Equal(49, Game.Of("ground-frost").Single().At.Y, 1);
    }

    [Fact]
    public void A_sequence_in_a_sequence_takes_the_words_of_its_step()
    {
        Assert.True(Fx.Add("user:inner", "column-light size=0.6", "hit-star up=1.3 at=350"));
        Fx.Play("user:inner size=2 at=100; aura-motes for=500", Here);
        Game.Until(0.5);
        Assert.Equal(1.2f, Value(Game.Of("column-light").Single().Values, "size"), 3);
        Assert.Equal(0.1, Game.Of("column-light").Single().When, 2);
        Assert.Equal(Here.Y + 2.6, Game.Of("hit-star").Single().At.Y, 3);
    }

    [Theory]
    [InlineData("hit-sun", "hit-s")]                                    // no such effect: the near ones
    [InlineData("hit-star sise=2", "size")]
    [InlineData("hit-star color=red", "write tint=")]
    [InlineData("hit-star delay=300", "write at=")]
    [InlineData("hit-star size=-1", "not below 0")]
    [InlineData("hit-star size=20", "up to 16")]
    [InlineData("hit-star seconds=2", "write for= (milliseconds)")]
    [InlineData("hit-star left=1", "write side= (metres to the right, so below 0)")]
    [InlineData("hit-star size=big", "a number")]
    [InlineData("hit-star tint=blu", "blue")]
    [InlineData("hit-star big", "size=2")]
    [InlineData("hit-star over=200", "for changing something that plays")]
    [InlineData("aura-motes slot=hand", "HandR")]
    [InlineData("aura-motes > hit-star", "runs until it is stopped")]
    [InlineData("hit-star >", "nothing on one side")]
    [InlineData("tint=red", "has no name")]
    [InlineData("", "no effect")]
    public void A_mistake_is_named_with_what_would_be_right(string text, string says)
    {
        Assert.Contains(says, Fx.Check(text));
        Assert.Null(Fx.Check("ground-sigil size=0.4; hit-star up=1.3 at=500 tint=gold > aura-motes for=2000 in=200"));
        for (var i = 0; i < 5; i++) Fx.Play(text, Here);                 // in the game: once in the log, and nothing falls over
        Game.Tick();
        Assert.Single(Said);
        Assert.Contains("user", Said[0]);
    }

    [Fact]
    public void A_wrong_word_costs_the_word_not_the_effect()
    {
        Assert.True(Fx.Play("hit-star sise=2 tint=red", Here).IsPlaying);
        Game.Tick();
        Assert.Equal(FxTint.Red, Tint(Game.Lines.Single().Values));
        Assert.Equal(2, FxLook.From("size=2 colour=red").Size);
        Assert.Equal(2, Said.Count);
    }

    [Theory]
    [InlineData("nova", "hit-star")]                    // no mod id
    [InlineData("glimmerfx:nova", "hit-star")]            // ours
    [InlineData("user:a", "hit-moon")]
    [InlineData("user:b", "hit-star sise=2")]
    [InlineData("user:c", "")]
    public void A_wrong_sequence_is_not_added(string name, string step)
    {
        Assert.False(Fx.Add(name, step));
        Assert.Null(Fx.Info(name));
        Assert.Single(Said);
    }

    [Fact]
    public void A_name_belongs_to_the_mod_that_added_it()
    {
        Game.Mods.Add("other");
        Assert.True(Fx.Add("user:nova", "hit-star"));
        Game.Caller = "other";
        Assert.False(Fx.Add("user:nova", "hit-flame"));
        Assert.Contains("\"user\" has one", Assert.Single(Said));
        Game.Caller = "user";
        Assert.True(Fx.Add("user:nova", "wave-light"));                         // its own it may change
        Assert.Equal(["wave-light"], Fx.Info("user:nova")!.Steps);
        Game.Mods.Remove("user");
        Game.Caller = "other";
        Assert.True(Fx.Add("user:nova", "hit-flame"));                          // and nobody is left who minds
    }

    [Fact]
    public void Only_a_single_effect_has_an_id()
    {
        Assert.Equal(VfxId.Named("glimmerfx", "hit-star"), Fx.Id("glimmerfx:hit-star"));
        Assert.Empty(Said);
        Assert.True(Fx.Id("star-fall").IsNone && Fx.Id("hit-sun").IsNone);
        Assert.Equal(2, Said.Count);
    }

    [Fact]
    public void Finding_by_meaning()
    {
        Assert.Equal("hit-frost", Fx.Find(where: "hit", tag: "frost")[0].Name);
        Assert.All(Fx.Find(where: "hit"), i => Assert.Equal("hit", i.Where));
        Assert.Equal("hit-frost tint=frost", Fx.Pick("hit", "frost"));
        Assert.Equal("hit-flame", Fx.Pick("hit", "fire"));                      // it has the colours of fire
        Assert.EndsWith(" tint=rose", Fx.Pick("hit", "rose"));                  // no such element: a plain one in its colour
        foreach (var where in Catalog.Wheres)
            foreach (var tag in Fx.All.SelectMany(i => i.Tags).Distinct())
            {
                Assert.Null(Fx.Check(Fx.Pick(where, tag)));
                Assert.True(FxTint.All.ContainsKey(tag), $"no tint {tag}");
            }
        Assert.Empty(Said);
        Fx.Find(where: "hitt");
        Fx.Find(tag: "ice");
        Assert.Equal(2, Said.Count);
    }

    [Fact]
    public void The_list_knows_where_an_adjustment_looks_right()
    {
        Assert.Equal([1, 2, 3], Fx.Info("aura-guardians")!.Ranges["speed"].Only);
        Assert.Equal("0.4 to 2", Fx.Info("hit-star")!.Ranges["count"].ToString());
        Assert.NotNull(Fx.Info("cast-berries")!.Ranges["tint"].Why);
        Assert.True(Fx.Info("beam-hold")!.Line);
        Assert.Contains("\"about\"", Catalog.Json("hit-star"));
    }

    [Fact]
    public void What_a_mod_started_ends_when_it_is_unloaded()
    {
        var called = 0;
        Fx.Play("star-fall", Here).Then(_ => called++);
        Fx.Play("aura-motes", Here);
        Game.Tick();
        Game.Mods.Clear();
        Game.Until(5);
        Assert.Equal((0, 0), (Fx.Local.Running, called));
        Assert.Equal(4, Game.What.Count(w => w == "stop"));     // three effects of the sequence and the loop
    }

    [Fact]
    public void And_when_it_is_loaded_again()
    {
        Fx.Play("aura-motes", Here);
        Game.Until(2);
        Game.Loading = new();
        Fx.Play("aura-shield", Here);
        Game.Until(4);
        Assert.Equal(1, Fx.Local.Running);      // the new one's
        Assert.Equal(Game.Of("aura-motes").Single().Handle, Game.Last("stop").Handle);
    }

    [Fact]
    public void Everything_ends_with_the_world()
    {
        var play = Fx.Play("aura-motes", Here);
        Game.Tick();
        Game.Session++;
        Assert.False(play.IsPlaying);
        Game.Tick();
        Assert.Equal(0, Fx.Local.Running);
    }

    [Fact]
    public void Too_many_at_once_are_said_once_and_a_callback_still_comes()
    {
        var (when, where) = (double.NaN, default(WorldPosition));
        for (var i = 0; i < 300; i++) Fx.Play("aura-motes", Here);
        var bolt = Fx.Fly("bolt-star", Here, Here with { X = 110 }, metresPerSecond: 20).Then(at => (when, where) = (Game.Now, at));
        Assert.False(bolt.IsPlaying);
        Game.Until(1);
        Assert.Equal(Engine.MostPlays, Game.Lines.Count);
        Assert.InRange(when, 0.48, 0.55);                       // when it would have arrived, not when it was left out
        Assert.Equal(110, where.X);
        Assert.Contains("256", Assert.Single(Said));
        Game.Caller = "other";
        Game.Mods.Add("other");
        Assert.True(Fx.Play("hit-star", Here).IsPlaying);       // another mod is not touched by it
        Game.Caller = "user";
        Fx.StopAll();
        Game.Until(1.1);
        Assert.Equal(1, Fx.Local.Running);
    }

    [Fact]
    public void A_callback_belongs_to_the_mod_that_asked_and_may_fail()
    {
        Fx.Fly("bolt-star", Here, Here with { X = 101 }).Then(_ => Fx.Play("aura-motes", Here)).Then(_ => throw new InvalidOperationException("oh"));
        Game.Caller = null;                                     // the library's own tick
        Game.Until(0.2);
        Assert.Equal(1, Fx.Local.Running);
        Assert.Contains("\"user\" failed", Assert.Single(Said));
        Game.Mods.Clear();
        Game.Until(2);
        Assert.Equal(0, Fx.Local.Running);
    }

    [Fact]
    public async Task From_any_thread()
    {
        await Task.WhenAll(Enumerable.Range(0, 8).Select(_ => Task.Run(() => { for (var i = 0; i < 20; i++) Fx.Play("aura-motes", Here).Set(new() { Size = 2 }).Stop(TimeSpan.Zero); }, TestContext.Current.CancellationToken)));
        Assert.Equal(160, Fx.Local.Running);
        Game.Tick();
        Game.Tick();
        Assert.Equal(0, Fx.Local.Running);
    }

    [Fact]
    public void Nothing_and_nobody()
    {
        Assert.False(Fx.Play("hit-star", EntityId.None).IsPlaying);
        Assert.False(Fx.Line("beam-hold", Here, default).IsPlaying);
        var play = Fx.Play("aura-motes", new EntityId(99));     // nobody has this number
        Game.Until(3);
        Assert.False(play.IsPlaying);
        Assert.Empty(Game.Lines);
        Assert.Equal(2, Said.Count);
    }
}

/// <summary>A server and the games of its players: Ann is near, Cid far away.</summary>
[Collection("library")]
public sealed class ServerTests : WithNotebook
{
    private static readonly EntityId Cid = new(9);
    private static readonly FxPeer NearBy = new(1, Ann, null, false), Far = new(2, Cid, null, false), Host = new(3, Ann, null, true);

    public ServerTests()
    {
        Game.Server = true;
        Game.People[Cid] = Here with { X = Here.X + 500 };
        Game.Players.AddRange([NearBy, Far]);
    }

    private (uint Id, Show? Show, Op? Op)[] To(ulong peer) => [.. Game.Sent.Where(s => s.To == peer).Select(s => Notes.Read(s.Note))];

    [Fact]
    public void One_message_starts_it_and_one_changes_it()
    {
        var play = Fx.Play("star-fall tint=holy", Ann);
        Game.Tick();
        var note = Assert.Single(Game.Sent);
        Assert.Equal((1ul, true), (note.To, note.Note.Length < 400));
        Assert.Equal(["column-light", "hit-star", "wave-light"], Notes.Read(note.Note).Show!.Groups[0].Select(s => s.Name));     // what it is made of, not its name
        Assert.Empty(Game.Lines);                       // a server draws nothing
        play.To(new() { Tint = FxTint.Blood }, over: S(2));
        Game.Until(0.5);
        Game.Players.Clear();
        Assert.Equal(2, Game.Sent.Count);
        Assert.IsType<ChangeOp>(Notes.Read(Game.Sent[1].Note).Op);
        Game.Until(4);
        Assert.False(play.IsPlaying);                   // and knows when it is over
    }

    [Fact]
    public void A_beam_that_is_moved_in_every_tick_costs_ten_messages_a_second()
    {
        var beam = Fx.Line("beam-hold", Ann, Here with { X = 110 });
        for (var t = 0.01; t < 2; t += 0.01) { beam.MoveLine(Ann, Here with { X = 110, Z = 200 + t }); Game.Until(t); }
        Assert.InRange(To(1).Length, 15, 23);
        Assert.All(To(1).Skip(3), n => Assert.Equal(0.1f, Assert.IsType<MoveOp>(n.Op).Over, 3));       // each glides to the next
    }

    /// <summary>Whatever is said in every tick, of each kind only the last of it goes out.</summary>
    [Fact]
    public void A_place_a_look_and_a_pulse_in_every_tick_cost_ten_messages_a_second_each()
    {
        var glow = Fx.Play("aura-motes", Here);
        for (var t = 0.01; t < 2; t += 0.01)
        {
            glow.Move(Here with { X = Here.X + t });
            glow.Set(new() { Size = 1 + (float)t });
            glow.Pulse(new() { Brightness = 2 }, every: S(1));
            glow.To(new() { Tint = FxTint.Fire }, over: S(1)).To(new() { Tint = FxTint.Blood }, over: S(1));      // the second takes the place of the first
            Game.Until(t);
        }
        Assert.InRange(To(1).Count(n => n.Op is MoveOp), 15, 22);
        Assert.InRange(To(1).Count(n => n.Op is PulseOp), 15, 22);
        Assert.InRange(To(1).Count(n => n.Op is ChangeOp), 30, 44);
        var last = To(1).Select(n => n.Op).OfType<ChangeOp>().Last();
        Assert.Equal((FxTint.Blood.R / 255f, 1f), (last.Values[0], last.Over));
        Assert.Equal(1 + 2, glow.Show.Tracks[(int)Dial.Size].To, 0.15f);
        // a jump that something glides on from stays one
        Game.Until(2.1);
        Game.Sent.Clear();
        glow.Move(Here);
        glow.Move(Here with { X = 0 }, over: S(1));
        Game.Until(2.2);
        Assert.Equal([0.1f, 1f], To(1).Select(n => ((MoveOp)n.Op!).Over));
    }

    // ---- what a play says of itself, on a server, which draws nothing ----

    private static void Same(FxLook a, FxLook? b)
    {
        foreach (var p in typeof(FxLook).GetProperties().Where(p => p.Name is not (nameof(FxLook.Only) or nameof(FxLook.Except))))
            if (p.GetValue(a) is float f) Assert.Equal(f, Assert.IsType<float>(p.GetValue(b)), 0.002f);
            else Assert.Equal((p.Name, p.GetValue(a)), (p.Name, p.GetValue(b)));
        Assert.Equal(a.Only, b?.Only);
        Assert.Equal(a.Except, b?.Except);
    }

    [Fact]
    public void A_play_says_how_it_looks_now()
    {
        var turn = Fx.Towards(Vector3.UnitX);
        var asked = new FxLook { Tint = FxTint.Frost, Size = 2, Speed = 0.5f, Brightness = 1.5f, Count = 0.7f, Turn = turn, Yaw = 10, Pitch = 20, Spin = 30, Up = 1, Ahead = 2, Side = 3, Lifetime = S(20), FadeOut = S(1), Radius = 300, Only = [Ann], Except = [Ben] };
        var glow = Fx.Play("aura-motes", Here, asked with { Delay = S(0.2), FadeIn = S(0.1) });
        Same(asked, glow.Look);                                                 // before its first tick
        Game.Until(1);
        Same(asked, glow.Look);
        Same(asked, Fx.Play("aura-motes", Here, glow.Look).Look);               // it can be said again
        var plain = Fx.Play("aura-motes", Ann);
        Same(new() { Size = 1, Speed = 1, Brightness = 1, Count = 1, Yaw = 0, Pitch = 0, Spin = 0, Ahead = 0, Side = 0, Radius = 120 }, plain.Look);        // it has its own colours and its own place

        glow.To(new() { Size = 4, Tint = FxTint.Blood, Turn = Fx.Towards(Vector3.UnitZ) }, over: S(2), FxEase.Linear);
        Assert.Equal(2f, glow.Look!.Size);                                      // it only begins
        Game.Until(2);
        Assert.Equal(3f, glow.Look!.Size!.Value, 0.03f);
        Assert.Equal((FxTint.Frost.R + FxTint.Blood.R) / 2, glow.Look.Tint!.Value.R, 2.0);
        Assert.Equal(0.7071f, Vector3.Transform(Vector3.UnitZ, glow.Look.Turn!.Value).X, 0.02f);
        plain.Pulse(new() { Brightness = 3 }, every: S(1));
        Game.Until(2.5);
        Assert.Equal(3f, plain.Look!.Brightness!.Value, 0.01f);                 // the height of a pulse
        plain.Pulse(new(), TimeSpan.Zero).Set(new() { Up = 0.5f });
        Assert.Equal((1f, 0.5f), (plain.Look.Brightness, plain.Look.Up));       // what was said a moment ago counts
    }

    /// <summary>The server tells the steps with their colours, so who comes late sees them, and also the middle of a change.</summary>
    [Fact]
    public void Everybody_sees_the_same_colours_of_a_sequence()
    {
        Assert.True(Fx.Add("user:glow", "aura-motes tint=#ff8000", "aura-silk tint=#40a0ff", "aura-mark"));
        var play = Fx.Play("user:glow", Here);
        Assert.Null(play.Look!.Tint);                                           // on a server, which draws nothing
        Game.Tick();
        Same_();
        play.Pulse(new() { Tint = FxTint.Frost }, every: S(1.7));
        Game.Until(0.8);
        Same_();
        play.Pulse(new(), TimeSpan.Zero).To(new() { Tint = FxTint.Blood }, over: S(2));
        Game.Until(1.5);
        Same_();
        Assert.Equal(FxTint.Blood, play.Look!.Tint);
        Game.Until(4);
        Same_();
        Assert.All(play.Show.Parts, p => Assert.Equal(FxTint.Blood, play.Show.Shade(p).Tint));
        Assert.Equal(FxTint.Fire, Copy(Fx.Play("aura-flame", Here)).Parts.Select(p => Copy(Fx.Play("aura-flame", Here)).Shade(p).Tint).Single());
        // a word that was written at the call is still one for who comes late
        var text = Fx.Play("aura-motes tint=gold; user:glow; aura-mark", Here).Set(new() { Tint = FxTint.Teal });
        Game.Until(4.5);
        Assert.Equal([FxTint.Gold, FxTint.Teal, FxTint.Teal, FxTint.Teal, FxTint.Teal], Copy(text).Parts.Select(p => Copy(text).Shade(p).Tint));

        Show Copy(FxPlay p)
        {
            var copy = Notes.Read(Notes.Of(p.Show)).Show!;
            copy.Advance(0, _ => null);
            return copy;
        }
        void Same_() { var copy = Copy(play); Assert.Equal(play.Show.Parts.Select(p => play.Show.Shade(p).Tint), copy.Parts.Select(p => copy.Shade(p).Tint)); }
    }

    /// <summary>What is read and said again a little larger in every tick gets as far as it was said, though only ten changes a second go out.</summary>
    [Fact]
    public void What_is_read_can_be_said_again_in_every_tick()
    {
        var glow = Fx.Play("aura-motes", Here);
        Game.Tick();
        for (var i = 1; i <= 100; i++)
        {
            glow.Set(new() { Size = glow.Look!.Size + 0.01f });
            glow.Move(glow.Position!.Value with { X = glow.Position.Value.X + 0.1 });
            Game.Until(i * 0.01);
        }
        Assert.Equal(2f, glow.Look!.Size!.Value, 0.001f);
        Assert.Equal(Here.X + 10, glow.Position!.Value.X, 0.001);
        Assert.InRange(To(1).Length, 15, 25);
    }

    /// <summary>Any thread may ask while the tick goes on: it never gets half of one place and half of the next.</summary>
    [Fact]
    public void Another_thread_can_ask()
    {
        var glow = Fx.Play("aura-motes", Here);
        var done = false;
        var asks = Task.Run(() =>
        {
            var asked = 0;
            for (; !Volatile.Read(ref done); asked++)
            {
                var at = glow.Position!.Value;
                Assert.Equal(at.X - Here.X, at.Y - Here.Y, 1e-6);
                Assert.Equal(at.X - Here.X, at.Z - Here.Z, 1e-6);
            }
            return asked;
        }, TestContext.Current.CancellationToken);
        for (var i = 1; i < 3000; i++)
        {
            glow.Move(new(Here.X + i, Here.Y + i, Here.Z + i));
            Game.Now += 0.05;
            Game.Tick();
        }
        Volatile.Write(ref done, true);
        Assert.True(asks.GetAwaiter().GetResult() > 0);
    }

    [Fact]
    public void What_is_over_says_nothing()
    {
        var once = Fx.Fly("bolt-star", Ann, Ben);
        var gone = Fx.Play("aura-motes", Here);
        var never = Fx.Play("aura-moats", Here);
        void Silent(FxPlay p) => Assert.Equal((null, null, null, null), (p.Look, p.Position, p.Ends, p.TimeLeft));
        Silent(never);
        Game.Until(0.1);
        Assert.NotNull(once.Position);
        gone.Stop(S(2));
        Silent(gone);
        Game.Until(5);
        Silent(once);
        var world = Fx.Play("aura-motes", Here);
        Game.Session++;
        Silent(world);
    }

    [Fact]
    public void A_play_says_where_it_is()
    {
        void Near(WorldPosition a, WorldPosition? b, double most = 1e-3) => Assert.InRange(a.DistanceTo(b!.Value), 0, most);
        var there = Here with { X = Here.X + 20 };
        var bolt = Fx.Fly("bolt-star", Here, there, metresPerSecond: 20, arc: 2).Then("hit-star");
        var glow = Fx.Play("aura-motes up=2", Here);
        var worn = Fx.Play("aura-motes", Ann);
        var beam = Fx.Line("beam-hold", Ann, Ben);
        var ray = Fx.Play("beam-hold yaw=90", Here);
        Near(Here, bolt.Position);
        Near(Here, worn.Position);
        Near(there with { X = Here.X + 10 }, ray.Ends!.Value.To);
        Assert.Null(glow.Ends);
        Game.Until(0.5);
        Near(new(Here.X + 10, Here.Y + 2, Here.Z), bolt.Position, 0.3);         // in the middle of its way, at the top of its bow
        Near(bolt.Show.Place(bolt.Show.Parts[0]).At, bolt.Position);            // where it is drawn
        Assert.Equal((Here, there), bolt.Ends);
        Near(Here, glow.Position);
        glow.Move(there, over: S(2));
        Game.Until(1.5);
        Near(Here with { X = Here.X + 10 }, glow.Position, 0.3);
        Near(there, bolt.Position);                                             // the hit after it
        Game.People[Ben] = there with { X = there.X + 5 };
        Game.Tick();
        Assert.Equal(there.X + 5, beam.Ends!.Value.To.X, 0.5);
        Assert.Equal(beam.Position, beam.Ends.Value.From);
        beam.MoveLine(Here, there);
        Assert.Equal((Here, there), beam.Ends);                                 // what was said a moment ago counts
    }

    [Theory]
    [InlineData("star-fall")]
    [InlineData("star-fall speed=0.5 at=300")]
    [InlineData("hit-star at=300; wave-light at=900 speed=2; hit-spark for=200")]
    [InlineData("aura-motes for=3000")]
    [InlineData("bolt-star fly=5 > hit-star > aura-motes for=500")]
    [InlineData("ground-sigil for=800 > bolt-star fly=20; hit-star at=100")]
    public void A_play_says_how_long_it_still_runs(string effect)
    {
        var play = Fx.Line(effect, Here, Here with { X = Here.X + 10 });
        var ends = new List<double>();
        for (var t = 0.0; play.TimeLeft is { } left; t += 0.05) { ends.Add(Game.Now + left.TotalSeconds); Game.Until(t); }
        Assert.All(ends, e => Assert.InRange(e, Game.Now - 0.08, Game.Now + 0.03));
        Assert.True(ends.Count > 5);
        Assert.Equal(TimeSpan.MaxValue, Fx.Play("aura-motes", Here).TimeLeft);
        Assert.Equal(TimeSpan.MaxValue, Fx.Play("hit-star", Here).Then("aura-motes").TimeLeft);
        Assert.Equal(TimeSpan.MaxValue, Fx.Play("aura-motes", Here, new() { Lifetime = TimeSpan.MaxValue }).TimeLeft);
    }

    /// <summary>Nobody said where to: a line on somebody goes the way they look when it starts, the same way in every game.</summary>
    [Fact]
    public void A_beam_on_somebody_goes_the_way_they_look()
    {
        Game.Faces[Ann] = 90;
        var beam = Fx.Play("beam-hold", Ann);
        Vector3 Way((WorldPosition A, WorldPosition B) e) { var w = Show.Way(e.A, e.B); return new(MathF.Round(w.X, 3), MathF.Round(w.Y, 3), MathF.Round(w.Z, 3)); }
        Assert.Equal(new(10, 0, 0), Way(beam.Ends!.Value));
        Game.Tick();
        Game.Faces[Ann] = 180;
        Game.Until(1);
        Assert.Equal(new(10, 0, 0), Way(beam.Ends!.Value));
        var copy = To(1).Single().Show!;
        copy.Advance(0, _ => Here);
        Assert.Equal(beam.Show.Ends(), copy.Ends());
        Assert.Equal((Here.X + 0.45, Here.Z - 0.38), (Math.Round(copy.Ends().A.X, 3), Math.Round(copy.Ends().A.Z, 3)));     // from the right hand
        // what is said wins, and degrees come on top
        Assert.Equal(new(0, 0, 10), Way(Fx.Play("beam-hold", Ann, new() { Turn = Quaternion.Identity }).Ends!.Value));
        Assert.Equal(new(-10, 0, 0), Way(Fx.Play("beam-hold yaw=90", Ann).Ends!.Value));
        // a turn begins at the way it goes, and what stands on somebody is not turned
        beam.To(new() { Turn = Quaternion.Identity }, over: S(2), FxEase.Linear);
        Game.Until(1.01);
        Assert.InRange(beam.Ends.Value.To.X - beam.Ends.Value.From.X, 9.9, 10);
        var worn = Fx.Play("aura-motes", Ann);
        Game.Tick();
        Assert.Null(worn.Show.Place(worn.Show.Parts[0]).Turn);
        Game.Server = false;
        Assert.Equal(new(0, 0, 10), Way(Fx.Play("beam-hold", Ann).Ends!.Value));      // a client cannot tell yet
    }

    /// <summary>A player's game that loses sight of somebody: their loop is put away once, and comes back with them.</summary>
    [Theory]
    [InlineData("aura-motes")]
    [InlineData("orb-lamp ahead=1 spin=90")]        // carried by us, not by Kiln
    public void A_loop_waits_for_who_is_out_of_sight(string effect)
    {
        Fx.Play(effect, Ann);
        Game.Tick();
        Fx.Local.Receive(Game.Sent[0].Note);
        Game.Until(1);
        Game.OutOfSight.Add(Ann);
        Game.Until(5);
        Assert.Equal((1, 1), (Game.What.Count(w => w is "on" or "at"), Game.What.Count(w => w is "stop" or "cut")));
        var lines = Game.Lines.Count;
        Game.OutOfSight.Clear();
        Game.People[Ann] = Here with { X = Here.X + 60 };       // they went on meanwhile
        Game.Until(5.1);
        Assert.Contains(Game.Lines[lines].What, new[] { "on", "at" });
        Assert.DoesNotContain("stop", Game.What.Skip(lines));
    }

    [Fact]
    public void Who_comes_in_the_middle_of_a_glide_sees_the_rest_of_it()
    {
        var play = Fx.Play("wave-light; aura-motes along=1", Here);
        var line = Fx.Line("beam-hold", Here, Here with { X = 110 });
        Game.Tick();
        play.Move(Here with { X = 120 }, over: S(4), FxEase.Soft).ToString();
        play.To(new() { Turn = Fx.Towards(Vector3.UnitX) }, over: S(4));
        line.Move(Here with { X = 120 }, over: S(4));
        Game.Until(2);
        foreach (var show in (Show[])[play.Show, line.Show])
        {
            var copy = Notes.Read(Notes.Of(show)).Show!;
            for (var i = 0; i < 3; i++)                         // in the middle, near the end, there
            {
                foreach (var s in (Show[])[show, copy]) s.Advance(0.9, _ => null);
                var (is_, was) = (copy.Place(copy.Parts[^1]), show.Place(show.Parts[^1]));
                Assert.True(is_.At.DistanceTo(was.At) < 0.01, $"{i}: {is_.At} is not {was.At}");
                Assert.True(is_.Turn == was.Turn || Math.Abs(Quaternion.Dot(is_.Turn!.Value, was.Turn!.Value)) > 0.9999f);
            }
        }
    }

    /// <summary>A server with a later version: what it knows more, a dial or a word of a step, costs this game that and nothing else.</summary>
    [Fact]
    public void What_a_later_version_can_say_more_is_passed_over()
    {
        var w = new NetWriter();
        w.Byte(1);
        w.Byte(2);
        w.UInt32(5);
        w.VarUInt(1ul << (int)Dial.Size | 1ul << Show.Dials + 3 | 1ul << 40);
        foreach (var v in new[] { 2f, 77f, 78f }) w.Single(v);
        foreach (var no in new[] { false, false, false }) w.Bool(no);
        w.Single(1.5f);
        w.Byte((byte)FxEase.Out);
        var change = Assert.IsType<ChangeOp>(Notes.Read(w.ToArray()).Op);
        Assert.Equal((1 << (int)Dial.Size, 2f, 1.5f, FxEase.Out), (change.Mask, change.Values[(int)Dial.Size], change.Over, change.Ease));
    }

    [Fact]
    public void Many_things_after_it_arrive_all()
    {
        var play = Fx.Play("aura-motes for=100", Here);
        for (var i = 0; i < 300; i++) play.Then("hit-star");
        Game.Tick();
        var copy = Assert.Single(To(1)).Show!;
        Assert.Equal((2, 300), (copy.Groups.Count, copy.Groups[1].Count));
        Assert.Equal("hit-star", copy.Groups[1][^1].Name);
    }

    /// <summary>What runs and does not change costs a server and a player's game no memory, so it never makes the game's clean-up stutter.</summary>
    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void Two_hundred_loops_in_the_air_ask_for_no_memory(bool server)
    {
        Game.Server = server;
        for (var i = 0; i < 100; i++) { Fx.Play("aura-motes", Ann); Fx.Line("beam-hold", Ann, Ben); }
        Game.Until(1.1);
        var before = GC.GetAllocatedBytesForCurrentThread();
        for (var i = 0; i < 50; i++) { Fx.Tick(server); Game.Now += 0.01; }         // within one second: who is near is asked once in each
        Assert.InRange((GC.GetAllocatedBytesForCurrentThread() - before) / 50, 0, 256);
    }

    [Fact]
    public void Who_sees_it()
    {
        Fx.Play("hit-star", Here, new() { Radius = -1 });
        Game.Tick();
        Assert.Equal([1ul, 2ul], Game.Sent.Select(s => s.To));
        Game.Sent.Clear();
        Fx.Play("hit-star", Here, new() { Radius = -1, Only = [Cid] });
        Fx.Play("hit-star", Here, new() { Radius = -1, Except = [Cid] });
        Fx.Play("hit-star", Here, new() { Radius = 501, Only = [Cid] });
        Game.Until(0.1);
        Assert.Equal([2ul, 1ul, 2ul], Game.Sent.Select(s => s.To));
    }

    [Fact]
    public void Who_comes_later_sees_what_still_runs()
    {
        var aura = Fx.Play("aura-motes tint=holy in=300", Ann);
        Fx.Play("hit-star", Here);
        Game.Until(5);
        Assert.Empty(To(2));
        aura.Set(new() { Size = 2 });
        Game.Until(6);
        Game.People[Cid] = Here with { X = Here.X + 50 };
        Game.Until(7.2);
        var late = Assert.Single(To(2)).Show!;
        Assert.Equal("aura-motes", late.Groups[0][0].Name);
        Assert.Equal(2, late.Tracks[(int)Dial.Size].To);
        Assert.InRange(late.Age, 5.9, 7.2);             // past its coming up
        aura.Stop();
        Game.Until(7.4);
        Assert.IsType<StopOp>(To(2)[^1].Op);
        Assert.IsType<StopOp>(To(1)[^1].Op);
    }

    [Fact]
    public void A_players_game_plays_what_it_is_told()
    {
        var play = Fx.Play("aura-motes tint=holy", Ann, new() { FadeOut = S(1) });
        Fx.Fly("bolt-star", Ann, Ben, arc: 1).Then("hit-star").Pulse(new() { Brightness = 2 }, every: S(1));
        var sent = 0;
        void Deliver() { for (; sent < Game.Sent.Count; sent++) if (Game.Sent[sent].To == 1) Fx.Local.Receive(Game.Sent[sent].Note); }
        for (var t = 0.01; t < 3; t += 0.01)
        {
            Game.Until(t);
            Deliver();
            if (Math.Abs(t - 1.5) < 0.004) play.Stop();
        }
        Assert.Equal(FxTint.Holy, Tint(Game.Of("aura-motes").Single().Values));
        Assert.Equal("on", Game.Of("aura-motes").Single().What);
        Assert.Single(Game.Of("bolt-star"));
        Assert.Equal("on", Game.Of("hit-star").Single().What);          // it bursts on who it flew to
        Assert.Equal(2.5, Game.Last("cut").When, 1);                    // a second after Stop
        Assert.Equal((0, 0), (Fx.Everybody.Running, Fx.Local.Running));
    }

    [Fact]
    public void A_host_plays_it_once()
    {
        Game.Players.Clear();
        Game.Players.Add(Host);
        var play = Fx.Play("aura-motes", Ann);
        Game.Until(3);
        play.Stop();
        Game.Until(4);
        Assert.Equal(["on", "stop"], Game.What);
        Assert.Empty(Game.Sent);                        // from hand to hand
    }

    [Fact]
    public void A_stranger_with_the_same_number_does_not_get_it()
    {
        Fx.Play("aura-motes", Ann);
        Game.Tick();
        Game.People[Ann] = Here with { X = Here.X + 60 };       // in this game number 7 is somebody else
        Fx.Local.Receive(Game.Sent[0].Note);
        for (var t = Game.Now; t < 1.9; t += 0.01) { Fx.Tick(server: false); Game.Now += 0.01; }
        Assert.Empty(Game.Lines);
        for (var t = Game.Now; t < 2.5; t += 0.01) { Fx.Tick(server: false); Game.Now += 0.01; }
        Assert.Equal(("at", Math.Round(Here.X)), (Game.Lines.Single().What, Math.Round(Game.Lines.Single().At.X)));      // where the server saw them
    }

    [Fact]
    public void A_newer_server_and_a_broken_note_are_no_accident()
    {
        Fx.Local.Receive([9, 1, 0, 0, 0, 0]);
        Fx.Local.Receive([1, 1, 5]);
        Game.Tick();
        Assert.Equal(2, Said.Count);
    }
}

/// <summary>The examples of the interface listing, as they stand there: they build, start what they say and give no warning.</summary>
[Collection("library")]
public sealed class ExampleTests : WithNotebook
{
    private readonly EntityId player = Ann, caster = Ann, healer = Ann, target = Ben, friend = Ben;

    [Fact]
    public void In_ten_minutes()
    {
        var at = Here;
        Fx.Play("hit-star", at);
        Fx.Play("hit-star tint=frost size=2", at);
        Fx.Play("hit-star", at, new() { Tint = FxTint.Frost, Size = 2 });
        Fx.Play("aura-motes", player);
        Fx.Play("cast-frost", Fx.On(player, Slot.HandL));
        Fx.Line("beam-hold", caster, target);
        Fx.Fly("bolt-star", caster, target).Then("hit-star");
        Fx.Play(Fx.Pick("hit", "frost"), at);
        var glow = Fx.Play("aura-motes", player);
        glow.To(new() { Tint = FxTint.Blood }, over: TimeSpan.FromSeconds(2));
        glow.Stop();
        Game.Until(1);
        Assert.Empty(Said);
        Assert.Equal(["aura-motes", "beam-hold", "bolt-star", "cast-frost", "hit-frost", "hit-star"], Started());
    }

    [Fact]
    public void Five_of_them()
    {
        var (at, normal, hurt) = (Here, Vector3.UnitX, new List<EntityId>());
        void Hurt(EntityId who, WorldPosition where) => hurt.Add(who);

        Fx.Play(Fx.Pick("hit", "frost"), at, new() { Turn = Fx.Towards(normal) });

        var shield = Fx.Play("aura-shield tint=holy in=300 for=10000 out=600", player);
        shield.Pulse(new() { Brightness = 2.5f, Size = 1.1f }, every: TimeSpan.FromMilliseconds(250), times: 1);

        Fx.Fly("bolt-frost", Fx.On(caster, Slot.HandR), target, metresPerSecond: 25, arc: 1).Then("hit-frost").Then(at => Hurt(target, at));

        var beam = Fx.Line("beam-hold tint=life", healer, friend);
        beam.To(new() { Tint = FxTint.Blood, Size = 0.4f }, over: TimeSpan.FromSeconds(3));

        Fx.Add("my-mod:level-up", "ground-sigil size=0.4 speed=1.5", "column-light at=300", "hit-star up=1.3 at=500 tint=gold", "aura-motes at=600 for=3000");
        Fx.Play("my-mod:level-up", player, new() { Only = [player] });

        Game.Until(0.2);
        Assert.Empty(hurt);
        Game.Until(1);
        Assert.Equal([target], hurt);
        Assert.Empty(Said);
        Assert.Equal(["aura-motes", "aura-shield", "beam-hold", "bolt-frost", "column-light", "ground-sigil", "hit-frost", "hit-star"], Started());
    }

    private string[] Started() => [.. Fx.All.Select(i => i.Name).Where(n => Game.Of(n).Any(l => l.What is "at" or "on"))];
}

/// <summary><c>/fx</c> and the contract, without a loader: what they do with the text they get.</summary>
[Collection("library")]
public sealed class TextTests : WithNotebook
{
    private readonly List<string> _said = [];
    private readonly FxTry _try;

    public TextTests()
    {
        (Game.Caller, Game.Server) = ("glimmerfx", true);
        Game.Mods.Add("glimmerfx");
        _try = new(Ann, who => (Here, Quaternion.Identity));
        Game.Players.Add(new(1, Ann, null, false));
        Game.Players.Add(new(2, Ben, null, false));
    }

    private string? Fx_(string line) => _try.Do(line, _said.Add);
    private (ulong To, Show? Show, Op? Op)[] Sent() { Game.Tick(); var all = Game.Sent.Select(s => (s.To, Notes.Read(s.Note))).ToArray(); Game.Sent.Clear(); return [.. all.Select(a => (a.To, a.Item2.Show, a.Item2.Op))]; }

    [Fact]
    public void Trying_an_effect_and_changing_it()
    {
        Assert.Null(Fx_("hit-star tint=frost size=2"));
        var first = Assert.Single(Sent());                                      // for the one who asked alone
        Assert.Equal((1ul, 203), (first.To, first.Show!.From.At.Z));
        Assert.Null(Fx_("size=3 over=500"));                                    // still running: it changes
        Assert.Equal(0.5f, Assert.IsType<ChangeOp>(Assert.Single(Sent()).Op).Over);
        Game.Until(3);
        Assert.Null(Fx_("speed=0.5"));                                          // over: again, with all of it
        var again = Assert.Single(Sent()).Show!;
        Assert.Equal((3f, 0.5f), (again.Tracks[(int)Dial.Size].To, again.Tracks[(int)Dial.Speed].To));
        Assert.Equal("tint=frost size=3 speed=0.5", _try.Adjustments);
        Assert.Null(Fx_("radius=60"));
        Assert.Equal([1ul, 2ul], Sent().Where(s => s.Show != null).Select(s => s.To));
        Assert.Contains("write tint=", Fx_("color=red"));
        Assert.Contains("hit-star", Fx_("hit-sta"));
    }

    [Fact]
    public void Where_it_plays()
    {
        Fx_("aura-motes on me");
        Assert.Equal(Ann, Sent()[0].Show!.From.Who);
        Fx_("beam-hold");                                                       // a line is one without being told
        Assert.Equal(211, Sent().Last().Show!.To!.At.Z);
        Fx_("bolt-star line fly=20 > hit-star");
        Assert.Equal(2, Sent().Last().Show!.Groups.Count);
        Assert.Null(Fx_("stop"));
        Game.Until(1);
        Assert.Equal(0, Fx.Everybody.Running);
    }

    /// <summary>A sequence with a beam, on the way every door opens: at one place and on somebody it goes 10 m ahead.</summary>
    [Fact]
    public void A_beam_in_a_sequence_plays_through_every_door()
    {
        var c = new Contract(() => "one");
        double Metres(Show s)
        {
            s.Advance(0, who => Game.People[who]);
            for (var i = 0; i < 20; i++) s.Advance(0.01, who => Game.People[who]);
            Part Of(string name) => s.Parts.Single(p => p.Step.Name == name);
            var beam = s.Place(Of("beam-ray"));
            var burst = s.Place(Of("hit-star"));
            var end = Show.Plus(beam.At, Vector3.Transform(Vector3.UnitZ * 10 * beam.Scale, beam.Turn!.Value));
            return burst.On is null ? burst.At.DistanceTo(end) : 0;             // on somebody it is where a hit belongs
        }
        Assert.True(Fx.Add("my-mod:lance", "cast-star size=0.8", "beam-ray at=120 size=1.15", "beam-shaft at=140 size=0.75", "hit-star along=1 at=180 size=0.7"));
        Assert.True(Fx.Info("my-mod:lance")!.Line);
        c.Play(("my-mod:lance", Here.X, Here.Y, Here.Z));
        c.PlayOn(("my-mod:lance", Ann.Value));
        c.Line(("my-mod:lance", Here.X, Here.Y, Here.Z, Here.X, Here.Y + 3, Here.Z - 7));
        c.LineFrom(("my-mod:lance", Ann.Value, Here.X, Here.Y, Here.Z + 5));
        c.Between(("my-mod:lance", Ann.Value, Ben.Value));
        Assert.Null(Fx_("my-mod:lance"));
        Assert.Null(Fx_("my-mod:lance ahead"));
        Assert.Null(Fx_("my-mod:lance on me"));
        var shows = Sent().Where(s => s.To == 1 && s.Show is not null).Select(s => s.Show!).ToArray();
        Assert.Equal(6, shows.Length);                                          // of the three tries the last one is left
        Assert.All(shows, s => Assert.InRange(Metres(s), 0, 0.01));
    }

    [Fact]
    public void On_oneself_a_beam_goes_where_one_looks()
    {
        var me = new FxTry(Ann, _ => (Here, Fx.Towards(Vector3.UnitX)));
        Game.Faces[Ann] = 90;
        Assert.Null(me.Do("beam-hold on me", _said.Add));
        var (a, b) = Sent()[0].Show!.Ends();
        Assert.Equal((10, 0), (Math.Round(b.X - a.X, 3), Math.Round(b.Z - a.Z, 3)));
        Assert.Null(me.Do("aura-motes on me", _said.Add));
        Assert.Null(Sent().Last(s => s.Show is not null).Show!.Turn);
    }

    [Fact]
    public void Through_the_list_and_again_and_again()
    {
        Assert.Null(Fx_("list frost"));
        Assert.All(_said, s => Assert.Contains(": ", s));
        Fx_("next");
        var first = _try.Now!.Effect;
        Fx_("next");
        Assert.NotEqual(first, _try.Now!.Effect);
        Fx_("previous");
        Assert.Equal(first, _try.Now!.Effect);
        Assert.NotNull(Fx_("list nothing-like-it"));
        Fx_("hit-star");
        Fx_("repeat");
        Game.Sent.Clear();
        for (var t = 0.0; t < 5; t += 0.05) { Game.Until(t); _try.Tick(Game.Now); }
        Assert.InRange(Game.Sent.Count(s => s.To == 1), 3, 4);                  // 1.1 s and half a second of rest
        Fx_("repeat");
        Assert.False(_try.Repeats);
        Assert.Null(Fx_("info star-fall"));
        Assert.Null(Fx_(""));
    }

    [Fact]
    public void The_contract_gives_numbers_that_belong_to_who_got_them()
    {
        var who = "one";
        var c = new Contract(() => who);
        Assert.Equal(1, c.Play(("aura-motes tint=holy", Here.X, Here.Y, Here.Z)));
        Assert.Equal(2, c.Between(("bolt-star fly=20 > hit-star", Ann.Value, Ben.Value)));
        Assert.Equal(0, c.Play(("aura-moats", 1, 2, 3)));
        Assert.Equal(0, c.PlayOn(("aura-motes", 0)));
        Assert.True(c.See((1, Ben.Value, false)));
        Assert.Equal([1ul], Sent().Where(s => s.Show!.Groups[0][0].Name == "aura-motes").Select(s => s.To));     // not to Ben
        Assert.True(c.Change((1, "tint=blood over=2000 ease=linear")));
        Assert.Equal((2f, FxEase.Linear), Sent().Select(s => (ChangeOp)s.Op!).Select(o => (o.Over, o.Ease)).Single());
        Game.Until(0.5);
        Assert.Empty(Said.Where(s => !s.Contains("aura-moats") && !s.Contains("None")));
        Assert.True(c.Change((1, "at=300 in=200 size=2 times=1.5")));           // a start is over, and a pulse has no half
        Assert.Equal(["for starting an effect", "for starting an effect", "a whole number"], Said.TakeLast(3).Select(s => s[^(s.EndsWith("effect") ? 22 : 14)..]));
        Assert.True(c.Change((1, "brightness=2 pulse=900 times=3")));
        Assert.Equal(3, ((PulseOp)Sent().Last().Op!).Times);
        Assert.True(c.Move((1, Here.X + 1, Here.Y, Here.Z)));
        Assert.Equal((true, Here.X + 1, Here.Y, Here.Z), c.Position(1));
        Assert.Equal((false, 0, 0, 0, 0, 0, 0), c.Ends(1));
        Assert.Equal(-1, c.TimeLeft(1));
        Assert.True(c.Change((1, "brightness=1 pulse=0")));
        var said = Said.Count;
        var look = c.Look(1);
        Assert.StartsWith("tint=#", look);
        Assert.Contains(" size=2 speed=1 brightness=1 count=1 ahead=0 side=0 yaw=0 pitch=0 spin=0 radius=120", look);
        Assert.True(c.Change((1, look)));                                       // the same words
        Assert.Equal(look, c.Look(1));
        Assert.Equal(said, Said.Count);
        var flight = c.Line(("bolt-star fly=20 > hit-star", 1, 2, 3, 21, 2, 3));
        Assert.Equal((true, 1, 2, 3, 21, 2, 3), c.Ends(flight));
        Assert.InRange(c.TimeLeft(flight), 1500, 3000);
        who = "two";
        Assert.False(c.Stop((1, 0)));
        Assert.False(c.Playing(1));
        Assert.Equal(("", false, 0), (c.Look(1), c.Position(1).known, c.TimeLeft(1)));
        who = "one";
        Assert.True(c.Stop((1, 0)));
        Assert.False(c.Playing(1));
        Assert.Equal(("", false, 0), (c.Look(1), c.Position(1).known, c.TimeLeft(1)));
        Assert.Equal("hit-frost tint=frost", c.Pick(("hit", "frost")));
        Assert.StartsWith("hit-frost", c.Find(("hit", "frost")));
        Assert.Contains("about", c.Info("hit-star"));
    }

    [Fact]
    public void Somebody_who_comes_in_the_middle_gets_it_as_it_stands()
    {
        var play = Fx.Play("aura-motes up=1", Ann, new() { Tint = FxTint.Holy, Lifetime = S(60), FadeOut = S(2) });
        Game.Tick();
        play.To(new() { Tint = FxTint.Blood, Size = 3 }, over: S(4), FxEase.Out).Pulse(new() { Brightness = 2 }, every: S(1)).Then("hit-star");
        Game.Until(2);
        var show = play.Show;
        var copy = Notes.Read(Notes.Of(show)).Show!;
        foreach (var s in (Show[])[show, copy]) s.Advance(0.3, _ => Here);
        for (var i = 0; i < Show.Dials; i++) Assert.Equal(show.Now[i], copy.Now[i], 3);
        Assert.Equal((show.Lifetime, show.FadeOut, show.Main, show.Groups.Count), (copy.Lifetime, copy.FadeOut, copy.Main, copy.Groups.Count));
        Assert.Equal(show.Seen(show.Parts[0]), copy.Seen(copy.Parts[0]), 3);
    }
}
