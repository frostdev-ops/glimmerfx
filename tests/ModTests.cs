// SPDX-License-Identifier: MIT
using Kiln;
using Kiln.TestKit;
using Xunit;

namespace GlimmerFX.Tests;

/// <summary>Both mods in Kiln's own loader: what a player gets with the library, and without it.</summary>
public sealed class ModTests : IDisposable
{
    public void Dispose() => Failure.Tell();

    private static string DataOnly => Path.Combine(AppContext.BaseDirectory, "data-only");
    private static int Effects => Directory.GetFiles(Path.Combine(AppContext.BaseDirectory, "library", "blocks"), "*.json").Length;

    [Theory]
    [InlineData(HarnessSide.DedicatedServer)]
    [InlineData(HarnessSide.HostingClient)]
    public void A_mod_that_depends_on_the_library_plays_through_it(HarnessSide side)
    {
        using var kiln = new KilnHarness(new() { Side = side });
        var library = kiln.Load<GlimmerFXMod>();
        var user = kiln.Load<GlimmerFXUser.UserMod>();
        kiln.Step();
        Assert.True(library.IsLoaded, library.Error ?? kiln.DumpLogs());
        Assert.True(user.IsLoaded, user.Error ?? kiln.DumpLogs());
        Assert.True(kiln.HasLog($"{Effects} effects, ", library.Id), kiln.DumpLogs());

        var ada = kiln.Players.Join("Ada", rights: PlayerPermissions.KickBan, position: new(10, 20, 30));
        kiln.Step();
        var list = kiln.RunCommand("fx list blessing");
        Assert.True(list.Ok, kiln.DumpLogs());
        Assert.Contains("glimmerfx-user:blessing", string.Join('\n', list.Output));   // one list for both mods
        foreach (var command in (string[])["spark", "bless", "throw", "aura", "fx hit-star tint=#40a0ff speed=0.5", "fx size=2 over=300", "fx repeat", "fx next", "fx beam-hold", "fx aura-motes on me", "fx pulse=500 brightness=2", "fx info star-fall", "fx reset", "fx stop"])
        {
            var said = kiln.RunCommand(ada, command);
            Assert.True(said.Ok, $"/{command}: {said.Error}\n{kiln.DumpLogs()}");
        }
        Assert.Contains("hit-star", kiln.RunCommand(ada, "fx sun-star").Error);      // a wrong name lists the ones close to it
        kiln.Step(80);
        Assert.True(user.IsLoaded && library.IsLoaded, kiln.DumpLogs());
    }

    // "^0.1" is what mods for 0.1.0 say, and they have to go on loading
    [Theory]
    [InlineData("^0.1", true)]
    [InlineData("^0.1.0", true)]
    [InlineData("^0.1.1", true)]
    [InlineData("^0.2", false)]
    public void Kiln_loads_a_mod_beside_this_version_when_it_asks_for_it(string range, bool loads)
    {
        using var kiln = new KilnHarness();
        var library = kiln.Load<GlimmerFXMod>();
        var folder = Directory.CreateTempSubdirectory("glimmerfx-range-").FullName;
        File.WriteAllText(Path.Combine(folder, "kiln.mod.json"), $$"""{ "id": "asks", "name": "Asks", "version": "0.1.0", "apiVersion": "0.2", "side": "both", "clients": "mod", "dependencies": { "glimmerfx": "{{range}}" } }""");
        var asks = kiln.LoadFolder(folder);
        if (loads) kiln.Step();
        else Assert.Contains($"glimmerfx {range}", Assert.Throws<ModLoadException>(() => kiln.Step()).Message);
        Assert.Equal(loads, asks.IsLoaded && library.IsLoaded);
        Directory.Delete(folder, recursive: true);
    }

    [Fact]
    public void Without_the_library_the_mod_is_refused_by_name()
    {
        using var kiln = new KilnHarness();
        kiln.Load<GlimmerFXUser.UserMod>();
        Assert.Contains("missing dependency glimmerfx ^0.1", Assert.Throws<ModLoadException>(() => kiln.Step()).Message);
    }

    // One test, because Kiln compiles block files once in a process: a mod that writes the names right, and one that does not.
    [Fact]
    public void A_mod_of_data_only_finds_the_effects_by_name()
    {
        using var kiln = new KilnHarness();
        kiln.Load<GlimmerFXMod>();
        var right = kiln.LoadFolder(DataOnly);
        var folder = Directory.CreateTempSubdirectory("glimmerfx-wrong-").FullName;
        Directory.CreateDirectory(Path.Combine(folder, "blocks"));
        foreach (var file in (string[])["kiln.mod.json", "blocks/glow.json"])
            File.WriteAllText(Path.Combine(folder, file), File.ReadAllText(Path.Combine(DataOnly, file)).Replace("glimmerfx:hit-star", "glimmerfx:hit-moon").Replace("glimmerfx-data-user", "wrong"));
        var wrong = kiln.LoadFolder(folder);
        kiln.Step(3);
        kiln.As(right, () => Blocks.Find("blue_star"));      // without the game nothing asks for the block files by itself
        kiln.Step(2);
        var report = kiln.Run(Blocks.Report);
        Assert.True(report.ContainsKey(right.Id) && report.ContainsKey(wrong.Id), kiln.DumpLogs());

        Assert.Empty(report["glimmerfx"].Errors);
        Assert.Equal(Effects, report["glimmerfx"].Blocks.Count);
        // The right names get as far as the game's own data, which is not here; the wrong one is refused before that. What Kiln says about the
        // missing game depends on what it asks for first, so only what it says about our names counts.
        Assert.True(report[right.Id].Errors.All(e => !e.Contains("glimmerfx")), string.Join('\n', report[right.Id].Errors));
        Assert.Contains(report[wrong.Id].Errors, e => e.Contains("no block \"hit-moon\" in mod glimmerfx"));
    }

    [Fact]
    public void A_mod_of_data_only_is_refused_without_the_library()
    {
        using var kiln = new KilnHarness();
        kiln.LoadFolder(DataOnly);
        Assert.Contains("missing dependency glimmerfx ^0.1", Assert.Throws<ModLoadException>(() => kiln.Step()).Message);
    }
}
