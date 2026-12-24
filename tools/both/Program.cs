// The library offers two ways at once: its DLL (exports) and its contract. One user mod for each, loaded together from packages.
using Kiln;
using Kiln.TestKit;

var packs = args[0]; var bad = 0;
void Check(bool ok, string what) { if (!ok) bad++; Console.WriteLine($"{(ok ? "PASS" : "FAIL")} {what}"); }
// an ordinary mod has no compiled contract, so the harness takes it as a folder
static string Unpack(string kiln) { var to = Directory.CreateTempSubdirectory("glimmerfx-both-").FullName; System.IO.Compression.ZipFile.ExtractToDirectory(kiln, to); return to; }
foreach (var side in new[] { HarnessSide.DedicatedServer, HarnessSide.HostingClient })
{
    using var kit = new KilnHarness(new() { CommunityLibraries = true, Side = side });
    var library = kit.LoadLibraryPackage(Path.Combine(packs, "glimmerfx-0.2.0.kiln"));
    var dll = kit.LoadFolder(Unpack(Path.Combine(packs, "glimmerfx-user-0.1.0.kiln")));
    var contract = kit.LoadLibraryPackage(Path.Combine(packs, "glimmerfx-contract-user-0.1.0.kiln"));
    kit.Step(3);
    foreach (var m in new[] { library, dll, contract }) Check(m.IsLoaded, $"{side}: {m.Id} loaded {m.Error}");
    var ann = kit.Players.Join("Ann", 76561198000000001, isAdmin: true, position: new WorldPosition(10, 20, 30));
    kit.Step(3);
    kit.WritePermissions("""{ "players": { "76561198000000001": { "nodes": ["*"] } } }""");
    foreach (var line in new[] { "spark", "bless", "throw", "aura", "aura", "cspark", "cbolt", "caura", "caura", "fx list frost", "fx hit-star tint=frost", "fx size=2", "fx stop" })
    {
        var r = kit.RunCommand(ann, line);
        kit.Step(2);
        Check(r.Ok, $"{side}: /{line} {r.Error}");
    }
    var said = string.Join('\n', kit.LogsOf("glimmerfx-contract-user"));
    foreach (var want in new[] { "spark: hit-frost tint=frost: play 1", "bolt: play 2", "aura: play 3", "aura 3: off" }) Check(said.Contains(want), $"{side}: contract user says \"{want}\"");
    foreach (var l in kit.LogsOf("glimmerfx").Concat(kit.LogsOf("glimmerfx-user")).Concat(kit.LogsOf("glimmerfx-contract-user"))) Console.WriteLine($"  {l}");
    kit.Unload(contract); kit.Unload(dll); kit.Unload(library);
}
Environment.Exit(bad);
