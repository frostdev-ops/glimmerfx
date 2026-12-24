# Your own pictures and motion

GlimmerFX plays effects that you make yourself, with your own pictures, and it moves any effect the way your keyframes say. A keyframe says: at this moment, be like this. The way from one keyframe to the next is worked out for you.

All of this came with GlimmerFX 0.1.1. Ask for `"glimmerfx": "^0.1.1"` in your `kiln.mod.json`, or `<KilnDependency Include="glimmerfx" Version="^0.1.1" />` in your project file. With `^0.1` Kiln would load your mod beside 0.1.0 too, which cannot play it.

- [With the Effect Builder](#with-the-effect-builder)
- [A whole example](#a-whole-example)
- [Your effect beside ours](#your-effect-beside-ours)
- [Motions](#motions)
- [The file](#the-file)
- [Copy one of ours and change it](#copy-one-of-ours-and-change-it)

## With the Effect Builder

The [Effect Builder](https://frostdev.io/kiln/effect-builder) runs in your browser and writes all the files. Bring in your pictures, give a sprite or a whole effect its keyframes, and download the files for your mod. Then:

1. Copy the folders from the download into your mod, beside `kiln.mod.json`.
2. Add these lines to your project file. Kiln takes `blocks`, `vfx` and `shaders` into your mod by itself, but `glimmer` only when you say so:

```xml
<ItemGroup>
  <None Update="glimmer/**" CopyToOutputDirectory="PreserveNewest" />
</ItemGroup>
```

3. Read the file once, when your mod loads: `Fx.AddFile("glimmer/my-effect.json");`, with the name the download has.
4. Play it by its name, with your mod's id in front: `Fx.Play("my-mod:my-effect", player);`.

Without the DLL, the [contract](contract.md) has `addFile` for step 3.

## A whole example

[Moonblade](../examples/moonblade) is a small mod with a picture of its own, a keyframed layer and a motion. `/moonblade` sweeps a crescent across you, sends a second one up and ends in a star of ours.

```text files
examples/moonblade/vfx/crescent.png
examples/moonblade/blocks/crescent.json
examples/moonblade/shaders/build/crescent-keys.spv
examples/moonblade/glimmer/moonblade.json
examples/moonblade/src/MoonbladeMod.cs
examples/moonblade/Moonblade.csproj
```

The whole C#:

```csharp file=examples/moonblade/src/MoonbladeMod.cs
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
```

What the library reads, `glimmer/moonblade.json`:

```json file=examples/moonblade/glimmer/moonblade.json
{
  "glimmerfx": 1,
  "effects": {
    "crescent": { "seconds": 0.6, "where": "hit", "up": 1.2, "metres": 2.4, "about": "a blue crescent that sweeps across" }
  },
  "motions": {
    "rise": {
      "place": [{ "at": 0, "to": [0, -0.4, 0], "ease": "out" }, { "at": 500, "to": [0, 1.4, 1.2] }],
      "size": [{ "at": 0, "to": 0.7, "ease": "soft" }, { "at": 500, "to": 1.4 }]
    }
  },
  "sequences": {
    "strike": [
      "cast-spark tint=frost",
      "crescent at=150",
      "crescent motion=rise yaw=25 at=400",
      "hit-star tint=frost size=0.7 up=2.6 ahead=1.2 at=900"
    ]
  }
}
```

The block is a normal Kiln effect:

```json file=examples/moonblade/blocks/crescent.json
{
  "$schema": "https://raw.githubusercontent.com/frostdev-ops/kiln/main/schema/kiln-blocks.schema.json",
  "format": 1,
  // One crescent. Its way, turn, size, fade and colour over its short life are keyframes, written into the shader module.
  // The number under "constants" is the burst.
  "vfx": {
    "crescent": {
      "particles": [
        {"burst": 1, "maxCount": 4, "lifetime": 0.5, "speed": 0, "size": 2.4, "intensity": 3.5, "emissive": 1, "blend": "additive", "texture": "vfx/crescent.png", "sampler": "clamp", "depthFade": 0.4,
          "shader": {"file": "shaders/build/crescent-keys.spv", "constants": [1]}}
      ],
      "light": {"color": "#9fd8ff", "radius": 6, "brightness": 4, "lifetime": 0.5, "fadeOut": 0.3}
    }
  }
}
```

The crescent sweeps, turns, grows, fades and turns blue because of `crescent-keys.spv`. It is a copy of the library's keyframe module, `mod/shaders/motion-keys.hlsl`, with those keys written into it. The Effect Builder writes such a copy for every layer you give keyframes. The first number under `constants` is the layer's `burst`. A second number, `1`, makes the sprites of a layer with `"align": "velocity"` look along their keyframed way.

## Your effect beside ours

The library has to know a few things about your effect: how long it takes and what it is for. Say it in the file, or in C#:

```csharp
Fx.AddEffect("my-mod:slash", new() { Seconds = 0.8, Where = "hit", Up = 1.2 });
Fx.Play("my-mod:slash tint=frost size=1.5", player);
```

`my-mod:slash` is the effect `slash` in a block file of the mod `my-mod`. From then on it plays like one of ours: with every word, in [sequences](sequences.md), along a line, through the contract and in `/fx`. Your block, pictures and shaders stay in your mod.

| key in the file | in `FxEffect` | what it says |
| --- | --- | --- |
| `seconds` | `Seconds` | how long one play lasts, as your block makes it. 0: until it is stopped. Needed |
| `where` | `Where` | what it is for: `cast`, `bolt`, `hit`, `blast`, `wave`, `beam`, `cone`, `aura`, `ground`, `cloud`, `hole`, `column`, `sky` or `orb`. It decides where it goes on a body |
| `up` | `Up` | metres above the feet when it plays on somebody |
| `line` | `Line` | it goes from one point to another, like a beam. A `beam` does without saying |
| `fire` | `Fire` | its block has the two sets of layers of our fires, so it wears the colour of fire until a tint is asked for |
| `pitch` | `Pitch` | degrees up, for a block that was made standing up |
| `metres` | `Metres` | how wide it is at size 1 |
| `fade` | `Fade` | how many seconds the last of it is still seen after a stop |
| `steady` | `Steady` | for a loop without any shader in its layers: it keeps its number of sprites at any `speed`. Without it, a loop at half the speed sends out half as many, because the sprites of our shaders then live twice as long |
| `about` | `About` | one line for `/fx` |

## Motions

A motion moves a whole effect, ours or yours: where it is, how it is turned, how large, bright and full it is, and its colour. Put `motion=` and its name behind an effect:

```csharp
Fx.AddMotion("my-mod:swoop", new()
{
    Place = [new(0, 0, 0, 0, FxEase.Soft), new(400, 0, 1.5, 2)],     // milliseconds, side, up, ahead
    Size = [new(0, 0.8), new(400, 1.2)],
    Curved = true,
});
Fx.Play("hit-star motion=my-mod:swoop", player);
```

In a file the same keys look like this:

```json glimmer
{
  "glimmerfx": 1,
  "motions": {
    "rise-and-turn": {
      "place": [{ "at": 0, "to": [0, 0, 0], "ease": "soft" }, { "at": 600, "to": [0, 1.5, 0] }],
      "turn": [{ "at": 0, "to": [0, 0] }, { "at": 600, "to": [180, 0] }],
      "size": [{ "at": 0, "to": 0.6, "ease": "out" }, { "at": 300, "to": 1.2, "ease": "in" }, { "at": 600, "to": 0.6 }],
      "brightness": [{ "at": 0, "to": 1 }, { "at": 300, "to": 2 }, { "at": 600, "to": 1 }],
      "count": [{ "at": 0, "to": 1 }, { "at": 600, "to": 0.5 }],
      "tint": [{ "at": 0, "to": "white", "ease": "hold" }, { "at": 300, "to": "#40a0ff" }],
      "loop": true
    }
  }
}
```

| track | `to` | what it does |
| --- | --- | --- |
| `place` | `[side, up, ahead]` in metres, up to 64 | added to where the effect stands, turned with where the play looks. The words `size`, `yaw`, `pitch` and `spin` of the effect leave it as it is |
| `turn` | `[yaw, pitch]` in degrees | added to the effect's turn |
| `size`, `brightness`, `count` | 0 to 16; 1 leaves it as it is | times the effect's own |
| `tint` | a colour: `"#40a0ff"` or `"frost"` | instead of the effect's colour. A tint asked for the whole play still wins |

- `at` is in milliseconds after the effect began. A track has up to 32 keys, in the order of their times. A track you leave out changes nothing.
- At `size` 0 the effect is not seen. It comes back when its size grows again.
- `ease` says how it goes from this key to the next: `line` evenly (when you say nothing), `soft` slowly at both ends, `in` slowly at first, `out` slowly at last, `hold` not at all until the next key is there. In C# they are `FxEase`.
- `curved` leads the way through its keys in a curve. `loop` begins again after the last key.
- `speed=2` runs the keys twice as fast. A motion does not make an effect last longer.
- A play on somebody follows them while it moves.

Give a running play a motion with `Move`:

```csharp
var motes = Fx.Play("aura-motes for=6000", player);
motes.Move(new FxMotion { Place = [new(0, 0, 0, 0), new(1000, 0, 1, 0)] });
```

Give a short effect its motion when you play it: one that already plays on somebody cannot be moved any more. On a beam or a flight the way moves it beside its line, and `turn` is not used. In a client's code a path on somebody goes to +Z, because Kiln cannot tell a client yet where somebody looks. Give the play a `Turn` there.

On a server, everybody near sees the same motion, and so does somebody who comes near while it runs.

## The file

`Fx.AddFile("glimmer/my-effect.json")` reads one file of your mod. It holds up to four things:

- `"glimmerfx": 1`: the form of the file. Needed.
- `effects`: what the library has to know about your effects, as in the table above. The names are the ones in your block files.
- `motions`: your motions.
- `sequences`: names for [lists of lines](sequences.md), such as `"strike": ["cast-spark", "crescent at=150"]`.

Write names without your mod's id: every name in the file gets it. A name of the file wins over one of ours inside the file. When something is wrong, the log says where, such as `motions.rise.place[1].ease`, and what would be right, and `AddFile` gives false. The rest of the file is read all the same. A file is text in UTF-8, at most 1 MB, and has at most 256 names of each kind. A sequence has at most 64 lines.

When your mod is loaded again, what it adds takes the place of what it added before. When it is unloaded, it is gone.

## Copy one of ours and change it

The adjustments change one play. To change what an effect is made of, copy its file into your mod and edit the copy. The copy is a normal Kiln effect. Your mod then does not need the library for it.

### Copy it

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

Kiln's `tint`, `size`, `speed`, `brightness` and `count` work on your copy. To play it with `Fx` and the words of the library too, [tell the library about it](#your-effect-beside-ours).

### What is in the file

- `particles` is a list of layers. Each layer sends out sprites: all at once with `burst`, or all the time with `rate`.
- `maxCount` is the most of a layer that live at once. When you raise `burst` or `rate`, raise `maxCount` too.
- `size`, `alpha` and others can be a list. The sprite goes through the values over its life.
- `light` is the glow on the ground and on walls.

Kiln's guide to effects explains every key.

### How the layers read tint, size and speed

The movement of most layers comes from the shaders of the library: `motion.hlsl` and its neighbours `motion-*.hlsl` in `mod/shaders`. A layer's `shader.file` says which one it uses. The eight numbers under `shader.constants` steer it. The first one picks the motion. What each motion does with the other seven is written at the top of its shader.

- `tint`: Kiln colours every sprite and the light with it. A flag on the motion number weakens it on the sprites, so that smoke stays grey: in `motion.hlsl`, +0.5 takes half of the tint and +0.25 a fifth. The other shaders list their own flags at the top. Layers with the colours of real fire (+0.0625) live only under a warm tint. Their grey twins (+0.03125) live under all other tints.
- `size`: Kiln and the shader scale the sprites and how far they go. On a line, the length comes from the two ends and `size` is only the thickness.
- `speed`: the shader makes each sprite live shorter or longer and move faster or slower. On a layer without the shader, Kiln only changes the speed it starts with.
- `brightness`: Kiln scales the colour of the sprites and the light.
- `count`: Kiln sends out more or fewer sprites, up to `maxCount`.

You only compile a shader when you change its `.hlsl` file. Kiln's guide says how.

Look at your effect by day and at night before you ship it.
