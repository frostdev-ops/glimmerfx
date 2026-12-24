// SPDX-License-Identifier: MIT
using System.Text.Json;
using System.Text.Json.Nodes;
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
    private static readonly Dictionary<string, (Motion Data, string? Owner, object? Load)> Motions = new(StringComparer.Ordinal);
    private static volatile bool _unstamped;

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

    /// <summary>Reads a text and finds everything it names.</summary>
    /// <param name="text">One play.</param>
    /// <param name="wrong">What is wrong with it goes in here.</param>
    /// <param name="owner">The mod that asks: <c>motion=swoop</c> without an id is one of its own.</param>
    internal static FxPlan Plan(string text, List<string> wrong, string? owner = null)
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
            // A motion with colours of its own takes the place of the effect's tint, so that one stays with the effect. A tint asked for
            // later is for the whole play and wins.
            if (own.Tint is { } tint && FindMotion(only.MotionName, owner).Data is { Tinted: true })
                (own, times) = (own with { Tint = null }, times with { Tint = tint });
            groups[0] = [only with { Look = times, Fixed = true }];
        }
        FxStep[][] flat = [.. groups.SelectMany(g => Expand(g, wrong))];
        if (flat.Sum(g => g.Length) > MostSteps)
        {
            wrong.Add($"{flat.Sum(g => g.Length)} effects in one play; {MostSteps} is the most");
            return new(own, []);
        }
        foreach (var group in flat)
            for (var i = 0; i < group.Length; i++) group[i] = Moved(group[i], owner, wrong);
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

    private static FxInfo? Sequence(string name, IReadOnlyList<string> lines, List<string> wrong, string? owner = null)
    {
        var plan = Plan(string.Join(';', lines), wrong, owner);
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
        if (!Ours(owner, name, "sequence", wrong)) return false;
        var problems = new List<string>();
        var info = Sequence(name, lines, problems, owner);
        wrong.AddRange(problems.Select(p => $"\"{name}\" is not added: {p}"));
        if (info is null || !Free(owner, name, Info(name)?.Owner, wrong)) return false;
        // it would take the place of the very effect it plays
        if (info.Groups!.Any(g => g.Any(s => s.Name == name)))
        {
            wrong.Add($"\"{name}\" is not added: your effect of that name is one of its steps; give the sequence another name");
            return false;
        }
        Put(name, info with { Owner = owner });
        return true;
    }

    // ---- a mod's own effects and motions ----

    internal static bool AddEffect(string? owner, string name, FxEffect effect, List<string> wrong)
    {
        if (!Ours(owner, name, "effect", wrong)) return false;
        var before = wrong.Count;
        var where = (effect.Where ?? "").ToLowerInvariant();
        if (where.Length > 0 && !Wheres.Contains(where)) Wrong($"there is no \"where\" of \"{effect.Where}\"; there are {string.Join(", ", Words.Close(where, Wheres, Wheres.Length))}");
        Range("seconds", effect.Seconds, 0, 3600);
        Range("up", effect.Up ?? 0, -64, 64);
        Range("pitch", effect.Pitch, -360, 360);
        Range("metres", effect.Metres, 0.01, 1000);
        Range("fade", effect.Fade, 0, 60);
        if (wrong.Count > before || !Free(owner, name, Info(name)?.Owner, wrong)) return false;
        var about = string.IsNullOrWhiteSpace(effect.About) ? $"an effect of {owner ?? name[..name.IndexOf(':')]}" : effect.About.ReplaceLineEndings(" ");
        Put(name, new FxInfo(name)
        {
            Owner = owner, About = about.Length > 200 ? about[..200] : about, Where = where, Seconds = (float)effect.Seconds, Metres = (float)effect.Metres,
            Up = (float?)effect.Up, Line = effect.Line ?? where == "beam", Fire = effect.Fire, Steady = effect.Steady, Pitch = (float)effect.Pitch, Fade = (float)effect.Fade,
        });
        return true;

        void Wrong(string why) => wrong.Add($"\"{name}\" is not added: {why}");
        void Range(string what, double value, double least, double most)
        {
            if (!(value >= least && value <= most)) Wrong(FormattableString.Invariant($"{what} is from {least} to {most}, not {value}"));
        }
    }

    internal static bool AddMotion(string? owner, string name, FxMotion motion, List<string> wrong)
    {
        if (!Ours(owner, name, "motion", wrong)) return false;
        var problems = new List<string>();
        var made = Motion.Of(motion, problems);
        wrong.AddRange(problems.Select(p => $"\"{name}\" is not added: {p}"));
        if (made is null) return false;
        string? other;
        lock (Gate) other = Motions.GetValueOrDefault(name).Owner;
        if (!Free(owner, name, other, wrong)) return false;
        lock (Gate)
        {
            Motions[name] = (made, owner, null);
            _unstamped |= owner is not null;
        }
        return true;
    }

    /// <summary>The names a mod may give: its id, a colon and a word that reads as one in a text.</summary>
    private static bool Ours(string? owner, string name, string what, List<string> wrong)
    {
        var cut = name.IndexOf(':');
        if (cut >= 1 && cut < name.Length - 1 && !name.StartsWith(Fx.ModId + ":", StringComparison.Ordinal) && !name.Any(c => char.IsWhiteSpace(c) || c is ';' or '>' or '=')) return true;
        wrong.Add($"\"{name}\" cannot be the name of {(what == "effect" ? "an" : "a")} {what}: write your mod's id, a colon and a word: \"{owner ?? "my-mod"}:{name.Split(':')[^1].Split(' ')[0]}\"");
        return false;
    }

    private static bool Free(string? owner, string name, string? other, List<string> wrong)
    {
        if (other is null || other == owner || !Fx.Stage.Loaded(other)) return true;
        wrong.Add($"\"{name}\" is not added: \"{other}\" has one of that name");
        return false;
    }

    private static void Put(string name, FxInfo info)
    {
        lock (Gate)
        {
            Known[name] = info;
            Raw.Remove(name);
            _unstamped |= info.Owner is not null;
        }
    }

    /// <summary>Something was added since <see cref="Forget"/> last looked, so it does not know yet by which load of its mod.</summary>
    internal static bool Unstamped => _unstamped;

    /// <summary>What mods added that are gone, or were loaded again and did not add it again. In a tick only: while a mod loads, Kiln does not
    /// have it in its list yet. So what is new is stamped with its mod's load here, not when it is added.</summary>
    internal static void Forget(Func<string, bool> loaded)
    {
        var stage = Fx.Stage;
        lock (Gate)
        {
            _unstamped = false;
            foreach (var old in Known.Values.Where(i => i.Owner is not null).ToArray())
                if (!Kept(old.Owner!, old.Load, out var load)) Known.Remove(old.Name);
                else if (!ReferenceEquals(load, old.Load)) Known[old.Name] = old with { Load = load };
            foreach (var (name, old) in Motions.Where(m => m.Value.Owner is not null).ToArray())
                if (!Kept(old.Owner!, old.Load, out var load)) Motions.Remove(name);
                else Motions[name] = old with { Load = load };
        }

        bool Kept(string owner, object? was, out object? load)
        {
            load = was;
            if (!loaded(owner)) return false;
            var now = stage.Load(owner);
            load ??= now;
            return now is null || ReferenceEquals(load, now);
        }
    }

    // ---- motions by name ----

    internal static IReadOnlyList<string> MotionNames { get { lock (Gate) return [.. Motions.Keys.Order(StringComparer.Ordinal)]; } }

    /// <summary>What a name behind <c>motion=</c> means to a mod; the name in full, and null when there is none. <c>none</c> is no motion.</summary>
    internal static (string? Name, Motion? Data) FindMotion(string? name, string? owner)
    {
        if (name is null) return default;
        if (name.Equals("none", StringComparison.OrdinalIgnoreCase)) return (name, Motion.None);
        var full = name.Contains(':') || owner is null or Fx.ModId ? name : owner + ":" + name;
        lock (Gate) return (full, Motions.TryGetValue(full, out var found) ? found.Data : null);
    }

    internal static string NoSuchMotion(string name)
    {
        var all = MotionNames;
        return all.Count == 0 ? $"there is no motion \"{name}\": no motion is added yet (Fx.AddMotion, Fx.AddFile)" : $"there is no motion \"{name}\"; close to it: {string.Join(", ", Words.Close(name, all, 5))}";
    }

    private static FxStep Moved(FxStep step, string? owner, List<string> wrong)
    {
        var (name, data) = FindMotion(step.MotionName, owner);
        if (name is null) return step;
        if (data is not null) return step with { MotionName = name, Moves = data };
        if (step.Moves is null) wrong.Add(NoSuchMotion(name));      // one of a sequence keeps what it had
        return step;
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

    /// <summary>What fx.json says about it, or the same for what a mod has added; empty for a name that is not there.</summary>
    internal static string Json(string name)
    {
        if (Info(name) is not { } info) return "";
        lock (Gate) if (Raw.TryGetValue(info.Name, out var raw)) return raw;
        var json = new JsonObject
        {
            ["about"] = info.About, ["class"] = info.Class, ["metres"] = info.Metres, ["seconds"] = info.Seconds,
            ["tags"] = new JsonArray([.. info.Tags.Select(t => (JsonNode)t)]),
            ["steps"] = new JsonArray([.. info.Steps.Select(t => (JsonNode)t)]),
        };
        if (info.Where.Length > 0) json["where"] = info.Where;
        if (info.Up is { } up) json["up"] = up;
        if (info.Fade > 0) json["fade"] = info.Fade;
        if (info.Line) json["line"] = true;
        if (info.Fire) json["fire"] = true;
        if (info.Pitch != 0) json["pitch"] = info.Pitch;
        return json.ToJsonString();
    }
}
