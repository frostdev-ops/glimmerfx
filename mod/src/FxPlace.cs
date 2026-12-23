// SPDX-License-Identifier: MIT
using System.Numerics;
using Kiln;

namespace GlimmerFX;

/// <summary>Where something plays. A <see cref="WorldPosition"/> and an <see cref="EntityId"/> turn into one by themselves; <see cref="Fx.On"/> says
/// more about somebody.</summary>
public readonly struct FxPlace
{
    internal readonly WorldPosition At;
    internal readonly EntityId Who;
    internal readonly Slot? Slot;
    internal readonly Vector3 Offset;       // side, up, ahead
    private readonly bool _given;

    internal FxPlace(WorldPosition at) => (At, _given) = (at, double.IsFinite(at.X + at.Y + at.Z));
    internal FxPlace(EntityId who, Slot? slot, Vector3 offset) => (Who, Slot, Offset, _given) = (who, slot, offset, !who.IsNone);

    /// <summary>A place in the world.</summary>
    public static implicit operator FxPlace(WorldPosition at) => new(at);

    /// <summary>On a player or creature, where the effect belongs.</summary>
    public static implicit operator FxPlace(EntityId who) => new(who, null, default);

    /// <summary>Neither a place nor somebody: <c>default</c>, or <see cref="EntityId.None"/>.</summary>
    internal bool Nowhere => !_given;
}
