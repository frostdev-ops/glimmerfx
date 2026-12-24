// SPDX-License-Identifier: MIT
namespace GlimmerFX;

/// <summary>What the library knows about one effect or sequence.</summary>
public sealed record FxInfo
{
    internal FxInfo(string name) => Name = name;

    /// <summary>What you write to play it. A published name never changes.</summary>
    public string Name { get; }

    /// <summary>What it looks like, in one line.</summary>
    public string About { get; internal init; } = "";

    /// <summary><c>small</c> for what players do all the time, <c>strong</c> for a hit that matters, <c>event</c> for something rare and big.</summary>
    public string Class { get; internal init; } = "small";

    /// <summary>What it is for: <c>cast, bolt, hit, blast, wave, beam, cone, aura, ground, cloud, hole, column, sky, orb</c>. Empty for a sequence
    /// that does not say.</summary>
    public string Where { get; internal init; } = "";

    /// <summary><c>fire, frost, holy, ...</c>. The first says it best.</summary>
    public IReadOnlyList<string> Tags { get; internal init; } = [];

    /// <summary>How wide it is at size 1. A line is as thick as this.</summary>
    public float Metres { get; internal init; }

    /// <summary>How long one play lasts at speed 1. 0: it runs until you stop it.</summary>
    public float Seconds { get; internal init; }

    /// <summary>Runs until you stop it.</summary>
    public bool Loops => Seconds == 0;

    /// <summary>How many seconds the last of it is still seen after <see cref="FxPlay.Stop"/>.</summary>
    public float Fade { get; internal init; }

    /// <summary>Made to go from one point to another: <see cref="Fx.Line"/>.</summary>
    public bool Line { get; internal init; }

    /// <summary>Burns in the real colours of fire until you tint it. A warm tint only shifts them, <see cref="FxTint.White"/> makes a pale fire. A block file
    /// and Kiln's own calls have to say the colour themselves: <see cref="FxTint.Fire"/>.</summary>
    public bool Fire { get; internal init; }

    /// <summary>Where an adjustment looks right, by its word. An adjustment that is not there looks right everywhere.</summary>
    public IReadOnlyDictionary<string, FxRange> Ranges { get; internal init; } = new Dictionary<string, FxRange>();

    /// <summary>For a sequence: its effects, one line each. Empty for a single effect.</summary>
    public IReadOnlyList<string> Steps { get; internal init; } = [];

    /// <summary>A loop that keeps as many sprites as it has, however fast it plays.</summary>
    internal bool Steady { get; init; }
    // Some effects are made standing up and have to be laid flat: degrees.
    internal float Pitch { get; init; }
    /// <summary>How high over the feet it belongs when it plays on somebody; null: what its <see cref="Where"/> says.</summary>
    internal float? Up { get; init; }
    /// <summary>A sequence, ready to play: groups that come one after the other.</summary>
    internal FxStep[][]? Groups { get; init; }
    /// <summary>The mod that added it; null: it is the library's own.</summary>
    internal string? Owner { get; init; }
    /// <summary>The load of that mod that added it.</summary>
    internal object? Load { get; init; }
    /// <summary>The block that draws it: the library's, or for <c>my-mod:slash</c> the mod's own.</summary>
    internal Kiln.VfxId Block => Name.IndexOf(':') is var cut and > 0 ? Kiln.VfxId.Named(Name[..cut], Name[(cut + 1)..]) : Kiln.VfxId.Named(Fx.ModId, Name);
}

/// <summary>Where an adjustment looks right. Nothing stops you from going past it.</summary>
/// <param name="From">The lowest value.</param>
/// <param name="To">The highest value.</param>
/// <param name="Only">These values alone, when there are any.</param>
/// <param name="Why">When it does nothing on this effect: the reason.</param>
public sealed record FxRange(float From, float To, IReadOnlyList<float> Only, string? Why)
{
    /// <summary>In words: <c>0.5 to 2</c>, <c>1, 2 or 3</c>.</summary>
    public override string ToString() => FormattableString.Invariant(Why != null ? $"no use here: {Why}" : Only.Count > 0 ? (FormattableString)$"only {string.Join(", ", Only.Select(o => o.ToString(System.Globalization.CultureInfo.InvariantCulture)))}" : $"{From} to {To}");
}
