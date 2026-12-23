# Make an effect your own

The adjustments change one play. To change what an effect is made of, copy its file into your mod and edit the copy. The copy is a normal Kiln effect. Your mod then does not need the library for it.

## Copy it

1. Copy `mod/blocks/hit-star.json` to `blocks/my-star.json` in your mod.
2. Open it. Every `texture` and every `shader.file` it names is a file you need. Copy each to the same path in your mod. For this effect:

```text files
mod/blocks/hit-star.json
mod/vfx/flare.png
mod/vfx/glow.png
mod/vfx/stroke.png
mod/shaders/build/motion.spv
```

3. In your copy, rename the effect: the key under `vfx`.
4. The library, its pictures and its shaders are under the MIT licence. You may copy and change them. Keep the licence with what you copy.

The smallest effect has one layer:

```jsonc
{
  "format": 1,
  "vfx": {
    "my-star": {
      "particles": [
        { "burst": 1, "maxCount": 2, "lifetime": 0.4, "speed": 0, "size": [1.2, 3.6], "intensity": 4, "emissive": 1, "blend": "additive", "texture": "vfx/flare.png" }
      ],
      "light": { "color": "#ffd080", "radius": 8, "brightness": 6, "lifetime": 0.45, "fadeOut": 0.38 }
    }
  }
}
```

Play your copy with Kiln's own calls. In a block file, its name is `my-star`. In C#:

```csharp
using Kiln;

public sealed class MyStar : Mod
{
    public override void OnLoad() =>
        Commands.Register("mystar", ctx =>
        {
            if (World.Position(ctx.Source.Player) is { } at) Vfx.PlayAt(VfxId.Named("my-mod", "my-star"), at);
        });
}
```

`Fx` and the words of the library do not know your copy. Kiln's `tint`, `size`, `speed`, `brightness` and `count` work on it.

## What is in the file

- `particles` is a list of layers. Each layer sends out sprites: all at once with `burst`, or all the time with `rate`.
- `maxCount` is the most of a layer that live at once. When you raise `burst` or `rate`, raise `maxCount` too.
- `size`, `alpha` and others can be a list. The sprite goes through the values over its life.
- `light` is the glow on the ground and on walls.

Kiln's guide to effects explains every key.

## How the layers read tint, size and speed

The movement of most layers comes from the shaders of the library: `motion.hlsl` and its neighbours `motion-*.hlsl` in `mod/shaders`. A layer's `shader.file` says which one it uses. The eight numbers under `shader.constants` steer it. The first one picks the motion. What each motion does with the other seven is written at the top of its shader.

- `tint`: Kiln colours every sprite and the light with it. A flag on the motion number weakens it on the sprites, so that smoke stays grey: in `motion.hlsl`, +0.5 takes half of the tint and +0.25 a fifth. The other shaders list their own flags at the top. Layers with the colours of real fire (+0.0625) live only under a warm tint. Their grey twins (+0.03125) live under all other tints.
- `size`: Kiln and the shader scale the sprites and how far they go. On a line, the length comes from the two ends and `size` is only the thickness.
- `speed`: the shader makes each sprite live shorter or longer and move faster or slower. On a layer without the shader, Kiln only changes the speed it starts with.
- `brightness`: Kiln scales the colour of the sprites and the light.
- `count`: Kiln sends out more or fewer sprites, up to `maxCount`.

You only compile a shader when you change its `.hlsl` file. Kiln's guide says how.

Look at your effect by day and at night before you ship it.
