// SPDX-License-Identifier: MIT
using System.Globalization;
using System.IO.Compression;
using System.Text.Json;
using System.Text.Unicode;
using Kiln;

namespace GlimmerFX;

/// <summary>Reads <c>glimmer/&lt;name&gt;.json</c>, what the Effect Builder writes for a mod that uses the library:
/// <code>{ "glimmerfx": 1, "effects": { }, "motions": { }, "sequences": { } }</code>
/// Every name gets the mod's id in front. A mistake is said with its place in the file; what is fine is added all the same.</summary>
internal sealed class FxFile
{
    internal const int Format = 1, MostBytes = 1 << 20, MostEntries = 256;
    /// <summary>What makes a project copy the folder into the mod: Kiln's build does not by itself.</summary>
    internal const string CopyLine = "<None Update=\"glimmer/**\" CopyToOutputDirectory=\"PreserveNewest\" />";

    private readonly List<string> _wrong;
    private readonly string _owner, _path;

    private FxFile(string owner, string path, List<string> wrong) => (_owner, _path, _wrong) = (owner, path, wrong);

    internal static bool Add(string? owner, string path, List<string> wrong)
    {
        var before = wrong.Count;
        if (owner is null or Fx.ModId) wrong.Add($"\"{path}\": Fx.AddFile reads a file of your mod, so call it from your mod's code");
        else if (Inside(path) is not { } clean) wrong.Add($"\"{path}\" is not a file of your mod: write it from your mod's folder, like \"glimmer/my-effect.json\"");
        else if (Fx.Stage.Read(owner, clean, out var why) is not { } bytes) wrong.Add($"{clean}: {why}");
        else new FxFile(owner, clean, wrong).Read(bytes);
        return wrong.Count == before;
    }

    // ---- the mod's folder ----

    /// <summary>The path, with <c>/</c>, when it stays inside a folder; null when it could leave it.</summary>
    internal static string? Inside(string path)
    {
        if (string.IsNullOrEmpty(path) || path.Length > 200) return null;
        var clean = path.Replace('\\', '/');
        if (clean.Any(c => c < ' ' || c == ':')) return null;
        return clean.Split('/').All(part => part.Length > 0 && part is not ("." or "..") && !part.EndsWith('.') && !part.EndsWith(' ')) ? clean : null;
    }

    /// <summary>A file of a mod: <paramref name="mod"/> is its folder, or its <c>.kiln</c> package.</summary>
    internal static byte[]? Bytes(string mod, string path, out string? why)
    {
        why = null;
        var none = $"there is no such file in your mod; a project copies the folder with {CopyLine}";
        try
        {
            if (Directory.Exists(mod))
            {
                var file = new FileInfo(Path.Combine(mod, path));
                if (!file.Exists) why = none;
                else if (file.Length > MostBytes) why = TooBig();
                else
                {
                    using var open = Open(file.FullName);
                    return Capped(open, out why);
                }
            }
            else if (File.Exists(mod))
            {
                using var package = new ZipArchive(Open(mod));
                if (package.GetEntry(path) is not { } entry) why = none + " (in a package the capitals count too)";
                else if (entry.Length > MostBytes) why = TooBig();
                else
                {
                    using var open = entry.Open();
                    return Capped(open, out why);
                }
            }
            else why = "the mod's folder is not there";
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException or InvalidDataException or NotSupportedException or ArgumentException)
        {
            why = $"it cannot be read: {e.Message}";
        }
        return null;

        // Kiln may have the package open, or a build the file
        static FileStream Open(string file) => new(file, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete);
        static string TooBig() => $"the file is larger than {MostBytes / 1024} KB";
        // what a header says of a size is only what it says
        static byte[]? Capped(Stream from, out string? why)
        {
            why = null;
            var into = new MemoryStream();
            var some = new byte[8192];
            for (int n; (n = from.Read(some)) > 0;)
            {
                into.Write(some, 0, n);
                if (into.Length > MostBytes) { why = TooBig(); return null; }
            }
            return into.ToArray();
        }
    }

    // ---- what is in it ----

    private void Wrong(string at, string why) => _wrong.Add(at.Length > 0 ? $"{_path}: {at}: {why}" : $"{_path}: {why}");

    private void Read(byte[] bytes)
    {
        JsonDocument doc;
        try
        {
            var text = bytes.AsMemory();
            if (text.Span.StartsWith((ReadOnlySpan<byte>)[0xef, 0xbb, 0xbf])) text = text[3..];
            if (!Utf8.IsValid(text.Span)) { Wrong("", "it is not written in UTF-8; save it as UTF-8 in your editor"); return; }
            doc = JsonDocument.Parse(text, new() { CommentHandling = JsonCommentHandling.Skip, AllowTrailingCommas = true });
        }
        catch (JsonException e)
        {
            Wrong("", string.Create(CultureInfo.InvariantCulture, $"line {e.LineNumber + 1}, column {e.BytePositionInLine + 1} is not JSON: check the commas, quotes and brackets there"));
            return;
        }
        using var owned = doc;
        try { Read(doc); }
        // half of a \ud83d\ude00 passes for JSON, and is no text
        catch (InvalidOperationException) { Wrong("", "a \\u in a text of it stands for half a character"); }
    }

    private void Read(JsonDocument doc)
    {
        if (Fields(doc.RootElement, "", "glimmerfx", "$schema", "effects", "motions", "sequences") is not { } root) return;
        if (!root.TryGetValue("glimmerfx", out var format) || format.ValueKind != JsonValueKind.Number || !format.TryGetInt32(out var version) || version < 1)
        {
            Wrong("", $"it has to say \"glimmerfx\": {Format}, the form it is written in");
            return;
        }
        if (version > Format)
        {
            Wrong("", $"it is written for a newer GlimmerFX (form {version}); update the library");
            return;
        }
        // effects and motions first: sequences speak of them
        var effects = Named(root, "effects");
        foreach (var (name, value) in effects) Effect(name, value);
        foreach (var (name, value) in Named(root, "motions")) Motion(name, value);
        Sequences(Named(root, "sequences"), [.. effects.Select(e => e.Name)]);
    }

    /// <summary>The fields of an object; null when it is none. A field that is not known, or is there twice, is a mistake.</summary>
    private Dictionary<string, JsonElement>? Fields(JsonElement value, string at, params string[] known)
    {
        if (value.ValueKind != JsonValueKind.Object) { Wrong(at, "this has to be an object: { ... }"); return null; }
        var fields = new Dictionary<string, JsonElement>(StringComparer.Ordinal);
        foreach (var field in value.EnumerateObject())
        {
            if (!known.Contains(field.Name)) Wrong(at, $"there is no \"{field.Name}\" here; there are {string.Join(", ", Words.Close(field.Name, known, known.Length))}");
            else if (!fields.TryAdd(field.Name, field.Value)) Wrong(at, $"\"{field.Name}\" is there twice");
        }
        return fields;
    }

    // "effects": { "slash": ... }, the names without the mod's id (its own in front is let through)
    private List<(string Name, JsonElement Value)> Named(Dictionary<string, JsonElement> root, string section)
    {
        var found = new List<(string Name, JsonElement Value)>();
        if (!root.TryGetValue(section, out var value)) return found;
        if (value.ValueKind != JsonValueKind.Object) { Wrong(section, "this has to be an object of names: { \"my-name\": ... }"); return found; }
        var seen = new HashSet<string>(StringComparer.Ordinal);
        foreach (var entry in value.EnumerateObject())
        {
            var name = entry.Name.StartsWith(_owner + ":", StringComparison.Ordinal) ? entry.Name[(_owner.Length + 1)..] : entry.Name;
            if (name.Length is 0 or > 100 || name.Any(c => char.IsWhiteSpace(c) || char.IsControl(c) || c is ';' or '>' or '=' or ':'))
                Wrong($"{section}.{entry.Name}", "a name is one word without ; > = and :, and without a mod's id: the file's names get yours");
            else if (!seen.Add(name)) Wrong($"{section}.{name}", "the name is there twice");
            else if (found.Count >= MostEntries) { Wrong(section, $"{MostEntries} names are the most"); break; }
            else found.Add((name, entry.Value));
        }
        return found;
    }

    private void Effect(string name, JsonElement value)
    {
        var at = "effects." + name;
        var before = _wrong.Count;
        if (Fields(value, at, "seconds", "where", "up", "line", "fire", "pitch", "metres", "fade", "steady", "about") is not { } f) return;
        if (!f.ContainsKey("seconds")) Wrong(at, "say how long it takes: \"seconds\": 0.8, or 0 when it runs until it is stopped");
        var effect = new FxEffect
        {
            Seconds = Number(f, at, "seconds") ?? 0, Up = Number(f, at, "up"), Pitch = Number(f, at, "pitch") ?? 0, Metres = Number(f, at, "metres") ?? 1,
            Fade = Number(f, at, "fade") ?? 0, Line = Flag(f, at, "line"), Fire = Flag(f, at, "fire") ?? false, Steady = Flag(f, at, "steady") ?? false, Where = Text(f, at, "where") ?? "", About = Text(f, at, "about") ?? "",
        };
        if (_wrong.Count > before) return;
        var problems = new List<string>();
        Catalog.AddEffect(_owner, _owner + ":" + name, effect, problems);
        foreach (var problem in problems) Wrong(at, problem);
    }

    private void Motion(string name, JsonElement value)
    {
        var at = "motions." + name;
        var before = _wrong.Count;
        if (Fields(value, at, [.. GlimmerFX.Motion.Names, "curved", "loop"]) is not { } f) return;
        var motion = new FxMotion
        {
            Curved = Flag(f, at, "curved") ?? false,
            Loop = Flag(f, at, "loop") ?? false,
            Place = Track(f, at, "place", (when, to, ease, where) => Numbers(to, where, 3, "[side, up, ahead]") is { } v ? (FxPlaceKey?)new(when, v[0], v[1], v[2], ease) : null),
            Turn = Track(f, at, "turn", (when, to, ease, where) => Numbers(to, where, 2, "[yaw, pitch]") is { } v ? (FxTurnKey?)new(when, v[0], v[1], ease) : null),
            Size = Track(f, at, "size", Plain),
            Brightness = Track(f, at, "brightness", Plain),
            Count = Track(f, at, "count", Plain),
            Tint = Track(f, at, "tint", (when, to, ease, where) =>
            {
                if (to.ValueKind == JsonValueKind.String && FxTint.Read(to.GetString()!) is { } colour) return new FxTintKey(when, colour, ease);
                Wrong(where, "a colour is like \"#40a0ff\", or a name like \"frost\"");
                return (FxTintKey?)null;
            }),
        };
        if (_wrong.Count > before) return;
        var problems = new List<string>();
        Catalog.AddMotion(_owner, _owner + ":" + name, motion, problems);
        foreach (var problem in problems) Wrong(at, problem);

        FxKey? Plain(double when, JsonElement to, FxEase ease, string where)
        {
            if (to.ValueKind == JsonValueKind.Number) return new FxKey(when, to.GetDouble(), ease);
            Wrong(where, "\"to\" is a number here, 1 leaves it as it is");
            return null;
        }
    }

    // [{ "at": 0, "to": ..., "ease": "soft" }, ...]
    private T[] Track<T>(Dictionary<string, JsonElement> motion, string at, string name, Func<double, JsonElement, FxEase, string, T?> key) where T : struct
    {
        if (!motion.TryGetValue(name, out var value)) return [];
        at += "." + name;
        if (value.ValueKind != JsonValueKind.Array) { Wrong(at, "this has to be a list of keys: [{ \"at\": 0, \"to\": ... }]"); return []; }
        if (value.GetArrayLength() > GlimmerFX.Motion.MostKeys) { Wrong(at, $"{value.GetArrayLength()} keys; {GlimmerFX.Motion.MostKeys} is the most"); return []; }
        var keys = new List<T>();
        var i = -1;
        foreach (var item in value.EnumerateArray())
        {
            var where = $"{at}[{++i}]";
            if (Fields(item, where, "at", "to", "ease") is not { } f) continue;
            if (!f.ContainsKey("at") || !f.TryGetValue("to", out var to)) { Wrong(where, "a key says when and what: { \"at\": 400, \"to\": ... }"); continue; }
            var ease = FxEase.Linear;
            if (Text(f, where, "ease") is { } word)
            {
                if (Words.Ease(word) is { } known) ease = known;
                else Wrong(where + ".ease", $"there is no ease \"{word}\"; write line, soft, in, out or hold");
            }
            if (Number(f, where, "at") is { } when && key(when, to, ease, where + ".to") is { } made) keys.Add(made);
        }
        return [.. keys];
    }

    private double[]? Numbers(JsonElement value, string at, int count, string form)
    {
        if (value.ValueKind == JsonValueKind.Array && value.GetArrayLength() == count && value.EnumerateArray().All(n => n.ValueKind == JsonValueKind.Number))
            return [.. value.EnumerateArray().Select(n => n.GetDouble())];
        Wrong(at, $"\"to\" is {count} numbers here: {form}");
        return null;
    }

    private double? Number(Dictionary<string, JsonElement> fields, string at, string name)
    {
        if (!fields.TryGetValue(name, out var v)) return null;
        if (v.ValueKind == JsonValueKind.Number && v.TryGetDouble(out var n)) return n;
        Wrong(at + "." + name, "this has to be a number");
        return null;
    }

    private bool? Flag(Dictionary<string, JsonElement> fields, string at, string name)
    {
        if (!fields.TryGetValue(name, out var v)) return null;
        if (v.ValueKind is JsonValueKind.True or JsonValueKind.False) return v.GetBoolean();
        Wrong(at + "." + name, "this has to be true or false");
        return null;
    }

    private string? Text(Dictionary<string, JsonElement> fields, string at, string name)
    {
        if (!fields.TryGetValue(name, out var v)) return null;
        if (v.ValueKind == JsonValueKind.String) return v.GetString();
        Wrong(at + "." + name, "this has to be a text in quotes");
        return null;
    }

    // ---- sequences ----

    private void Sequences(List<(string Name, JsonElement Value)> found, HashSet<string> effects)
    {
        var waiting = new List<(string Name, string[] Lines, HashSet<string> Used)>();
        foreach (var (name, value) in found)
        {
            var at = "sequences." + name;
            if (effects.Contains(name)) Wrong(at, "an effect of this file has that name already");
            else if (value.ValueKind != JsonValueKind.Array || value.GetArrayLength() == 0 || value.EnumerateArray().Any(l => l.ValueKind != JsonValueKind.String))
                Wrong(at, "this has to be a list of lines in quotes: [\"hit-star\", \"wave-light size=0.5 at=200\"]");
            else if (value.GetArrayLength() > Catalog.MostSteps) Wrong(at, $"{value.GetArrayLength()} lines; {Catalog.MostSteps} is the most");
            else
            {
                string[] lines = [.. value.EnumerateArray().Select(l => l.GetString()!)];
                waiting.Add((name, lines, [.. lines.SelectMany(Effects).Where(used => used != name)]));
            }
        }
        var names = waiting.Select(s => s.Name).ToHashSet(StringComparer.Ordinal);
        // one that another is made of has to be there first
        while (waiting.Count > 0)
        {
            var next = waiting.FindIndex(s => !waiting.Any(o => s.Used.Contains(o.Name)));
            var (name, lines, _) = waiting[Math.Max(next, 0)];      // two made of each other: the first says what is missing
            waiting.RemoveAt(Math.Max(next, 0));
            var problems = new List<string>();
            Catalog.Add(_owner, _owner + ":" + name, [.. lines.Select(l => Full(l, used => used != name && (names.Contains(used) || effects.Contains(used))))], problems);
            foreach (var problem in problems) Wrong("sequences." + name, problem);
        }

        // the names of the effects in a line of text
        static IEnumerable<string> Effects(string line) => line.Split(['>', ';']).Select(p => p.Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries)).Where(w => w.Length > 0).Select(w => w[0]);
    }

    // The file's own names in a line get the mod's id, and win over the library's.
    private string Full(string line, Func<string, bool> own)
    {
        var made = new System.Text.StringBuilder();
        var start = true;
        for (var i = 0; i < line.Length;)
        {
            var c = line[i];
            if (c is '>' or ';') { made.Append(c); start = true; i++; continue; }
            if (char.IsWhiteSpace(c)) { made.Append(c); i++; continue; }
            var end = i;
            while (end < line.Length && line[end] is not ('>' or ';') && !char.IsWhiteSpace(line[end])) end++;
            var word = line[i..end];
            if (start && own(word)) made.Append(_owner).Append(':');
            made.Append(word);
            (start, i) = (false, end);
        }
        return made.ToString();
    }
}
