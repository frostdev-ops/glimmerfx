// SPDX-License-Identifier: MIT
using System.Text.Json;
using Kiln;

namespace GlimmerFX;

/// <summary>What to play: the look that holds for all of it, and its groups that come one after the other.</summary>
internal sealed record FxPlan(FxLook Own, FxStep[][] Groups);

/// <summary>The effects and sequences by name, and everything that is asked about them.</summary>
internal static class Catalog
{
    internal const int MostSteps = 64;
    internal static readonly string[] Wheres = ["cast", "bolt", "hit", "blast", "wave", "beam", "cone", "aura", "ground", "cloud", "hole", "column", "sky", "orb"];
    private static readonly string[] Classes = ["small", "strong", "event"];

    private static readonly Lock Gate = new();
    private static readonly Dictionary<string, FxInfo> Known = new(StringComparer.Ordinal);
    private static readonly Dictionary<string, string> Raw = new(StringComparer.Ordinal);      // what fx.json says, for the contract

    static Catalog()
    {
        // fx.json: the list, made by tools/catalog.py from the effects themselves
        using var stream = typeof(Fx).Assembly.GetManifestResourceStream("fx.json") ?? throw new InvalidOperationException("fx.json is missing from the build");
        using var doc = JsonDocument.Parse(stream);
        foreach (var e in doc.RootElement.GetProperty("effects").EnumerateObject())
        {
            var v = e.Value;
            Raw[e.Name] = v.GetRawText();
            Known[e.Name] = Common(new FxInfo(e.Name) { Metres = Number(v, "metres") ?? 1, Seconds = Number(v, "seconds") ?? 0, Up = Number(v, "up"), Pitch = Number(v, "pitch") ?? 0 }, v) with
            {
                Fade = Number(v, "fade") ?? 0,
                Line = v.TryGetProperty("line", out var line) && line.ValueKind == JsonValueKind.True,
                Fire = v.TryGetProperty("fire", out var fire) && fire.ValueKind == JsonValueKind.True,
                Ranges = Ranges(v),
            };
        }
        if (!doc.RootElement.TryGetProperty("sequences", out var sequences)) return;
        foreach (var e in sequences.EnumerateObject())
        {
            var wrong = new List<string>();
            Raw[e.Name] = e.Value.GetRawText();
            if (Sequence(e.Name, Texts(e.Value, "steps"), wrong) is { } info && wrong.Count == 0) Known[e.Name] = Common(info, e.Value);
            Fx.Say(wrong);
        }

        static FxInfo Common(FxInfo info, JsonElement v) => info with
        {
            About = Text(v, "about") ?? info.About, Class = Text(v, "class") ?? info.Class, Where = Text(v, "where") ?? info.Where, Tags = v.TryGetProperty("tags", out _) ? Texts(v, "tags") : info.Tags,
        };
        static string? Text(JsonElement v, string name) => v.TryGetProperty(name, out var t) && t.ValueKind == JsonValueKind.String ? t.GetString() : null;
        static float? Number(JsonElement v, string name) => v.TryGetProperty(name, out var n) && n.ValueKind == JsonValueKind.Number ? n.GetSingle() : null;
        static string[] Texts(JsonElement v, string name) => v.TryGetProperty(name, out var l) && l.ValueKind == JsonValueKind.Array ? [.. l.EnumerateArray().Select(t => t.GetString() ?? "")] : [];

        // [0.5, 2], {"only": [1, 2, 3]} or {"no": "why"}
        static Dictionary<string, FxRange> Ranges(JsonElement v)
        {
            var ranges = new Dictionary<string, FxRange>(StringComparer.Ordinal);
            if (!v.TryGetProperty("adjust", out var adjust) || adjust.ValueKind != JsonValueKind.Object) return ranges;
            foreach (var a in adjust.EnumerateObject())
                if (a.Value.ValueKind == JsonValueKind.Array && a.Value.GetArrayLength() == 2) ranges[a.Name] = new(a.Value[0].GetSingle(), a.Value[1].GetSingle(), [], null);
                else if (a.Value.ValueKind == JsonValueKind.Object && a.Value.TryGetProperty("only", out var only) && only.GetArrayLength() > 0)
                {
                    float[] values = [.. only.EnumerateArray().Select(n => n.GetSingle())];
                    ranges[a.Name] = new(values.Min(), values.Max(), values, null);
                }
                else if (a.Value.ValueKind == JsonValueKind.Object && Text(a.Value, "no") is { } why) ranges[a.Name] = new(1, 1, [], why);
            return ranges;
        }
    }

    internal static IReadOnlyList<FxInfo> All { get { lock (Gate) return [.. Known.Values.OrderBy(i => i.Name, StringComparer.Ordinal)]; } }

    internal static FxInfo? Info(string name) { lock (Gate) return Known.GetValueOrDefault(name.StartsWith(Fx.ModId + ":", StringComparison.Ordinal) ? name[(Fx.ModId.Length + 1)..] : name); }

    internal static string NoSuch(string name)
    {
        var parts = name.ToLowerInvariant().Split('-', ':', ' ');
        var close = Words.Close(name, All.Select(i => i.Name), int.MaxValue).OrderByDescending(n => n.Split('-', ':').Intersect(parts).Count()).Take(5);
        return $"there is no effect \"{name}\"; close to it: {string.Join(", ", close)}";
    }

    // ---- what a text means ----

    internal static FxPlan Plan(string text, List<string> wrong)
    {
        var groups = Words.Text(text, wrong);
        if (groups.Length == 0) return new(new(), []);
        var own = new FxLook();
        // The words of the only effect before the first ">" hold for the whole text, so that a later Set of the same word changes it. Its times
        // are its own when something comes after it.
        if (groups[0] is [var only])
        {
            var times = groups.Length > 1 ? new FxLook { Delay = only.Look.Delay, Lifetime = only.Look.Lifetime, FadeIn = only.Look.FadeIn, FadeOut = only.Look.FadeOut } : new();
            own = groups.Length > 1 ? only.Look with { Delay = null, Lifetime = null, FadeIn = null, FadeOut = null } : only.Look;
            groups[0] = [only with { Look = times }];
        }
        FxStep[][] flat = [.. groups.SelectMany(g => Expand(g, wrong))];
        if (flat.Sum(g => g.Length) > MostSteps)
        {
            wrong.Add($"{flat.Sum(g => g.Length)} effects in one play; {MostSteps} is the most");
            return new(own, []);
        }
        for (var i = 0; i + 1 < flat.Length; i++)
            if (own.Lifetime is null && flat[i].FirstOrDefault(s => Endless(s)) is { } endless)
                wrong.Add($"\"{endless.Name}\" runs until it is stopped, so nothing can come after it; say how long: for=2000");
        return new(own, flat);
    }

    /// <summary>It goes from one end to the other, or stands somewhere on the way.</summary>
    internal static bool Crosses(FxStep s) => s.Fly is not null || s.Along > 0 || Info(s.Name) is { Line: true };

    internal static bool Endless(FxStep s) => s.Look.Lifetime is null && s.Fly is null && Info(s.Name) is { Loops: true };

    private static IEnumerable<FxStep[]> Expand(FxStep[] group, List<string> wrong)
    {
        if (group is [var one] && Info(one.Name)?.Groups is { } whole)
            return whole.Select((g, i) => g.Select(s => s.In(i == 0 ? one : one with { Look = one.Look with { Delay = null } })).ToArray());
        var steps = new List<FxStep>();
        foreach (var step in group)
        {
            if (Info(step.Name) is not { } info) wrong.Add(NoSuch(step.Name));
            if (Info(step.Name)?.Groups is not { } inner) { steps.Add(step); continue; }
            if (inner.Length > 1) wrong.Add($"\"{step.Name}\" has parts that come one after the other, so nothing can play beside it");
            steps.AddRange(inner[0].Select(s => s.In(step)));
        }
        return [[.. steps]];
    }

    // ---- sequences ----

    private static FxInfo? Sequence(string name, IReadOnlyList<string> lines, List<string> wrong)
    {
        var plan = Plan(string.Join(';', lines), wrong);
        if (wrong.Count > 0 || plan.Groups.Length == 0) return null;
        var all = new FxStep("") { Look = plan.Own };
        FxStep[][] groups = [.. plan.Groups.Select(g => g.Select(s => s.In(all).Named()).ToArray())];
        float metres = 0, seconds = 0;
        bool endless = false, line = false;
        var tags = new List<string>();
        foreach (var group in groups)
        {
            var longest = 0f;
            foreach (var step in group)
            {
                if (Info(step.Name) is not { } info) continue;
                metres = Math.Max(metres, info.Metres * (step.Look.Size ?? 1));
                line |= Crosses(step);
                endless |= Endless(step);
                tags.AddRange(info.Tags.Except(tags));
                longest = Math.Max(longest, (float)((step.Look.Delay ?? default).TotalSeconds + (step.Fly is { } fly ? 10 / fly : Show.Length(info, step.Look))));
            }
            seconds += longest;
        }
        return new FxInfo(name) { About = $"{groups.Sum(g => g.Length)} effects as one", Metres = metres, Seconds = endless ? 0 : seconds, Line = line, Tags = tags, Steps = [.. lines], Groups = groups };
    }

    internal static bool Add(string? owner, string name, IReadOnlyList<string> lines, List<string> wrong)
    {
        if (name.IndexOf(':') < 1 || name.StartsWith(Fx.ModId + ":", StringComparison.Ordinal) || name.Any(c => char.IsWhiteSpace(c) || c is ';' or '>' or '='))
        {
            wrong.Add($"\"{name}\" cannot be the name of a sequence: write your mod's id, a colon and a word: \"{owner ?? "my-mod"}:{name.Split(':')[^1].Split(' ')[0]}\"");
            return false;
        }
        var problems = new List<string>();
        var info = Sequence(name, lines, problems);
        wrong.AddRange(problems.Select(p => $"\"{name}\" is not added: {p}"));
        if (info is null) return false;
        if (Info(name)?.Owner is { } other && other != owner && Fx.Stage.Loaded(other))
        {
            wrong.Add($"\"{name}\" is not added: \"{other}\" has one of that name");
            return false;
        }
        lock (Gate)
        {
            Known[name] = info with { Owner = owner };
            Raw.Remove(name);
        }
        return true;
    }

    /// <summary>The sequences of a mod that is gone.</summary>
    internal static void Forget(Func<string, bool> loaded)
    {
        lock (Gate)
            foreach (var gone in Known.Values.Where(i => i.Owner is { } owner && !loaded(owner)).ToArray()) Known.Remove(gone.Name);
    }

    // ---- by meaning ----

    internal static IReadOnlyList<FxInfo> Find(string? where, string? tag, string? ofClass, List<string> wrong)
    {
        var all = All;
        if (!string.IsNullOrEmpty(where) && !Wheres.Contains(where, StringComparer.OrdinalIgnoreCase)) wrong.Add($"no effect is for \"{where}\"; there are {string.Join(", ", Words.Close(where, Wheres, Wheres.Length))}");
        if (!string.IsNullOrEmpty(ofClass) && !Classes.Contains(ofClass, StringComparer.OrdinalIgnoreCase)) wrong.Add($"there is no class \"{ofClass}\"; there are {string.Join(", ", Classes)}");
        if (!string.IsNullOrEmpty(tag) && !all.Any(i => Tag(i) >= 0) && FxTint.Read(tag) is null) wrong.Add($"no effect has the tag \"{tag}\"; there are {string.Join(", ", Words.Close(tag, all.SelectMany(i => i.Tags).Distinct(), 40))}");
        return [.. all.Where(i => (string.IsNullOrEmpty(where) || i.Where.Equals(where, StringComparison.OrdinalIgnoreCase)) && (string.IsNullOrEmpty(tag) || Tag(i) >= 0) && (string.IsNullOrEmpty(ofClass) || i.Class.Equals(ofClass, StringComparison.OrdinalIgnoreCase)))
            .OrderBy(i => i.Owner is null ? 0 : 1)                                                                  // the library's own first
            .ThenBy(i => !string.IsNullOrEmpty(tag) && i.Name.Split('-').Contains(tag, StringComparer.OrdinalIgnoreCase) ? 0 : 1)      // hit-frost before hit-chill
            .ThenBy(i => string.IsNullOrEmpty(tag) ? 0 : Tag(i))
            .ThenBy(i => Array.IndexOf(Classes, i.Class))
            .ThenBy(i => i.Name, StringComparer.Ordinal)];

        int Tag(FxInfo i) { for (var n = 0; n < i.Tags.Count; n++) if (i.Tags[n].Equals(tag, StringComparison.OrdinalIgnoreCase)) return n; return -1; }
    }

    internal static string Pick(string where, string? tag, string? ofClass, List<string> wrong)
    {
        var fit = Find(where, tag, ofClass, wrong);
        if (fit.Count == 0) fit = Find(where, tag, null, []);
        // none of that element: a plain one in its colour. Light and arcane shapes are the ones that say nothing else.
        if (fit.Count == 0) fit = [.. Find(where, null, null, []).OrderBy(i => i.Tags.Contains("light") ? 0 : i.Tags.Contains("arcane") ? 1 : 2)];
        if (fit.Count == 0) return "";
        var best = fit[0];
        var own = best.Fire && tag != null && best.Tags.Contains(tag, StringComparer.OrdinalIgnoreCase) || best.Ranges.TryGetValue("tint", out var range) && range.Why != null;
        return string.IsNullOrEmpty(tag) || own || !FxTint.All.ContainsKey(tag) ? best.Name : $"{best.Name} tint={tag.ToLowerInvariant()}";
    }

    /// <summary>What fx.json says about it, or the same for a sequence that was added; empty for a name that is not there.</summary>
    internal static string Json(string name)
    {
        if (Info(name) is not { } info) return "";
        lock (Gate) if (Raw.TryGetValue(info.Name, out var raw)) return raw;
        return new System.Text.Json.Nodes.JsonObject
        {
            ["about"] = info.About, ["class"] = info.Class, ["metres"] = info.Metres, ["seconds"] = info.Seconds,
            ["tags"] = new System.Text.Json.Nodes.JsonArray([.. info.Tags.Select(t => (System.Text.Json.Nodes.JsonNode)t)]),
            ["steps"] = new System.Text.Json.Nodes.JsonArray([.. info.Steps.Select(t => (System.Text.Json.Nodes.JsonNode)t)]),
        }.ToJsonString();
    }
}
