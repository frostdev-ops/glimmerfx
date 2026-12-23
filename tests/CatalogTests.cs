// SPDX-License-Identifier: MIT
using System.Text.Json;
using GlimmerFX;
using Kiln;
using Kiln.TestKit;
using Xunit;

namespace GlimmerFX.Tests;

[CollectionDefinition("catalog", DisableParallelization = true)]
public sealed class CatalogAlone;

/// <summary>
/// Block files, catalog and fx.json name the same effects and have the shape the library reads, and Kiln's own compiler takes every
/// block. Values are not compared: tools/catalog.py --check does that, and says when fx.json is older than the catalog.
/// </summary>
[Collection("catalog")]
public sealed class CatalogTests
{
    private static readonly string[] Factors = ["tint", "size", "speed", "brightness", "count"];
    private static readonly string[] Classes = ["small", "strong", "event"];
    private static readonly JsonDocumentOptions Jsonc = new() { CommentHandling = JsonCommentHandling.Skip };

    private static string Folder => Path.Combine(AppContext.BaseDirectory, "library");
    private static string[] Stems(string sub) => [.. Directory.GetFiles(Path.Combine(Folder, sub), "*.json").Select(f => Path.GetFileNameWithoutExtension(f)).Order(StringComparer.Ordinal)];

    private static JsonElement Read(string path)
    {
        using var doc = JsonDocument.Parse(File.ReadAllText(Path.Combine(Folder, path)), Jsonc);
        return doc.RootElement.Clone();
    }

    private static string[] Names(JsonElement map) => [.. map.EnumerateObject().Select(p => p.Name).Order(StringComparer.Ordinal)];

    [Fact]
    public void Blocks_catalog_and_list_name_the_same_effects()
    {
        var blocks = Stems("blocks");
        Assert.NotEmpty(blocks);
        Assert.Equal(blocks, Stems("catalog"));
        Assert.Equal(blocks, Names(Read("fx.json").GetProperty("effects")));
        Assert.Equal(blocks, Fx.All.Where(i => i.Steps.Count == 0 && !i.Name.Contains(':')).Select(i => i.Name));
    }

    [Fact]
    public void Published_names_are_still_there()
    {
        var there = Stems("blocks").Concat(Stems("sequences")).ToHashSet();
        foreach (var name in File.ReadAllLines(Path.Combine(AppContext.BaseDirectory, "names.txt"))) Assert.Contains(name, there);
    }

    [Fact]
    public void A_block_file_holds_the_one_effect_of_its_name_and_everything_it_uses_is_there()
    {
        var bad = new List<string>();
        foreach (var name in Stems("blocks"))
        {
            var vfx = Read($"blocks/{name}.json").GetProperty("vfx");
            if (!Names(vfx).SequenceEqual([name])) { bad.Add($"{name}: the file holds {string.Join(", ", Names(vfx))}"); continue; }
            var loops = false;
            foreach (var layer in vfx.GetProperty(name).GetProperty("particles").EnumerateArray())
            {
                loops |= layer.TryGetProperty("loop", out var loop) && loop.GetBoolean() || layer.TryGetProperty("rate", out _) && !layer.TryGetProperty("duration", out _);
                var files = new List<string>();
                if (layer.TryGetProperty("texture", out var t)) files.Add(t.ValueKind == JsonValueKind.String ? t.GetString()! : t.GetProperty("file").GetString()!);
                if (layer.TryGetProperty("shader", out var s)) files.Add(s.GetProperty("file").GetString()!);
                bad.AddRange(files.Where(f => !File.Exists(Path.Combine(Folder, f))).Select(f => $"{name}: {f} is not there"));
            }
            if (loops != (Read($"catalog/{name}.json").GetProperty("seconds").GetDouble() == 0)) bad.Add($"{name}: \"seconds\" is 0 exactly for what runs until stopped");
        }
        Assert.Empty(bad);
    }

    [Fact]
    public void A_catalog_entry_and_the_list_have_the_shape_the_library_reads()
    {
        foreach (var name in Stems("catalog"))
        {
            var e = Read($"catalog/{name}.json");
            Assert.False(string.IsNullOrWhiteSpace(e.GetProperty("about").GetString()), name);
            Assert.Contains(e.GetProperty("class").GetString(), Classes);
            Assert.Equal(name.Split('-')[0], e.GetProperty("where").GetString());
            Assert.NotEmpty(e.GetProperty("tags").EnumerateArray());
            Assert.True(e.GetProperty("metres").GetDouble() > 0, name);
            Assert.True(e.GetProperty("seconds").GetDouble() >= 0 && e.GetProperty("fade").GetDouble() >= 0, name);
            Assert.Equal(Factors.Order(StringComparer.Ordinal), Names(e.GetProperty("adjust")));
        }
        foreach (var effect in Read("fx.json").GetProperty("effects").EnumerateObject())
        {
            var v = effect.Value;
            Assert.False(string.IsNullOrWhiteSpace(v.GetProperty("about").GetString()), effect.Name);
            Assert.Contains(v.GetProperty("class").GetString(), Classes);
            Assert.True(v.GetProperty("metres").GetDouble() > 0 && v.GetProperty("seconds").GetDouble() >= 0, effect.Name);
            Assert.All(v.GetProperty("good").EnumerateArray(), g => Assert.Contains(g.GetString(), Factors));
        }
    }

    [Fact]
    public void A_sequence_names_effects_that_are_there()
    {
        var blocks = Stems("blocks");
        foreach (var name in Stems("sequences"))
        {
            var s = Read($"sequences/{name}.json");
            Assert.DoesNotContain(name, blocks);
            Assert.False(string.IsNullOrWhiteSpace(s.GetProperty("about").GetString()), name);
            Assert.Contains(s.GetProperty("class").GetString(), Classes);
            var steps = s.GetProperty("steps").EnumerateArray().ToArray();
            Assert.NotEmpty(steps);
            Assert.All(steps, step => Assert.Contains(step.GetString()!.Split(' ')[0], blocks));
        }
        // fx.json may not know the newest sequence yet, but what it lists has its file
        Assert.All(Names(Read("fx.json").GetProperty("sequences")), name => Assert.Contains(name, Stems("sequences")));
    }

    // One test with a mod id of its own: Kiln compiles the block files of a mod once in a process.
    [Fact]
    public void Kilns_own_compiler_takes_every_block()
    {
        var mod = Directory.CreateTempSubdirectory("glimmerfx-blocks-").FullName;
        try
        {
            File.WriteAllText(Path.Combine(mod, "kiln.mod.json"),
                """{"id":"glimmerfx-blocks","name":"Every block","version":"0.1.0","apiVersion":"0.2","side":"both","clients":"mod","dependencies":{"kiln":">=0.2.0-dev.33.28"}}""");
            foreach (var sub in (string[])["blocks", "vfx", "shaders/build"])
            {
                Directory.CreateDirectory(Path.Combine(mod, sub));
                foreach (var file in Directory.GetFiles(Path.Combine(Folder, sub))) File.Copy(file, Path.Combine(mod, sub, Path.GetFileName(file)));
            }
            using var kiln = new KilnHarness();
            var loaded = kiln.LoadFolder(mod);
            kiln.Step();
            Assert.True(loaded.IsLoaded, loaded.Error ?? kiln.DumpLogs());
            kiln.As(loaded, () => Blocks.Find("hit-star"));      // without the game nothing asks for the block files by itself
            kiln.Step(2);
            var report = kiln.Run(Blocks.Report)[loaded.Id];
            Assert.Empty(report.Errors);
            Assert.Equal(Stems("blocks").Length, report.Blocks.Count);
        }
        finally { Directory.Delete(mod, recursive: true); }
    }
}
