// SPDX-License-Identifier: MIT
using GlimmerFX;
using Kiln;

namespace Moonblade;

/// <summary>/moonblade: a crescent of this mod's own, in one sequence with effects of the library.</summary>
public sealed class MoonbladeMod : Mod
{
    public override void OnLoad()
    {
        // The file names the effect of blocks/crescent.json, a motion and a sequence. Each name gets "moonblade:" in front.
        Fx.AddFile("glimmer/moonblade.json");
        Commands.Register("moonblade", ctx => Fx.Play("moonblade:strike", ctx.Source.Player), description: "a crescent sweeps and rises");
    }
}
