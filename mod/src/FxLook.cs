// SPDX-License-Identifier: MIT
using System.Numerics;
using Kiln;

namespace GlimmerFX;

/// <summary>What is different about one play. Leave out what stays as it is.</summary>
public sealed record FxLook
{
    /// <summary>Colours the whole effect. The effects are white and grey, so the tint is the colour you see. <see cref="FxTint"/> has named ones. A sequence
    /// with a name comes in colours of its own, and what burns (<see cref="FxInfo.Fire"/>) in those of fire; a tint takes their place in all of it,
    /// <see cref="FxTint.White"/> too.</summary>
    public Color? Tint { get; init; }

    /// <summary>1 is the natural size (<see cref="FxInfo.Metres"/>). For a line it is the thickness.</summary>
    public float? Size { get; init; }

    /// <summary>1 is normal, 0.5 takes twice as long. Not below 0.05. It is the effect's own pace: what you count in seconds, like <see cref="Lifetime"/>
    /// or <see cref="FadeOut"/>, stays as you say.</summary>
    public float? Speed { get; init; }

    /// <summary>How bright it is, its light on the ground included.</summary>
    public float? Brightness { get; init; }

    /// <summary>How many sprites. Kiln up to 0.2.0-dev.33.27 leaves out layers that are a single picture below 0.5.</summary>
    public float? Count { get; init; }

    /// <summary>Where it looks; <see cref="Fx.Towards(Vector3)"/> makes one. Effects that lie on the ground lie flat without it.</summary>
    public Quaternion? Turn { get; init; }

    /// <summary>Degrees to the right, on top of <see cref="Turn"/>.</summary>
    public float? Yaw { get; init; }

    /// <summary>Degrees up, on top of <see cref="Turn"/>.</summary>
    public float? Pitch { get; init; }

    /// <summary>Degrees a second to the right while it plays. With <see cref="Ahead"/> or <see cref="Side"/> it circles. A line turns about itself.</summary>
    public float? Spin { get; init; }

    /// <summary>Metres above the place.</summary>
    public float? Up { get; init; }

    /// <summary>Metres ahead of the place, where the play looks.</summary>
    public float? Ahead { get; init; }

    /// <summary>Metres to the right of the place.</summary>
    public float? Side { get; init; }

    /// <summary>Starts this much later. For the start alone: a change of what plays leaves it out.</summary>
    public TimeSpan? Delay { get; init; }

    /// <summary>Ends it after this long, counted from its start. Without it an effect plays once, and a looped one runs until
    /// <see cref="FxPlay.Stop"/>.</summary>
    public TimeSpan? Lifetime { get; init; }

    /// <summary>Comes up over this long. For the start alone.</summary>
    public TimeSpan? FadeIn { get; init; }

    /// <summary>Goes out over this long, before its end and on <see cref="FxPlay.Stop"/>.</summary>
    public TimeSpan? FadeOut { get; init; }

    /// <summary>For a server's code: how far away players still see it, in metres. 120 without it; below 0 everybody sees it.</summary>
    public float? Radius { get; init; }

    /// <summary>For a server's code: only these players see it.</summary>
    public IReadOnlyCollection<EntityId>? Only { get; init; }

    /// <summary>For a server's code: everybody sees it but these players.</summary>
    public IReadOnlyCollection<EntityId>? Except { get; init; }

    /// <summary>Reads the words of a text, for looks out of your config: <c>FxLook.From("tint=frost size=2")</c>. A wrong word is left out, and the
    /// log says so.</summary>
    public static FxLook From(string words)
    {
        var wrong = new List<string>();
        var look = Words.Step("", words ?? "", WordUse.Look | WordUse.Start, wrong).Look;
        Fx.Say(wrong);
        return look;
    }

    /// <summary>This look with everything <paramref name="over"/> names in its place.</summary>
    internal FxLook With(FxLook? over) => over is null ? this : new()
    {
        Tint = over.Tint ?? Tint,
        Size = over.Size ?? Size,
        Speed = over.Speed ?? Speed,
        Brightness = over.Brightness ?? Brightness,
        Count = over.Count ?? Count,
        Turn = over.Turn ?? Turn,
        Yaw = over.Yaw ?? Yaw,
        Pitch = over.Pitch ?? Pitch,
        Spin = over.Spin ?? Spin,
        Up = over.Up ?? Up,
        Ahead = over.Ahead ?? Ahead,
        Side = over.Side ?? Side,
        Delay = over.Delay ?? Delay,
        Lifetime = over.Lifetime ?? Lifetime,
        FadeIn = over.FadeIn ?? FadeIn,
        FadeOut = over.FadeOut ?? FadeOut,
        Radius = over.Radius ?? Radius,
        Only = over.Only ?? Only,
        Except = over.Except ?? Except,
    };
}

/// <summary>How a gradual change runs.</summary>
public enum FxEase
{
    /// <summary>The same speed all the way.</summary>
    Linear,
    /// <summary>Starts and ends gently.</summary>
    Soft,
    /// <summary>Starts gently.</summary>
    In,
    /// <summary>Ends gently.</summary>
    Out,
}
