// SPDX-License-Identifier: MIT
// Every code sample in README.md, CHANGELOG.md and docs/ is compiled or read here, and the example mods are run.
//
// A fenced block says what it is in its first line:
//   csharp                   statements, compiled against the library and run (or a whole file with a class: compiled)
//   csharp contract          a whole file that uses the library through its contract: compiled
//   csharp file=<path>       the whole of that file
//   csharp from=<path>       lines that stand in that file, one after the other
//   jsonc / jsonc file=      a block file: Kiln reads it, with the library loaded
//   json file=<path>         the whole of that file
//   json glimmer             a file for Fx.AddFile: the library reads it
//   xml                      lines of a project file
//   fx                       one effect text a line
//   chat                     one command a line, as typed in the game
//   text files               one path of this repository a line
// Anything else fails: a sample that cannot be tested does not go in.
using System.Numerics;
using System.Reflection;
using System.Runtime.CompilerServices;
using System.Runtime.Loader;
using System.Text.Json;
using System.Text.RegularExpressions;
using System.Xml.Linq;
using GlimmerFX;
using Kiln;
using Kiln.TestKit;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Xunit;

namespace GlimmerFX.Tests;

/// <summary>The fenced blocks of the guide, and the files they speak of.</summary>
internal static partial class Guide
{
    internal sealed record Sample(string Doc, int Line, string Language, string[] Words, string Code)
    {
        internal string? After(string key) => Words.FirstOrDefault(w => w.StartsWith(key + "=", StringComparison.Ordinal))?[(key.Length + 1)..];
        internal bool Is(string word) => Words.Contains(word);
        public override string ToString() => $"{Doc}:{Line}";
    }

    internal static string Root { get; } = Path.GetFullPath(Path.Combine(Path.GetDirectoryName(Source())!, ".."));
    private static string Source([CallerFilePath] string path = "") => path;

    internal static string Read(string path) => File.ReadAllText(Path.Combine(Root, path)).Replace("\r\n", "\n");

    internal static IReadOnlyList<string> Docs { get; } =
    [
        "README.md", "CHANGELOG.md",
        .. Directory.GetFiles(Path.Combine(Root, "docs"), "*.md", SearchOption.AllDirectories).Select(f => Path.GetRelativePath(Root, f).Replace('\\', '/')).Order(StringComparer.Ordinal),
    ];

    internal static IReadOnlyList<Sample> Samples { get; } = [.. Docs.SelectMany(Blocks)];

    private static IEnumerable<Sample> Blocks(string doc)
    {
        var lines = Read(doc).Split('\n');
        for (var i = 0; i < lines.Length; i++)
        {
            var open = lines[i].TrimStart();
            if (!open.StartsWith("```", StringComparison.Ordinal)) continue;
            var (indent, start) = (lines[i].Length - open.Length, i + 1);
            var head = open[3..].Split(' ', StringSplitOptions.RemoveEmptyEntries);
            var code = new List<string>();
            while (++i < lines.Length && !lines[i].TrimStart().StartsWith("```", StringComparison.Ordinal)) code.Add(lines[i].Length > indent ? lines[i][indent..] : "");
            yield return new(doc, start, head.FirstOrDefault() ?? "", [.. head.Skip(1)], string.Join('\n', code));
        }
    }

    /// <summary>A doc without its code: the fenced blocks and what stands between backticks.</summary>
    internal static string Prose(string doc) => Inline().Replace(Fenced().Replace(Read(doc), ""), "`…`");

    [GeneratedRegex(@"^[ \t]*```.*?^[ \t]*```[ \t]*$", RegexOptions.Multiline | RegexOptions.Singleline)]
    private static partial Regex Fenced();
    [GeneratedRegex("`[^`\n]*`")]
    private static partial Regex Inline();
}

/// <summary>Compiles C# the way a mod's project would: the same implicit usings, the library and Kiln's assemblies.</summary>
internal static class Compiler
{
    private const string Implicit = "global using System; global using System.IO; global using System.Linq; global using System.Collections.Generic; global using System.Net.Http; global using System.Threading; global using System.Threading.Tasks;";

    private static readonly IReadOnlyList<MetadataReference> References = Refs();

    private static List<MetadataReference> Refs()
    {
        var files = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        var platform = ((string?)AppContext.GetData("TRUSTED_PLATFORM_ASSEMBLIES") ?? "").Split(Path.PathSeparator, StringSplitOptions.RemoveEmptyEntries);
        foreach (var file in platform.Concat(Directory.GetFiles(AppContext.BaseDirectory, "*.dll")))
        {
            try { System.Reflection.AssemblyName.GetAssemblyName(file); }
            catch (BadImageFormatException) { continue; }
            files.TryAdd(Path.GetFileName(file), file);
        }
        return [.. files.Values.Select(f => (MetadataReference)MetadataReference.CreateFromFile(f))];
    }

    /// <summary>The assembly, or what is wrong with it.</summary>
    internal static (byte[]? Assembly, string Wrong) Build(string source, string name)
    {
        var options = new CSharpParseOptions(LanguageVersion.Latest);
        var compilation = CSharpCompilation.Create(name,
            [CSharpSyntaxTree.ParseText(Implicit, options), CSharpSyntaxTree.ParseText(source, options)], References,
            new CSharpCompilationOptions(OutputKind.DynamicallyLinkedLibrary, nullableContextOptions: NullableContextOptions.Enable));
        using var made = new MemoryStream();
        var result = compilation.Emit(made);
        var wrong = string.Join('\n', result.Diagnostics.Where(d => d.Severity >= DiagnosticSeverity.Warning && d.Id is not ("CS1701" or "CS1702"))
            .Select(d => $"{d.Id} line {d.Location.GetLineSpan().StartLinePosition.Line + 1}: {d.GetMessage(System.Globalization.CultureInfo.InvariantCulture)}"));
        return (result.Success ? made.ToArray() : null, wrong);
    }
}

/// <summary>The guide against the library, run in the test's own game.</summary>
[Collection("library")]
public sealed partial class DocsTests : WithNotebook
{
    private static readonly string[] Languages = ["csharp", "jsonc", "json", "xml", "fx", "chat", "text"];

    /// <summary>The names a sample may use without saying where they come from.</summary>
    private const string Parameters = "WorldPosition at, WorldPosition from, WorldPosition to, Vector3 normal, EntityId player, EntityId caster, EntityId target, EntityId healer, EntityId friend";

    private readonly List<string> _wrong = [];

    private void Tell() => Assert.True(_wrong.Count == 0, string.Join('\n', _wrong));

    [Fact]
    public void Every_block_says_what_it_is()
    {
        Assert.NotEmpty(Guide.Samples);
        foreach (var s in Guide.Samples.Where(s => !Languages.Contains(s.Language) || s.Language == "text" && !s.Is("files") || s.Language == "json" && !s.Is("glimmer") && s.After("file") is null && s.After("from") is null))
            _wrong.Add($"{s}: a block of \"{s.Language}\" is not tested");
        Tell();
    }

    [Fact]
    public void Samples_that_are_files_are_the_files()
    {
        foreach (var s in Guide.Samples)
        {
            if (s.After("file") is { } whole && !Same(Guide.Read(whole), s.Code)) _wrong.Add($"{s}: is not {whole}");
            if (s.After("from") is { } part && !Lines(Guide.Read(part)).Contains(Lines(s.Code), StringComparison.Ordinal)) _wrong.Add($"{s}: these lines are not in {part}");
        }
        foreach (var s in Guide.Samples.Where(s => s.Language == "text"))
            foreach (var line in s.Code.Split('\n', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries))
                if (line.Split(' ')[0] is var path && !File.Exists(Path.Combine(Guide.Root, path)) && !Directory.Exists(Path.Combine(Guide.Root, path))) _wrong.Add($"{s}: there is no {path}");
        Tell();

        static bool Same(string file, string sample) => Lines(file) == Lines(sample);
        static string Lines(string text) => "\n" + string.Join('\n', text.Split('\n').Select(l => l.Trim()).Where(l => l.Length > 0 && !l.Contains("SPDX-License-Identifier", StringComparison.Ordinal))) + "\n";
    }

    [Fact]
    public void Csharp_compiles_and_statements_run()
    {
        var (run, drawn) = (0, 0);
        foreach (var s in Guide.Samples.Where(s => s.Language == "csharp" && s.After("from") is null))
        {
            var whole = s.Code.Contains("class ", StringComparison.Ordinal);
            var source = whole ? s.Code : $$"""
                using System.Numerics;
                using GlimmerFX;
                using Kiln;
                public static class DocSnippet
                {
                    public static void Run({{Parameters}})
                    {
                {{s.Code}}
                    }
                }
                """;
            // the library's contract types are its own; a mod makes the same ones from glimmerfx.contract.json
            var (made, wrong) = Compiler.Build(source, s.Is("contract") ? "GlimmerFX.Tests" : $"Doc{++run}");
            if (wrong.Length > 0) { _wrong.Add($"{s}:\n{wrong}\n{(whole ? "" : "(line 8 of the message is line 1 of the sample)")}"); continue; }
            if (whole) continue;

            Fx.Reset();
            (Fx.Stage, Fx.Wire, Fx.Warn) = (Game, Game, Said.Add);
            var before = (Game.Lines.Count, Said.Count);
            try
            {
                System.Reflection.Assembly.Load(made!).GetType("DocSnippet")!.GetMethod("Run")!
                    .Invoke(null, [Here, Here, Here with { Z = Here.Z + 8 }, Vector3.UnitY, Ann, Ann, Ben, Ann, Ben]);
                Game.Until(Game.Now + 4);
            }
            catch (Exception e) { _wrong.Add($"{s}: {(e.InnerException ?? e).Message}"); continue; }
            foreach (var said in Said.Skip(before.Item2)) _wrong.Add($"{s}: the library says: {said}");
            foreach (var line in Game.Lines.Skip(before.Item1).Where(l => l.What is "at" or "on")) { InRange(s, line); drawn++; }
        }
        if (drawn == 0) _wrong.Add("no sample drew anything, so the limits were not checked");
        Tell();
    }

    private void InRange(Guide.Sample s, Notebook.Line line)
    {
        if (Fx.All.FirstOrDefault(i => i.Steps.Count == 0 && line.Vfx == VfxId.Named("glimmerfx", i.Name)) is not { } info) return;
        foreach (var (word, range) in info.Ranges)
        {
            if (word == "count" && info.Loops || line.Values is not { } values || !values.TryGet(word, out float value)) continue;
            Check(s, info.Name, word, value, range);
        }
    }

    // The limits are the catalog's own, so a sample stays right when they move, or fails when they close in on it.
    private void Check(Guide.Sample s, string name, string word, float value, FxRange range)
    {
        if (value == 1) return;
        var good = range.Why is null && (range.Only.Count > 0 ? range.Only.Contains(value) : value >= range.From - 0.001f && value <= range.To + 0.001f);
        if (!good) _wrong.Add($"{s}: {name} {word}={value} does not look right: {range}");
    }

    private void EffectText(Guide.Sample s, string text)
    {
        if (Fx.Check(text) is { } wrong) { _wrong.Add($"{s}: {wrong}"); return; }
        foreach (var step in Words.Text(text, []).SelectMany(g => g))
        {
            if (Fx.Info(step.Name) is not { } info) continue;
            foreach (var (word, value) in new[] { ("size", step.Look.Size), ("speed", step.Look.Speed), ("brightness", step.Look.Brightness), ("count", step.Look.Count) })
                if (value is { } v && info.Ranges.TryGetValue(word, out var range)) Check(s, info.Name, word, v, range);
        }
    }

    [Fact]
    public void Effect_texts_are_read()
    {
        using var kiln = Library();
        foreach (var s in Guide.Samples.Where(s => s.Language == "fx"))
            foreach (var line in s.Code.Split('\n', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries))
                EffectText(s, line);
        Tell();
    }

    [Fact]
    public void Commands_in_the_guide_work()
    {
        using var kiln = Library();
        Fx.Reset();
        (Fx.Stage, Fx.Wire, Fx.Warn) = (Game, Game, Said.Add);
        foreach (var s in Guide.Samples.Where(s => s.Language == "chat"))
        {
            var one = new FxTry(Ann, _ => (Here, Quaternion.Identity));
            foreach (var line in s.Code.Split('\n', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries))
            {
                var words = line.Split(' ', 2);
                if (words[0] == "/fx")
                {
                    if (one.Do(words.Length > 1 ? words[1] : "", _ => { }) is { } wrong) _wrong.Add($"{s}: {line}: {wrong}");
                    Game.Until(Game.Now + 0.1);
                }
                else if (words[0] is not ("/boom" or "/wisp" or "/firework")) _wrong.Add($"{s}: {line}: no command of the library or of an example");
            }
            one.End();
        }
        foreach (var said in Said) _wrong.Add("the library says: " + said);
        Tell();
    }

    [Fact]
    public void Project_lines_and_manifests_ask_for_this_library()
    {
        var version = JsonDocument.Parse(Guide.Read("mod/kiln.mod.json"), new() { CommentHandling = JsonCommentHandling.Skip }).RootElement.GetProperty("version").GetString()!.Split('.');
        foreach (var s in Guide.Samples.Where(s => s.Language == "xml"))
            foreach (var wanted in XElement.Parse($"<x>{s.Code}</x>").Descendants("KilnDependency"))
                if ((string?)wanted.Attribute("Include") == "glimmerfx") Admits(s.ToString(), (string?)wanted.Attribute("Version"));
        foreach (var folder in Directory.GetDirectories(Path.Combine(Guide.Root, "examples")))
        {
            var manifest = Path.Combine(folder, "kiln.mod.json");
            if (!File.Exists(manifest)) continue;
            var root = JsonDocument.Parse(File.ReadAllText(manifest), new() { CommentHandling = JsonCommentHandling.Skip }).RootElement;
            if (root.TryGetProperty("dependencies", out var needs) && needs.TryGetProperty("glimmerfx", out var range)) Admits(Path.GetRelativePath(Guide.Root, manifest), range.GetString());
        }
        Tell();

        void Admits(string where, string? range)
        {
            if (range != $"^{version[0]}.{version[1]}") _wrong.Add($"{where}: asks for glimmerfx {range}, the library is {string.Join('.', version)}");
        }
    }

    /// <summary>A block file has to say the count of a slowed loop itself, so the guide names the loops that need none.</summary>
    [Fact]
    public void The_loops_that_keep_their_count_are_named()
    {
        var line = Guide.Read("docs/adjust.md").Split('\n').Single(l => l.Contains("leave `count` alone"));
        Assert.Equal(Show.Steady.Order(StringComparer.Ordinal), EffectName().Matches(line).Select(m => m.Value).Order(StringComparer.Ordinal));
    }

    /// <summary>Each effect takes one of the game's places for effects, and these docs say how many.</summary>
    [Fact]
    public void The_number_of_effects_is_the_catalogs()
    {
        using var kiln = Library();
        var effects = Fx.All.Count(i => i.Steps.Count == 0 && i.Owner is null);
        Assert.Contains($"The library takes {effects} of them.", Guide.Read("docs/players.md"));
        Assert.Contains($"- {effects} effects for the places", Guide.Read("CHANGELOG.md"));
    }

    [Fact]
    public void What_burns_is_named()
    {
        using var kiln = Library();
        var text = Guide.Read("docs/adjust.md");
        var line = text.Split('\n').Single(l => l.StartsWith("What burns"));
        Assert.Equal(Fx.All.Where(i => i.Fire).Select(i => i.Name), EffectName().Matches(line).Select(m => m.Value));
        Assert.Contains($"\"#{FxTint.Fire.R:x2}{FxTint.Fire.G:x2}{FxTint.Fire.B:x2}\"", text);
    }

    [Fact]
    public void Names_links_and_plain_words()
    {
        using var kiln = Library();
        var effects = Fx.All.Select(i => i.Name).ToHashSet();
        foreach (var doc in Guide.Docs)
        {
            var text = Guide.Read(doc);
            foreach (Match m in EffectName().Matches(Link().Replace(text, "]()")))
                if (!effects.Contains(m.Value)) _wrong.Add($"{doc}: there is no effect {m.Value}");
            foreach (Match m in TintWord().Matches(text))
                if (m.Groups[1].Value is var tint && tint != "#rrggbb" && FxTint.Read(tint) is null) _wrong.Add($"{doc}: there is no tint {tint}");
            foreach (Match m in Link().Matches(text))
            {
                var parts = m.Groups[1].Value.Split('#', 2);
                if (parts[0].Contains(':')) continue;
                var target = parts[0].Length == 0 ? doc : Path.GetRelativePath(Guide.Root, Path.GetFullPath(Path.Combine(Guide.Root, Path.GetDirectoryName(doc)!, parts[0])));
                if (!File.Exists(Path.Combine(Guide.Root, target)) && !Directory.Exists(Path.Combine(Guide.Root, target))) _wrong.Add($"{doc}: nothing at {m.Groups[1].Value}");
                else if (parts.Length == 2 && !Guide.Read(target).Split('\n').Where(l => l.StartsWith('#')).Any(l => Anchor(l) == parts[1])) _wrong.Add($"{doc}: no heading {m.Groups[1].Value}");
            }
            var prose = Guide.Prose(doc).Replace("![", "[");
            if (prose.Contains('\u2014') || prose.Contains('!')) _wrong.Add($"{doc}: plain words: no long dash and no exclamation mark");
        }
        Tell();

        static string Anchor(string heading) => new(heading.TrimStart('#').Trim().ToLowerInvariant().Where(c => char.IsLetterOrDigit(c) || c is ' ' or '-').Select(c => c == ' ' ? '-' : c).ToArray());
    }

    [Fact]
    public void Glimmer_files_are_read_by_the_library()
    {
        var samples = Guide.Samples.Where(s => s.Language == "json" && s.Is("glimmer")).ToArray();
        Assert.NotEmpty(samples);
        (Game.Caller, _) = ("my-mod", Game.Mods.Add("my-mod"));
        foreach (var s in samples)
        {
            Game.Files["my-mod/glimmer/sample.json"] = s.Code;
            if (!Fx.AddFile("glimmer/sample.json")) _wrong.Add($"{s}: {string.Join('\n', Said)}");
        }
        Tell();
    }

    // ---- block files, with Kiln's own reader ----

    // Kiln compiles the block files of a mod once in a process, so every sample is a mod of its own.
    private static int _mods;

    private static KilnHarness Library()
    {
        var kiln = new KilnHarness(new() { Side = HarnessSide.DedicatedServer });
        kiln.Load<GlimmerFXMod>();
        kiln.Step();
        return kiln;
    }

    private static List<string> BlockErrors(IEnumerable<string> files)
    {
        using var kiln = Library();
        var users = files.Select(text =>
        {
            var id = $"guide-sample-{Interlocked.Increment(ref _mods)}";
            var folder = Directory.CreateTempSubdirectory(id).FullName;
            Directory.CreateDirectory(Path.Combine(folder, "blocks"));
            File.WriteAllText(Path.Combine(folder, "kiln.mod.json"), $$"""{ "id": "{{id}}", "name": "{{id}}", "version": "0.1.0", "apiVersion": "0.2", "side": "both", "clients": "mod", "dependencies": { "glimmerfx": "^0.2" } }""");
            File.WriteAllText(Path.Combine(folder, "blocks", "sample.json"), text);
            if (text.Contains("\"texture\"", StringComparison.Ordinal))     // a sample that makes its own effect takes pictures and shaders along
                foreach (var part in (string[])["vfx", "shaders/build"])
                {
                    Directory.CreateDirectory(Path.Combine(folder, part));
                    foreach (var file in Directory.GetFiles(Path.Combine(AppContext.BaseDirectory, "library", part)))
                        File.Copy(file, Path.Combine(folder, part, Path.GetFileName(file)));
                }
            return kiln.LoadFolder(folder);
        }).ToArray();
        return Read(kiln, users);
    }

    private static List<string> Read(KilnHarness kiln, params ModHandle[] users)
    {
        kiln.Step(3);
        foreach (var user in users) kiln.As(user, () => Blocks.Find("anything"));      // without the game nothing asks for the files by itself
        kiln.Step(2);
        var report = kiln.Run(Blocks.Report);
        // What needs the game's own data cannot be made here. Kiln has read the file and looked up our names before it says so.
        return [.. users.Select(u => report.TryGetValue(u.Id, out var r) ? string.Join('\n', r.Errors.Where(e => !e.Contains("is not available", StringComparison.Ordinal))) : "Kiln did not read the file")];
    }

    [Fact]
    public void Block_files_are_read_by_Kiln()
    {
        var samples = Guide.Samples.Where(s => s.Language == "jsonc").ToArray();
        // the last two are wrong on purpose: without them a check that sees nothing would pass
        var errors = BlockErrors([.. samples.Select(s => s.Code),
            """{ "format": 1, "effects": { "a": { "vfx": { "name": "glimmerfx:hit-moon" } } } }""",
            """{ "format": 1, "effects": { "a": { "vfx": { "name": "glimmerfx:hit-star", "colour": "#ffffff" } } } }"""]);
        for (var i = 0; i < samples.Length; i++)
            if (errors[i].Length > 0) _wrong.Add($"{samples[i]}: {errors[i]}");
        if (!errors[^2].Contains("hit-moon", StringComparison.Ordinal)) _wrong.Add($"a wrong effect name is not seen: {errors[^2]}");
        if (!errors[^1].Contains("colour", StringComparison.Ordinal)) _wrong.Add($"a wrong field is not seen: {errors[^1]}");
        Tell();
    }

    // ---- the example mods ----

    /// <summary>The example with a picture, a keyframed layer and a motion of its own: Kiln reads its block, the library its file.</summary>
    [Fact]
    public void Moonblade_plays_what_it_brings()
    {
        var example = Path.Combine(Guide.Root, "examples", "moonblade");
        using (var kiln = Library())
        {
            var folder = Directory.CreateTempSubdirectory("moonblade").FullName;
            foreach (var part in (string[])["blocks", "vfx", "shaders/build"])
            {
                Directory.CreateDirectory(Path.Combine(folder, part));
                foreach (var file in Directory.GetFiles(Path.Combine(example, part)))
                    File.Copy(file, Path.Combine(folder, part, Path.GetFileName(file)));
            }
            File.WriteAllText(Path.Combine(folder, "kiln.mod.json"), """{ "id": "moonblade", "name": "Moonblade", "version": "0.1.0", "apiVersion": "0.2", "side": "both", "clients": "mod" }""");
            Assert.Equal("", Assert.Single(Read(kiln, kiln.LoadFolder(folder))));
        }

        Fx.Reset();
        (Fx.Stage, Fx.Wire, Fx.Warn) = (Game, Game, Said.Add);
        Game.Mods.Add("moonblade");
        Game.Files["moonblade/glimmer/moonblade.json"] = Guide.Read("examples/moonblade/glimmer/moonblade.json");
        Game.Caller = "moonblade";
        Assert.True(Fx.AddFile("glimmer/moonblade.json"), string.Join('\n', Said));
        Assert.NotNull(Fx.Play("moonblade:strike", Ann));
        Game.Until(2);
        var crescents = Game.Lines.Where(l => l.What is "at" or "on" && l.Vfx == VfxId.Named("moonblade", "crescent")).ToList();
        Assert.Equal(2, crescents.Count);
        Assert.Contains(Game.Lines, l => l.What == "move" && l.Handle.Equals(crescents[^1].Handle));      // the one with the motion is carried
        Assert.Single(Game.Of("hit-star"));
        Assert.Empty(Said);
    }

    // The harness loads every mod as a copy of its own, the library too, so the Fx of these tests is not the one the mods call. That copy gets
    // this test's notebook as its stage: it draws on this side, and one can see what was asked for.
    private Action<bool> _tick = null!;

    private (KilnHarness Kiln, ModHandle Mod, FakePlayer Player) Start<T>() where T : Mod, new()
    {
        var kiln = Library();
        try
        {
            var mod = kiln.Load<T>();
            kiln.Step();
            Assert.True(mod.IsLoaded, mod.Error ?? kiln.DumpLogs());
            var player = kiln.Players.Join("Ada", position: new(10, 20, 30));
            kiln.Step();
            Draw(kiln);
            Game.Mods.Add(mod.Id);      // the library forgets the sequences of a mod that is gone
            Game.People[player.Entity] = new(10, 20, 30);
            return (kiln, mod, player);
        }
        catch
        {
            kiln.Dispose();     // the next test waits for this harness to go
            throw;
        }
    }

    private void Draw(KilnHarness kiln)
    {
        const BindingFlags Inside = BindingFlags.Static | BindingFlags.NonPublic;
        var fx = kiln.Run(() => kiln.Mod("glimmerfx").Instance.GetType().Assembly.GetType("GlimmerFX.Fx")!);
        var stage = fx.GetField("Stage", Inside)!;
        // The proxy has to live where the library's copy lives: only there may it implement one of its interfaces.
        var there = AssemblyLoadContext.GetLoadContext(fx.Assembly)!.LoadFromAssemblyPath(typeof(Relay).Assembly.Location).GetType(typeof(Relay).FullName!)!;
        var relay = DispatchProxy.Create(stage.FieldType, there);
        there.GetField(nameof(Relay.Book))!.SetValue(relay, Game);
        stage.SetValue(null, relay);
        fx.GetField("Warn", Inside)!.SetValue(null, (Action<string>)Said.Add);
        _tick = fx.GetMethod("Tick", Inside)!.CreateDelegate<Action<bool>>();
    }

    private void Run(KilnHarness kiln, double seconds)
    {
        for (var t = 0.0; t < seconds; t += 0.05)
        {
            kiln.Step();
            Game.Now += 0.05;
            _tick(true);
            _tick(false);
        }
    }

    private static void Command(KilnHarness kiln, FakePlayer player, string command)
    {
        var said = kiln.RunCommand(player, command);
        Assert.True(said.Ok, $"/{command}: {said.Error}\n{kiln.DumpLogs()}");
    }

    [Fact]
    public void The_first_effect()
    {
        var (kiln, _, player) = Start<FirstEffect.FirstMod>();
        using var game = kiln;
        Command(kiln, player, "boom");
        Run(kiln, 0.2);
        var line = Assert.Single(Game.Lines);
        Assert.Equal(VfxId.Named("glimmerfx", "hit-star"), line.Vfx);
        Assert.Equal((FxTint.Frost, 1.5f), (Tint(line.Values), Value(line.Values, "size")));
        Assert.Empty(Said);
    }

    [Fact]
    public void The_wisp_follows_and_shows_the_health()
    {
        var (kiln, mod, player) = Start<HeartWisp.WispMod>();
        using var game = kiln;
        kiln.Combat.SetHealth(player.Entity, 100, 100);
        Command(kiln, player, "wisp");
        Run(kiln, 2);
        var lamp = Assert.Single(Game.Of("orb-lamp"));
        Assert.Equal(FxTint.Teal, Game.Lines.Last(l => l.What == "tint").Tint);

        Game.People[player.Entity] = new(40, 20, 30);
        Run(kiln, 1);
        var now = Game.Lines.Last(l => l.What == "move" && l.Handle.Equals(lamp.Handle)).At;
        Assert.True(Math.Abs(now.X - 40) < 2 && Math.Abs(now.Z - 30) < 2, $"the wisp comes along: {now}");

        kiln.Combat.SetHealth(player.Entity, 10, 100);
        Run(kiln, 3);
        Assert.Equal(FxTint.Red, Game.Lines.Last(l => l.What == "tint").Tint);

        Assert.DoesNotContain(Game.Lines, Ends);
        Command(kiln, player, "wisp");
        Run(kiln, 2);
        Assert.Contains(Game.Lines, Ends);      // it fades for a second and is then taken away
        Assert.True(mod.IsLoaded, kiln.DumpLogs());
        Assert.Empty(Said);

        bool Ends(Notebook.Line l) => l.What is "stop" or "cut" && l.Handle.Equals(lamp.Handle);
    }

    [Fact]
    public void The_fireworks_fly_and_burst()
    {
        var (kiln, _, player) = Start<Fireworks.FireworksMod>();
        using var game = kiln;
        Command(kiln, player, "firework red");
        Run(kiln, 2.5);
        var bolt = Assert.Single(Game.Of("bolt-comet"));
        var star = Assert.Single(Game.Of("hit-star"));
        Assert.Equal((FxTint.Red, FxTint.Red), (Tint(bolt.Values), Tint(star.Values)));
        Assert.True(star.At.Y > bolt.At.Y + 10, $"the star bursts high up: {bolt.At.Y} to {star.At.Y}");

        Command(kiln, player, "firework show");
        Run(kiln, 6);
        Assert.Equal(9, Game.Of("bolt-comet").Count());
        Assert.Empty(Said);
    }

    [GeneratedRegex(@"\b(?:cast|bolt|hit|blast|wave|beam|cone|aura|ground|cloud|hole|column|sky|orb)(?:-[a-z]+)+\b")]
    private static partial Regex EffectName();
    [GeneratedRegex(@"\btint=([#\w]+)")]
    private static partial Regex TintWord();
    [GeneratedRegex(@"\]\(([^)\s]+)\)")]
    private static partial Regex Link();
}

/// <summary>Passes what the library's copy asks of its stage on to the notebook, method by method.</summary>
public class Relay : DispatchProxy
{
    public object Book = null!;     // the notebook; as an object, because this class is loaded a second time

    protected override object? Invoke(MethodInfo? method, object?[]? args)
    {
        if (method!.Name == "Peers") return Array.CreateInstance(method.ReturnType.GetGenericArguments()[0], 0);
        var types = method.GetParameters().Select(p => p.ParameterType).ToArray();
        return Book.GetType().GetMethod(method.Name, types)!.Invoke(Book, args);
    }
}
