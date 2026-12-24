// SPDX-License-Identifier: MIT
namespace GlimmerFX;

/// <summary>What the library has to know about an effect of your own, for <see cref="Fx.AddEffect"/>. The block, its pictures and its shaders stay in
/// your mod; the library only plays it.</summary>
public sealed record FxEffect
{
    /// <summary>How long one play lasts at speed 1, as long as your block makes it. 0: it runs until it is stopped.</summary>
    public double Seconds { get; init; }

    /// <summary>What it is for, one of the words of <see cref="FxInfo.Where"/> (<c>cast, bolt, hit, aura, ...</c>): it decides where the effect goes on a
    /// body. Empty: at the feet.</summary>
    public string Where { get; init; } = "";

    /// <summary>Metres above the feet when it plays on somebody; null: what <see cref="Where"/> says.</summary>
    public double? Up { get; init; }

    /// <summary>It lies along a line of 10 metres ahead of its place and goes from one point to another, as the library's beams do. Null: a
    /// <c>beam</c> does, the others do not.</summary>
    public bool? Line { get; init; }

    /// <summary>Its block has the two sets of layers of a fire, so it needs the colour of fire while nobody asks for a tint.</summary>
    public bool Fire { get; init; }

    /// <summary>Degrees up the library turns it when it plays it, for a block that was made standing up.</summary>
    public double Pitch { get; init; }

    /// <summary>How wide it is at size 1, in metres.</summary>
    public double Metres { get; init; } = 1;

    /// <summary>How many seconds the last of it is still seen after <see cref="FxPlay.Stop"/>.</summary>
    public double Fade { get; init; }

    /// <summary>For a loop: a play at another speed asks for no more and no fewer sprites. Say it when no layer has a shader, for then speed does not
    /// change how long a sprite lives. False: a loop at half the speed asks for half as many, because each of them stays twice as long.</summary>
    public bool Steady { get; init; }

    /// <summary>What it looks like, in one line, for <c>/fx</c>.</summary>
    public string About { get; init; } = "";
}
