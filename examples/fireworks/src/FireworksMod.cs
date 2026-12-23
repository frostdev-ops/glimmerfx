// SPDX-License-Identifier: MIT
using System.Numerics;
using GlimmerFX;
using Kiln;

namespace Fireworks;

/// <summary>/firework: a rocket goes up ahead of you and bursts. /firework show: eight of them.</summary>
public sealed class FireworksMod : Mod
{
    private static readonly string[] Colours = ["red", "gold", "green", "blue", "violet", "pink"];

    public override void OnLoad()
    {
        // One firework is one sequence. ">" means: then, where the first ended. ";" means: at the same time.
        foreach (var colour in Colours)
            Fx.Add($"fireworks:{colour}", $"bolt-comet tint={colour} fly=22 > hit-star tint={colour} size=3; hit-spark tint=gold size=2 at=250");
        Commands.Register("firework", ctx => Launch(ctx.Source.Player, ctx.ArgText.Trim()), usage: "[red|gold|green|blue|violet|pink|show]", description: "a firework ahead of you");
    }

    private static void Launch(EntityId player, string what)
    {
        if (World.Transform(player) is not { } stand) return;
        var ahead = Vector3.Transform(Vector3.UnitZ, stand.Rotation) with { Y = 0 };
        var here = stand.Position;
        var ground = new WorldPosition(here.X + ahead.X * 20, here.Y, here.Z + ahead.Z * 20);
        if (what != "show")
        {
            One(ground, Colours.Contains(what) ? what : Colours[Random.Shared.Next(Colours.Length)], at: 0);
            return;
        }
        for (var i = 0; i < 8; i++)
        {
            var beside = new WorldPosition(ground.X + Random.Shared.Next(-9, 10), ground.Y, ground.Z + Random.Shared.Next(-9, 10));
            One(beside, Colours[i % Colours.Length], at: i * 350);
        }
    }

    // A sequence that flies goes from one place to another, like a beam. "at" holds it back, in milliseconds.
    private static void One(WorldPosition ground, string colour, int at) =>
        Fx.Line($"fireworks:{colour} at={at}", ground, ground with { Y = ground.Y + 14 + Random.Shared.Next(5) });
}
