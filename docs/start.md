# Your first effect

This takes about five minutes. You need:

- Kiln 0.2.0-dev.33.28 or newer.
- GlimmerFX, the effect library, installed like any Kiln mod. See [For players and server owners](players.md).

## Without code

A berry that wraps you in green flames. Two small files.

1. Make the folder `kiln/mods/first-glow` in your game folder. On a dedicated server, make it in the server folder.
2. Save this in it as `kiln.mod.json`:

```json file=examples/first-glow/kiln.mod.json
{
  "id": "first-glow",
  "name": "First Glow",
  "version": "0.1.0",
  "apiVersion": "0.2",
  "side": "both",
  "clients": "mod",
  "dependencies": { "kiln": ">=0.2.0-dev.33.28", "glimmerfx": "^0.2" }
}
```

3. Save this as `blocks/glow.json`, next to it:

```jsonc file=examples/first-glow/blocks/glow.json
{
  "format": 1,
  "items": {
    "glow-berry": {
      "name": "Glow Berry",
      "description": "Eat it and green flames lick round you.",
      "feeds": "glow",
      "recipe": { "makes": 10, "needs": { "Material_T1_Twigs": 1 } }
    }
  },
  "statuses": {
    "glow": {
      "name": "Glow",
      "seconds": 20,
      "kind": "buff",
      // The effect. offset is sideways, up, ahead in metres: a block file starts at the feet.
      "vfx": { "name": "glimmerfx:aura-flame", "tint": "#60ff80", "offset": [0, 1, 0] }
    }
  }
}
```

4. Start the game. Open your own crafting menu, make Glow Berries from one twig, and eat one.

What the lines mean:

- `"glimmerfx": "^0.2"` says your mod needs the library. Without the library, Kiln does not load your mod and says why.
- `glimmerfx:aura-flame` is the effect. `glimmerfx:` is the library. The rest is the name of the effect.
- `tint` is the colour. `offset` moves the effect: sideways, up, ahead.
- The effect stays on you as long as the status lasts: 20 seconds here.

The [Bubble Berry](../examples/no-code) goes one step further: a bubble that pops.

## With C#

C# needs a project. Make one as Kiln's own guide says (`dotnet new kiln-mod`). Then:

1. The library's `.kiln` file is a zip. Take `GlimmerFX.dll` out of it and put it in a folder `lib` of your project.
2. Add this to the project file:

```xml
<PropertyGroup>
  <KilnServices>Chat;Vfx;World</KilnServices>
</PropertyGroup>
<ItemGroup>
  <KilnDependency Include="glimmerfx" Version="^0.2" />
  <Reference Include="lib/GlimmerFX.dll" Private="false" />
</ItemGroup>
```

`Private="false"` keeps the DLL out of your package. The library brings it.

3. This is the whole mod:

```csharp file=examples/first-effect/src/FirstMod.cs
using GlimmerFX;
using Kiln;

namespace FirstEffect;

public sealed class FirstMod : Mod
{
    public override void OnLoad() =>
        Commands.Register("boom", ctx => Fx.Play("hit-star tint=frost size=1.5", ctx.Source.Player), description: "a blue star on you");
}
```

4. Build it, install it, start the game and type `/boom` in the chat. A blue star flares on you.

The project is in [examples/first-effect](../examples/first-effect).

## Look at effects in the game

An admin can see every effect in the game without writing a mod. Type `/fx` in the chat.

A panel opens at the side. It shows every effect, sorted by place, and you can filter by place and element. 119 of the 135 have a picture; the 16 newest have a plain mark until theirs are made. Click one: the effect plays in the world, for you alone. Under the list you choose:

- where: in front of you, where you look, on you, or from you to where you look;
- the colour: a named one, or your own mix;
- size, speed, brightness, amount and height, in steps. The panel marks the values that look right.

**Keep playing** repeats it until **Stop**. **Walk** (F4) shrinks the panel to a small strip, so you can walk while the effect plays. In the strip, Left and Right go to another effect, Down plays it again and F4 brings the panel back.

**Take it along** writes the lines for a block file, C# and the contract into the log, the clipboard and the file `effects.txt` in the library's data folder. Copy them from there into your mod.

The same works by typing:

```chat
/fx hit-star
/fx tint=frost size=2
/fx next
/fx list aura
/fx info aura-flame
/fx hit-star there
/fx repeat on
/fx repeat off
/fx stop
```

- `/fx hit-star` plays one effect in front of you, for you alone.
- `/fx tint=frost size=2` changes the one you played last.
- `/fx next` goes to the next effect of the list.
- `/fx list aura` shows the effects with `aura` in their name or tags.
- `/fx info aura-flame` says what it is and what can be adjusted.
- `/fx stop` ends it.

At the end of a line you can say where: `ahead` (in front of you, as usual), `there` (where you look), `on me`, `line` (from you into the distance) or `line there`.

`/fx repeat on` plays it again and again while you change it. `/fx repeat off` ends that.

## Next

- [Every adjustment](adjust.md)
- [All of the C# interface](csharp.md)
- [Without the DLL: the contract](contract.md)
