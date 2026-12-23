// SPDX-License-Identifier: MIT
using System.Globalization;
using Kiln;

namespace GlimmerFX;

/// <summary>Named colours, the same names as in text: <c>tint=frost</c>. Every tag of <see cref="Fx.Find"/> has one.</summary>
public static class FxTint
{
    private static readonly Dictionary<string, Color> Names = new(StringComparer.OrdinalIgnoreCase);

    // the elements
    public static Color Fire { get; } = Add("fire", 0xff7a2e);
    public static Color Ember { get; } = Add("ember", 0xff4a26);
    public static Color Frost { get; } = Add("frost", 0x8fd9ff);
    public static Color Lightning { get; } = Add("lightning", 0x8ab8ff);
    public static Color Thunder { get; } = Add("thunder", 0xb9b2ff);
    public static Color Holy { get; } = Add("holy", 0xffd27a);
    public static Color Light { get; } = Add("light", 0xfff0c8);
    public static Color Life { get; } = Add("life", 0x7df0b4);
    public static Color Nature { get; } = Add("nature", 0x8fdc5e);
    public static Color Poison { get; } = Add("poison", 0xa9e34b);
    public static Color Water { get; } = Add("water", 0x6fc3ff);
    public static Color Wind { get; } = Add("wind", 0xd6f2ec);
    public static Color Earth { get; } = Add("earth", 0xcda56e);
    public static Color Shadow { get; } = Add("shadow", 0x9a5cff);
    public static Color Arcane { get; } = Add("arcane", 0xa58bff);
    public static Color Force { get; } = Add("force", 0xbfd4ff);
    public static Color Blood { get; } = Add("blood", 0xf2476a);
    public static Color Metal { get; } = Add("metal", 0xcfe0ff);
    public static Color Smoke { get; } = Add("smoke", 0x9c968f);
    public static Color Bone { get; } = Add("bone", 0xefe6cf);
    public static Color Moon { get; } = Add("moon", 0xdfe4ff);
    public static Color Rose { get; } = Add("rose", 0xff8fd8);

    // plain colours, chosen to glow
    public static Color White { get; } = Add("white", 0xffffff);
    public static Color Red { get; } = Add("red", 0xff4040);
    public static Color Orange { get; } = Add("orange", 0xff9a3c);
    public static Color Gold { get; } = Add("gold", 0xffd34d);
    public static Color Green { get; } = Add("green", 0x62e06a);
    public static Color Teal { get; } = Add("teal", 0x46e0c8);
    public static Color Blue { get; } = Add("blue", 0x40a0ff);
    public static Color Violet { get; } = Add("violet", 0xa060ff);
    public static Color Pink { get; } = Add("pink", 0xff7ad9);

    /// <summary>All of them by name.</summary>
    public static IReadOnlyDictionary<string, Color> All => Names;

    /// <summary><c>#rrggbb</c> or a name; null when it is neither.</summary>
    internal static Color? Read(string text)
    {
        if (Names.TryGetValue(text, out var named)) return named;
        return text.Length == 7 && text[0] == '#' && uint.TryParse(text.AsSpan(1), NumberStyles.AllowHexSpecifier, CultureInfo.InvariantCulture, out var v) ? Of(v) : null;
    }

    private static Color Add(string name, uint rgb) => Names[name] = Of(rgb);
    private static Color Of(uint rgb) => new((byte)(rgb >> 16), (byte)(rgb >> 8), (byte)rgb);
}
