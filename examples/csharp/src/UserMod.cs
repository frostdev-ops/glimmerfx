// SPDX-License-Identifier: MIT
using System.Numerics;
using GlimmerFX;
using Kiln;

namespace GlimmerFXUser;

/// <summary>What the library does for a mod, one command each.</summary>
public sealed class UserMod : Mod
{
    private readonly Dictionary<EntityId, FxPlay> _auras = [];

    public override void OnLoad()
    {
        // a sequence of your own, under your own name
        Fx.Add("glimmerfx-user:blessing", "ground-sigil size=0.4 speed=1.25 brightness=0.6", "hit-star up=1.3 at=500 tint=#ffd080", "aura-motes at=600 for=2000 up=0.9");

        Commands.Register("spark", ctx => Spark(ctx.Source.Player), CommandPermission.Admin, description: "one effect, blue, at half speed");
        Commands.Register("aura", ctx => Aura(ctx.Source.Player), CommandPermission.Admin, description: "a glow on you that breathes; again: it turns red and goes");
        Commands.Register("bless", ctx => Bless(ctx.Source.Player), CommandPermission.Admin, description: "a sequence that only you see");
        Commands.Register("throw", ctx => Throw(ctx.Source.Player), CommandPermission.Admin, description: "a bolt that flies 12 m and bursts");
    }

    // 1. One effect at a place, tinted, at half speed.
    internal static void Spark(EntityId player)
    {
        if (World.Position(player) is { } at) Fx.Play("hit-star", at, new() { Tint = FxTint.Blue, Speed = 0.5f, Up = 1 });
    }

    // 2. On a player or creature until it is stopped, and changed while it runs.
    internal void Aura(EntityId player)
    {
        if (_auras.Remove(player, out var on))
        {
            on.To(new() { Tint = FxTint.Blood }, over: TimeSpan.FromSeconds(1));
            on.Stop(fade: TimeSpan.FromSeconds(2));
            return;
        }
        _auras[player] = Fx.Play("aura-motes", player, new() { Tint = FxTint.Holy }).Pulse(new() { Brightness = 1.6f }, every: TimeSpan.FromSeconds(2));
    }

    // 3. A sequence plays like an effect. Only the player who asked for it sees this one.
    internal static void Bless(EntityId player) => Fx.Play("glimmerfx-user:blessing", player, new() { Only = [player] });

    // 4. A bolt that flies, then bursts, then tells you: what it does to somebody comes when it arrives.
    internal void Throw(EntityId player)
    {
        if (World.Transform(player) is not { } stand) return;
        var ahead = Vector3.Transform(Vector3.UnitZ * 12, stand.Rotation);
        var target = new WorldPosition(stand.Position.X + ahead.X, stand.Position.Y + 1, stand.Position.Z + ahead.Z);
        Fx.Fly("bolt-star tint=frost", player, target, metresPerSecond: 25, arc: 1)
            .Then(Fx.Pick("hit", "frost"))
            .Then(at => Log.Info($"arrived at {at.X:0}, {at.Y:0}, {at.Z:0}"));
    }

    // 5. Without the library's DLL, for a mod that works without the library too: Kiln's own call. Nothing is drawn where the library is missing.
    internal static void SparkWithoutTheDll(WorldPosition at) =>
        Vfx.PlayAt(VfxId.Named("glimmerfx", "hit-star"), at, parameters: new VfxParams().Set("color", new Color(64, 160, 255)).Set("speed", 0.5f));
}
