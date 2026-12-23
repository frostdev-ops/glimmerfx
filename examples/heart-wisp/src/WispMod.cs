// SPDX-License-Identifier: MIT
using GlimmerFX;
using Kiln;

namespace HeartWisp;

/// <summary>/wisp: a small light circles you. Its colour shows your health, and it beats faster when you are hurt.</summary>
public sealed class WispMod : Mod
{
    // From well to badly hurt: from which share of health, the colour, seconds from one beat to the next.
    private static readonly (double Above, Color Tint, double Beat)[] Moods = [(0.6, FxTint.Teal, 2.4), (0.3, FxTint.Gold, 1.2), (-1, FxTint.Red, 0.6)];

    private sealed class Wisp(FxPlay light)
    {
        public readonly FxPlay Light = light;
        public int Mood = -1;
    }

    private readonly Dictionary<EntityId, Wisp> _wisps = [];

    public override void OnLoad()
    {
        Commands.Register("wisp", ctx => Toggle(ctx.Source.Player), description: "a light that circles you and shows your health; again: it goes");
        Context.Tick.Pre += OnTick;
    }

    private void Toggle(EntityId player)
    {
        if (_wisps.Remove(player, out var old)) old.Light.Stop(TimeSpan.FromSeconds(1));
        // side and spin together make it circle: 1.2 m away, a third of a turn a second
        else _wisps[player] = new(Fx.Play("orb-lamp size=2.5 side=1.2 up=0.4 spin=120 in=500", player));
    }

    private void OnTick(in TickInfo tick)
    {
        foreach (var (player, wisp) in _wisps.ToArray())
        {
            if (!wisp.Light.IsPlaying) { _wisps.Remove(player); continue; }     // the player left
            if (Combat.GetHealth(player) is not { Max: > 0 } health) continue;
            var share = (double)health.Current / health.Max;
            var mood = Array.FindIndex(Moods, m => share > m.Above);
            if (mood == wisp.Mood) continue;
            wisp.Mood = mood;
            wisp.Light.To(new() { Tint = Moods[mood].Tint }, over: TimeSpan.FromSeconds(1));
            wisp.Light.Pulse(new() { Size = 3.5f, Brightness = 2 }, every: TimeSpan.FromSeconds(Moods[mood].Beat));
        }
    }
}
