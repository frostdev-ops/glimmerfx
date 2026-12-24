// SPDX-License-Identifier: MIT
// "Take it along": the lines a modder needs for what the panel shows, for each of the three ways into the library. The gallery page writes the same
// ones (gallery/src/text.js).
using System.Globalization;
using Kiln;

namespace GlimmerFX;

internal static class PanelTake
{
    internal const string FileName = "effects.txt";

    /// <summary>The line of a block file. <paramref name="note"/>: what a block file cannot do of it; the line is null when it cannot do it at all.</summary>
    internal static string? Block(PanelModel m, out string note)
    {
        note = "";
        if (m.Info is not { } info || info.Steps.Count > 0)
        {
            note = "a block file plays one effect and cannot wait, so it cannot hold several";
            return null;
        }
        float size = m[PanelModel.Knobs[0]], speed = m[PanelModel.Knobs[1]], brightness = m[PanelModel.Knobs[2]], count = m[PanelModel.Knobs[3]], up = m[PanelModel.Knobs[4]];
        // a mod's own effect is a block of that mod
        var parts = new List<string> { $"\"name\": \"{(info.Name.Contains(':') ? "" : Fx.ModId + ":")}{info.Name}\"" };
        // nobody but the library knows that a fire has the colours of fire, so its line says it
        if ((FxTint.Read(m.Tint) ?? (info.Fire ? FxTint.Fire : null)) is { } tint) parts.Add($"\"tint\": \"{PanelModel.Hex(tint)}\"");
        if (size != 1) parts.Add($"\"size\": {Text(size)}");
        if (up != 0) parts.Add($"\"offset\": [0, {Text(up)}, 0]");
        // In a block file nobody keeps a slowed loop from piling up, so its count follows its speed, as the library does by itself.
        var most = Show.Crowd(info, count, speed);
        var more = new[] { ("speed", speed), ("brightness", brightness), ("count", most) }.Where(w => Text(w.Item2) != "1").Select(w => $"\"{w.Item1}\": {Text(w.Item2)}").ToArray();
        if (more.Length > 0) parts.Add($"\"parameters\": {{ {string.Join(", ", more)} }}");
        var notes = new List<string>();
        if (m.More.Length > 0) notes.Add($"it has no words for {m.More}");
        if (m.Motion.Length > 0) notes.Add($"it cannot follow a motion such as {m.Motion}");
        if (info.Line) notes.Add("there a line keeps its 10 metres and points where the block points");
        if (info.Pitch != 0) notes.Add("it cannot turn an effect, so this one stands upright there");
        if (Text(most) != Text(count)) notes.Add("count follows the speed, so that the loop keeps its density");
        note = string.Join("; ", notes);
        return $"\"vfx\": {{ {string.Join(", ", parts)} }}";
    }

    internal static string CSharp(PanelModel m) => m.Where switch
    {
        FxTry.Way.OnMe => $"Fx.Play(\"{m.Written}\", who);",
        _ when m.Flies => $"Fx.Fly(\"{m.Written}\", from, to);",
        FxTry.Way.Line or FxTry.Way.LineThere => $"Fx.Line(\"{m.Written}\", from, to);",
        _ => $"Fx.Play(\"{m.Written}\", at);",
    };

    internal static string Contract(PanelModel m)
    {
        var (member, values) = m.Where switch
        {
            FxTry.Way.OnMe => ("PlayOn", "who.Value"),
            FxTry.Way.Line or FxTry.Way.LineThere => ("Line", "from.X, from.Y, from.Z, to.X, to.Y, to.Z"),
            _ => ("Play", "at.X, at.Y, at.Z"),
        };
        return $"var play = Context.Libraries.Bind({typeof(Kiln.Contracts.Glimmerfx).FullName}.Server.{member});\nplay.TryCall(Context.Libraries.World, (\"{m.Written}{(m.Flies ? " fly=20" : "")}\", {values}));";
    }

    /// <summary>All of it, as it goes into the file and the log. English, like everything a modder reads in code.</summary>
    internal static string All(PanelModel m, DateTime when)
    {
        var block = Block(m, out var note);
        return $"""
            ---- {m.Written}   ({when.ToString("yyyy-MM-dd HH:mm", CultureInfo.InvariantCulture)})
            block file{(note.Length > 0 ? $" ({note})" : "")}:
            {block ?? "-"}
            C#:
            {CSharp(m)}
            contract:
            {Contract(m)}

            """.ReplaceLineEndings("\n");
    }

    private static string Text(float v) => v.ToString("0.##", CultureInfo.InvariantCulture);
}
