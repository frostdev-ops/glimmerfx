// SPDX-License-Identifier: MIT
using GlimmerFX;
using Kiln;

namespace FirstEffect;

public sealed class FirstMod : Mod
{
    public override void OnLoad() =>
        Commands.Register("boom", ctx => Fx.Play("hit-star tint=frost size=1.5", ctx.Source.Player), description: "a blue star on you");
}
