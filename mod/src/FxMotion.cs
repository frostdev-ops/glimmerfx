// SPDX-License-Identifier: MIT
using Kiln;

namespace GlimmerFX;

/// <summary>A motion of your own for a whole effect: keys on a time line. A key says "at this moment, be like this", and the library goes from one key to
/// the next by itself. Add one with <see cref="Fx.AddMotion"/> and write <c>motion=my-mod:swoop</c> behind an effect, or give it to a running play with
/// <see cref="FxPlay.Move(FxMotion)"/>. The Effect Builder makes these for you.</summary>
/// <remarks><c>At</c> is in milliseconds after the step began, at speed 1; a faster play runs through the keys faster. Keys of a track are in the order of
/// their time, no two at one time, at most 32. Before its first key a track has that key's value, after its last one the last. A track you leave out changes
/// nothing. A motion does not make an effect last longer.</remarks>
public sealed record FxMotion
{
    /// <summary>The way: metres from where the step stands, turned with where the play looks.</summary>
    public IReadOnlyList<FxPlaceKey> Place { get; init; } = [];

    /// <summary>The way goes through its keys in a curve, not in straight lines.</summary>
    public bool Curved { get; init; }

    /// <summary>Degrees added to the step's own turn.</summary>
    public IReadOnlyList<FxTurnKey> Turn { get; init; } = [];

    /// <summary>Times the step's size.</summary>
    public IReadOnlyList<FxKey> Size { get; init; } = [];

    /// <summary>Times the step's brightness.</summary>
    public IReadOnlyList<FxKey> Brightness { get; init; } = [];

    /// <summary>Times the step's number of sprites.</summary>
    public IReadOnlyList<FxKey> Count { get; init; } = [];

    /// <summary>Colours in the place of the step's own. A tint you ask for the whole play still wins.</summary>
    public IReadOnlyList<FxTintKey> Tint { get; init; } = [];

    /// <summary>Begins again after its last key.</summary>
    public bool Loop { get; init; }
}

/// <summary>One key of a motion's way: <paramref name="At"/> milliseconds after the step began it stands this far from its place.</summary>
/// <param name="At">Milliseconds.</param>
/// <param name="Side">Metres to the right.</param>
/// <param name="Up">Metres up.</param>
/// <param name="Ahead">Metres ahead.</param>
/// <param name="Ease">How it goes on to the next key.</param>
public readonly record struct FxPlaceKey(double At, double Side, double Up, double Ahead, FxEase Ease = FxEase.Linear);

/// <summary>One key of a motion's turn.</summary>
/// <param name="At">Milliseconds.</param>
/// <param name="Yaw">Degrees to the right.</param>
/// <param name="Pitch">Degrees up.</param>
/// <param name="Ease">How it goes on to the next key.</param>
public readonly record struct FxTurnKey(double At, double Yaw, double Pitch, FxEase Ease = FxEase.Linear);

/// <summary>One key of a motion's size, brightness or number of sprites.</summary>
/// <param name="At">Milliseconds.</param>
/// <param name="To">The factor on the step's own value: 1 leaves it as it is.</param>
/// <param name="Ease">How it goes on to the next key.</param>
public readonly record struct FxKey(double At, double To, FxEase Ease = FxEase.Linear);

/// <summary>One key of a motion's colour.</summary>
/// <param name="At">Milliseconds.</param>
/// <param name="To">The colour.</param>
/// <param name="Ease">How it goes on to the next key.</param>
public readonly record struct FxTintKey(double At, Color To, FxEase Ease = FxEase.Linear);
