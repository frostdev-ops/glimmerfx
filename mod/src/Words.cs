// SPDX-License-Identifier: MIT
using System.Globalization;
using Kiln;

namespace GlimmerFX;

/// <summary>One effect of a play: a name and what is different about it, <c>hit-star tint=#ffd080 size=0.8 at=300 up=1.3</c>.</summary>
internal sealed record FxStep(string Name)
{
    internal FxLook Look { get; init; } = new();
    /// <summary>The colour a sequence gave it. It holds until somebody asks for a tint; a tint in <see cref="Look"/> is one that was asked for.</summary>
    internal Color? Default { get; init; }
    internal Slot? Slot { get; init; }
    /// <summary>In a play with two ends: where it stands, 0 is the start, 1 the end.</summary>
    internal float? Along { get; init; }
    /// <summary>Metres a second, when it flies from one end to the other.</summary>
    internal float? Fly { get; init; }
    internal float? Arc { get; init; }
    /// <summary>The name behind <c>motion=</c>, and what <see cref="Catalog.Plan"/> found by it.</summary>
    internal string? MotionName { get; init; }
    internal Motion? Moves { get; init; }
    /// <summary>The only effect of a text: its size has become the play's, so the play's size does not stretch its way.</summary>
    internal bool Fixed { get; init; }

    // only in a change
    internal float Over { get; init; }
    internal FxEase Ease { get; init; } = FxEase.Soft;
    internal float Pulse { get; init; }
    internal int Times { get; init; }

    /// <summary>This step as a part of a sequence with a name: its tint is only its default colour there.</summary>
    internal FxStep Named() => this with { Default = Look.Tint ?? Default, Look = Look with { Tint = null } };

    /// <summary>This step inside something played with <paramref name="outer"/>.</summary>
    internal FxStep In(FxStep outer)
    {
        var (own, all) = (Look, outer.Look);
        return this with
        {
            MotionName = MotionName ?? outer.MotionName,
            Moves = MotionName is null ? outer.Moves : Moves,
            Fixed = false,
            Slot = Slot ?? outer.Slot,
            Along = Along ?? outer.Along,
            Fly = Fly ?? outer.Fly,
            Arc = Arc ?? outer.Arc,
            Look = own with
            {
                Tint = own.Tint ?? all.Tint,
                Size = Mul(own.Size, all.Size),
                Speed = Mul(own.Speed, all.Speed),
                Brightness = Mul(own.Brightness, all.Brightness),
                Count = Mul(own.Count, all.Count),
                Turn = own.Turn ?? all.Turn,
                Yaw = Add(own.Yaw, all.Yaw),
                Pitch = Add(own.Pitch, all.Pitch),
                Spin = Add(own.Spin, all.Spin),
                Up = Add(own.Up * (all.Size ?? 1), all.Up),
                Ahead = Add(own.Ahead * (all.Size ?? 1), all.Ahead),
                Side = Add(own.Side * (all.Size ?? 1), all.Side),
                Delay = own.Delay is null && all.Delay is null ? null : (all.Delay ?? default) + (own.Delay ?? default) / (all.Speed ?? 1),
                Lifetime = own.Lifetime / (all.Speed ?? 1) ?? all.Lifetime,
                FadeIn = own.FadeIn ?? all.FadeIn,
                FadeOut = own.FadeOut ?? all.FadeOut,
            },
        };

        static float? Mul(float? a, float? b) => a is null ? b : b is null ? a : a * b;
        static float? Add(float? a, float? b) => a is null ? b : b is null ? a : a + b;
    }
}

/// <summary>Where a word can stand: in every look, when something starts, in a step, in a change of what plays.</summary>
[Flags]
internal enum WordUse { Look = 1, Step = 2, Change = 4, Start = 8 }

/// <summary>Reads the text form of a play. The same words in C#, in the contract, in <c>/fx</c> and in the sequence files. A mistake never throws:
/// it goes into the list with what would be right, and the rest is read.</summary>
internal static class Words
{
    private sealed record Word(string Name, WordUse Use, float Min, string Wants, Func<FxStep, float, FxStep> Put);

    private static readonly Word[] Numbers =
    [
        new("size", WordUse.Look, 0, "a number, 1 is natural", (s, n) => s with { Look = s.Look with { Size = n } }),
        new("speed", WordUse.Look, 0, "a number, 0.5 takes twice as long", (s, n) => s with { Look = s.Look with { Speed = n } }),
        new("brightness", WordUse.Look, 0, "a number, 1 is as it was made", (s, n) => s with { Look = s.Look with { Brightness = n } }),
        new("count", WordUse.Look, 0, "a number, 1 is as it was made", (s, n) => s with { Look = s.Look with { Count = n } }),
        new("at", WordUse.Start, 0, "milliseconds", (s, n) => s with { Look = s.Look with { Delay = Ms(n) } }),
        new("for", WordUse.Look, 0, "milliseconds", (s, n) => s with { Look = s.Look with { Lifetime = Ms(n) } }),
        new("in", WordUse.Start, 0, "milliseconds", (s, n) => s with { Look = s.Look with { FadeIn = Ms(n) } }),
        new("out", WordUse.Look, 0, "milliseconds", (s, n) => s with { Look = s.Look with { FadeOut = Ms(n) } }),
        new("up", WordUse.Look, float.MinValue, "metres", (s, n) => s with { Look = s.Look with { Up = n } }),
        new("ahead", WordUse.Look, float.MinValue, "metres", (s, n) => s with { Look = s.Look with { Ahead = n } }),
        new("side", WordUse.Look, float.MinValue, "metres to the right", (s, n) => s with { Look = s.Look with { Side = n } }),
        new("yaw", WordUse.Look, float.MinValue, "degrees to the right", (s, n) => s with { Look = s.Look with { Yaw = n } }),
        new("pitch", WordUse.Look, float.MinValue, "degrees up", (s, n) => s with { Look = s.Look with { Pitch = n } }),
        new("spin", WordUse.Look, float.MinValue, "degrees a second", (s, n) => s with { Look = s.Look with { Spin = n } }),
        new("radius", WordUse.Look, float.MinValue, "metres", (s, n) => s with { Look = s.Look with { Radius = n } }),
        new("along", WordUse.Step, 0, "from 0, the start, to 1, the end", (s, n) => s with { Along = Math.Min(n, 1) }),
        new("fly", WordUse.Step, 0.01f, "metres a second", (s, n) => s with { Fly = n }),
        new("arc", WordUse.Step, float.MinValue, "metres", (s, n) => s with { Arc = n }),
        new("over", WordUse.Change, 0, "milliseconds", (s, n) => s with { Over = n / 1000 }),
        new("pulse", WordUse.Change, 0, "milliseconds from one to the next", (s, n) => s with { Pulse = n / 1000 }),
        new("times", WordUse.Change, 0, "a whole number", (s, n) => s with { Times = (int)n }),
    ];

    // what people write first, and what it is called here
    private static readonly Dictionary<string, string> Meant = new(StringComparer.OrdinalIgnoreCase)
    {
        ["color"] = "tint", ["colour"] = "tint", ["scale"] = "size", ["thickness"] = "size", ["amount"] = "count", ["number"] = "count", ["sprites"] = "count",
        ["delay"] = "at", ["start"] = "at", ["wait"] = "at", ["length"] = "for", ["duration"] = "for", ["lifetime"] = "for", ["time"] = "for", ["seconds"] = "for",
        ["light"] = "brightness", ["bright"] = "brightness", ["glow"] = "brightness", ["turn"] = "yaw", ["rotate"] = "yaw", ["rotation"] = "yaw", ["roll"] = "spin",
        ["height"] = "up", ["y"] = "up", ["forward"] = "ahead", ["front"] = "ahead", ["z"] = "ahead", ["right"] = "side", ["left"] = "side", ["x"] = "side",
        ["fadein"] = "in", ["fadeout"] = "out", ["fade"] = "out", ["range"] = "radius", ["on"] = "slot", ["bone"] = "slot", ["hand"] = "slot", ["velocity"] = "fly",
        ["repeat"] = "pulse", ["easing"] = "ease", ["path"] = "motion", ["move"] = "motion", ["keys"] = "motion", ["animation"] = "motion",
    };

    /// <summary>The words that can stand in a text of this use.</summary>
    internal static IEnumerable<string> Known(WordUse use) =>
        new[] { "tint" }.Concat(Numbers.Where(w => (use & w.Use) != 0).Select(w => w.Name)).Concat((use & WordUse.Step) != 0 ? ["slot"] : []).Concat((use & WordUse.Change) != 0 ? ["ease"] : [])
            .Concat((use & (WordUse.Step | WordUse.Change)) != 0 ? ["motion"] : []);

    /// <summary>Groups that come one after the other (<c>&gt;</c>), each with effects side by side (<c>;</c>).</summary>
    internal static FxStep[][] Text(string text, List<string> wrong)
    {
        var groups = new List<FxStep[]>();
        foreach (var part in text.Split('>'))
        {
            var (steps, before) = (new List<FxStep>(), wrong.Count);
            foreach (var line in part.Split(';'))
            {
                var words = line.Split((char[]?)null, 2, StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);
                if (words.Length == 0) continue;
                if (words[0].Contains('=')) { wrong.Add($"\"{line.Trim()}\" has no name: write the effect first, then what is different: \"hit-star size=0.8\""); continue; }
                steps.Add(Step(words[0], words.Length > 1 ? words[1] : "", WordUse.Look | WordUse.Start | WordUse.Step, wrong));
            }
            if (steps.Count > 0) groups.Add([.. steps]);
            else if (wrong.Count == before) wrong.Add(text.Trim().Length == 0 ? "no effect is named" : $"\"{text.Trim()}\": there is nothing on one side of a \">\"");
        }
        return [.. groups];
    }

    /// <summary>The words of one step, or of a change.</summary>
    internal static FxStep Step(string name, string words, WordUse use, List<string> wrong)
    {
        var step = new FxStep(name.StartsWith(Fx.ModId + ":", StringComparison.Ordinal) ? name[(Fx.ModId.Length + 1)..] : name);
        foreach (var part in words.Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries))
        {
            var cut = part.IndexOf('=');
            var (word, value) = cut < 0 ? (part, "") : (part[..cut], part[(cut + 1)..]);
            word = word.ToLowerInvariant();
            void Wrong(string why) => wrong.Add($"\"{(name.Length > 0 ? name + " " : "")}{part}\": {why}");

            if (word == "tint")
            {
                if (FxTint.Read(value) is { } tint) step = step with { Look = step.Look with { Tint = tint } };
                else Wrong($"there is no colour \"{value}\"; write one like #40a0ff, or a name: {string.Join(", ", Close(value, FxTint.All.Keys, 40))}");
            }
            else if (word == "slot" && (use & WordUse.Step) != 0)
            {
                if (Enum.TryParse<Slot>(value, true, out var slot) && Enum.IsDefined(slot) && !char.IsAsciiDigit(value[0])) step = step with { Slot = slot };
                else Wrong($"there is no slot \"{value}\"; there are {string.Join(", ", Close(value, Enum.GetNames<Slot>(), 40))}");
            }
            else if (word == "ease" && (use & WordUse.Change) != 0)
            {
                if (Ease(value) is { } ease) step = step with { Ease = ease };
                else Wrong("write linear, soft, in, out or hold");
            }
            else if (word == "motion" && (use & (WordUse.Step | WordUse.Change)) != 0)
            {
                if (value.Length > 0) step = step with { MotionName = value };
                else Wrong("write the motion's name, like motion=my-mod:swoop, or motion=none");
            }
            else if (Array.Find(Numbers, w => w.Name == word) is { } number)
            {
                if ((number.Use & use) == 0)
                    Wrong(number.Use == WordUse.Change ? $"{word} is for changing something that plays" : $"{word} is for starting an effect");
                else if (!float.TryParse(value, NumberStyles.Float, CultureInfo.InvariantCulture, out var n) || !float.IsFinite(n)) Wrong($"{word} has to be {number.Wants}");
                else if (n < number.Min) Wrong($"{word} has to be {number.Wants}, not below {number.Min.ToString(CultureInfo.InvariantCulture)}");
                else if (word == "times" && n != MathF.Floor(n)) Wrong($"{word} has to be {number.Wants}");
                else
                {
                    if (word is "size" or "speed" or "brightness" or "count" && n > Show.Most) Wrong($"{word} goes up to {Show.Most}");
                    step = number.Put(step, n);
                }
            }
            else if (word is "slot" or "ease") Wrong(word == "ease" ? "ease is for changing something that plays" : "slot is for starting an effect");
            else if (word == "motion") Wrong("motion is for an effect in a text, or for changing something that plays");
            else if (Meant.TryGetValue(word, out var meant) && Known(use).Contains(meant))
            {
                var wants = word == "left" ? "metres to the right, so below 0" : Array.Find(Numbers, w => w.Name == meant)?.Wants;
                Wrong($"there is no \"{word}\"; write {meant}={(wants is null ? "" : $" ({wants})")}");
            }
            else
            {
                var known = Known(use).ToArray();
                Wrong(cut < 0 && word.Length > 0 && !known.Contains(word) ? $"\"{part}\" is no adjustment; write one like size=2. There are {string.Join(", ", known)}"
                    : $"there is no \"{word}\"; there are {string.Join(", ", Close(word, known, known.Length))}");
            }
        }
        return step;
    }

    /// <summary>An ease by its name. <c>line</c> is what the files of the Effect Builder call <see cref="FxEase.Linear"/>.</summary>
    internal static FxEase? Ease(string value) =>
        value.Equals("line", StringComparison.OrdinalIgnoreCase) ? FxEase.Linear
        : Enum.TryParse<FxEase>(value, true, out var ease) && Enum.IsDefined(ease) && !char.IsAsciiDigit(value[0]) ? ease : null;

    /// <summary>The words of a look, as <see cref="FxLook.From"/> and a change read them. A turn has none.</summary>
    internal static string Text(FxLook look)
    {
        var words = new List<string>();
        if (look.Tint is { } t) words.Add($"tint=#{t.R:x2}{t.G:x2}{t.B:x2}");
        foreach (var (word, value) in new (string, double?)[]
        {
            ("size", look.Size), ("speed", look.Speed), ("brightness", look.Brightness), ("count", look.Count), ("up", look.Up), ("ahead", look.Ahead), ("side", look.Side),
            ("yaw", look.Yaw), ("pitch", look.Pitch), ("spin", look.Spin), ("at", look.Delay?.TotalMilliseconds), ("for", look.Lifetime?.TotalMilliseconds),
            ("in", look.FadeIn?.TotalMilliseconds), ("out", look.FadeOut?.TotalMilliseconds), ("radius", look.Radius),
        })
            if (value is { } v) words.Add(string.Create(CultureInfo.InvariantCulture, $"{word}={v:0.####}"));
        return string.Join(' ', words);
    }

    /// <summary>The nearest first.</summary>
    internal static IEnumerable<string> Close(string name, IEnumerable<string> known, int most) => known.OrderBy(k => Distance(name.ToLowerInvariant(), k.ToLowerInvariant())).Take(most);

    /// <summary>How many letters have to change to get from one to the other.</summary>
    internal static int Distance(string a, string b)
    {
        if (a.Length > 64) return a.Length;     // no name is that long
        Span<int> row = stackalloc int[b.Length + 1];
        for (var j = 0; j <= b.Length; j++) row[j] = j;
        for (var i = 1; i <= a.Length; i++)
        {
            var corner = row[0];
            row[0] = i;
            for (var j = 1; j <= b.Length; j++)
            {
                var up = row[j];
                row[j] = Math.Min(Math.Min(row[j], row[j - 1]) + 1, corner + (a[i - 1] == b[j - 1] ? 0 : 1));
                corner = up;
            }
        }
        return row[b.Length];
    }

    private static TimeSpan Ms(float n) => TimeSpan.FromMilliseconds(Math.Min(n, 1e12));
}
