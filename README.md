# GlimmerFX

![GlimmerFX: 135 visual effects for your Enshrouded mods, a Kiln library. An open chest pours out streams of fire, frost, leaves and water.](art/page/nexus_banner_1920x480.png)

**135 visual effects for Enshrouded mods, ready to play, recolour and combine**, as a [Kiln](https://github.com/frostdev-ops/kiln) library mod.

**[Download GlimmerFX on Nexus Mods](https://www.nexusmods.com/enshrouded/mods/559)**

[Guide](docs/start.md) · [Effect Builder](https://frostdev.io/kiln/effect-builder) · [All effects](PIECES.md) · [Examples](#examples) · [Get Kiln](https://frostdev.io/kiln) · [Kiln Discord](https://discord.gg/7pjr8SMTfU)

![A stone hall at night. Spikes of ice stand up from the floor, a black sphere with a violet glow opens, a point of light flies on two twisting threads and a ball of fire bursts.](art/page/title.gif)

## Did another mod send you here?

Then you are in the right place. That mod shows its magic with GlimmerFX. Install GlimmerFX like any other Kiln mod, on the server and on every player's PC ([how](#installing)), and you are done. On its own it adds nothing to your game.

## Quick start for mod makers

Your spell hits. Your shrine wakes up. Your boss slams the ground. Your mod names an effect, says which colour and how big, and it plays for everyone nearby. It works from a block file, from C# and through Kiln's library contract.

Want to see it first? The [Effect Builder](https://frostdev.io/kiln/effect-builder) runs in your browser: put effects together, change their colour, size and timing, bring your own pictures, give them keyframes, and download the files for your mod.

First put `"glimmerfx": "^0.1"` under `dependencies` in your `kiln.mod.json`. Then take one of the three ways.

### A block file, no code

A berry that wraps you in green flames. Save this as `blocks/glow.json` in your mod:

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

With its [manifest](examples/first-glow/kiln.mod.json) this is a whole mod. [Your first effect](docs/start.md) takes you through it in five minutes.

### C#

Take `GlimmerFX.dll` out of the library's `.kiln` file (it is a zip), put it in a folder `lib` of your project and add this to the project file:

```xml
<PropertyGroup>
  <KilnServices>Chat;Vfx;World</KilnServices>
</PropertyGroup>
<ItemGroup>
  <KilnDependency Include="glimmerfx" Version="^0.1" />
  <Reference Include="lib/GlimmerFX.dll" Private="false" />
</ItemGroup>
```

Then one line plays an effect:

```csharp
Fx.Play("hit-star tint=frost size=1.5", target);
```

This is the fullest way: beams between creatures, bolts that fly and burst, changes while an effect plays, sequences of your own. See [the C# interface](docs/csharp.md).

### The contract, without the DLL

When your mod should build without the library's DLL, use Kiln's library contract. Take it out of the package with `kiln library add glimmerfx-0.1.1.kiln --out glimmerfx.contract.json`. Bind a member once:

```csharp from=docs/contract.md
_playOn = Context.Libraries.Bind(Effects.Server.PlayOn);
```

Then call it from your mod's tick:

```csharp from=docs/contract.md
var reply = _playOn.TryCall(world, ("hit-star tint=frost", who.Value));
```

Your manifest names each member that you call. [The contract](docs/contract.md) has the whole setup.

## Any colour, any size, any pace

![Six glowing swords over rune circles, each in another colour: pale blue, blue, violet, pink, orange and gold.](art/page/tints.gif)

![Six balls of blue fire side by side, labelled size 0.5, size 1.45, speed 0.35, speed 2, count 0.5 and count 3.](art/page/adjust.gif)

Most effects are made in white and grey, so your colour is the colour you see. What burns has the colours of real fire until you give it another one; only a block file has to name them, as `"tint": "#ff7a2e"`. Change what you need and leave the rest.

- **Colour:** 31 names such as `frost`, `holy`, `poison` and `shadow`, or any `#rrggbb`.
- **Size, speed, brightness, amount:** a spark on a fingertip or a blast as wide as a house, from the same effect.
- **Place:** on the ground, on a hand, over a head, or between two creatures while both of them move.
- **While it plays:** fade it, pulse it, turn a golden glow blood red over two seconds, stop it when the buff ends.

```csharp
var aura = Fx.Play("aura-motes tint=holy", player);
aura.To(new() { Tint = FxTint.Blood }, over: TimeSpan.FromSeconds(2));
```

Not every effect looks right with every value. Each one knows its own limits: `/fx info hit-star` and the panel in the game show which values look right. See [every adjustment](docs/adjust.md).

## What is inside

135 effects and 19 ready sequences. 42 of the effects run until you stop them, the others play once.

![Twelve of the effects at night, each with a tint](docs/effects.jpg)

The films here come from the project's own preview tool. It runs the same shaders as the mod, in a hall built for the films and not in the game. Light and fog in the game make some difference.

<table>
<tr>
<td width="50%" valign="top">
<img src="art/page/fire.gif" width="100%" alt="A figure throws a long cloud of orange fire that burns out, and a small flame gathers in its hand again.">
<br><b>Fire and embers.</b> Darts, fireballs, breath, burning ground, a wall of flames six metres long.
<br><code>blast-flame</code> <code>cone-flame</code> <code>orb-sun</code>
</td>
<td width="50%" valign="top">
<img src="art/page/frost.gif" width="100%" alt="Long needles of ice burst out of the floor and leave a ring of spikes on a frozen patch.">
<br><b>Frost.</b> Shards, spikes, cold breath, a floor that freezes over, hail.
<br><code>blast-frost</code> <code>ground-frost</code> <code>sky-hail</code>
</td>
</tr>
<tr>
<td width="50%" valign="top">
<img src="art/page/storm.gif" width="100%" alt="Forked lightning bursts round a figure, arcs crawl over it and a small cloud gathers.">
<br><b>Storm.</b> Lightning that finds its way, thunderclaps, wind, rain.
<br><code>beam-bolt</code> <code>blast-thunder</code> <code>sky-storm</code>
</td>
<td width="50%" valign="top">
<img src="art/page/light.gif" width="100%" alt="Three hooded figures of light walk round a person who stands under a shaft of warm light.">
<br><b>Light and the arcane.</b> Stars, shafts of light, signs on the ground, shields, motes round a healer.
<br><code>hit-star</code> <code>column-light</code> <code>aura-shield</code>
</td>
</tr>
<tr>
<td width="50%" valign="top">
<img src="art/page/shadow.gif" width="100%" alt="A black sphere with a violet rim hangs over a turning ring of violet streaks.">
<br><b>Shadow.</b> Dark bolts, a hole that swallows light, dusk that rolls out, a cloak of smoke.
<br><code>hole-void</code> <code>blast-dusk</code> <code>bolt-shadow</code>
</td>
<td width="50%" valign="top">
<img src="art/page/nature.gif" width="100%" alt="Dark blades of thorn, leaves and green motes grow out of the floor.">
<br><b>Nature.</b> Thorns, vines, webs, leaves, venom.
<br><code>ground-briar</code> <code>beam-vine</code> <code>hit-venom</code>
</td>
</tr>
<tr>
<td width="50%" valign="top">
<img src="art/page/beams.gif" width="100%" alt="Beams between two figures, one after another: a crackling blue one, a green vine, red threads and a violet one.">
<br><b>Beams.</b> Twelve beams that follow both ends while both of them move.
<br><code>beam-hold</code> <code>beam-ray</code> <code>beam-siphon</code>
</td>
<td width="50%" valign="top">
<b>The name says the place.</b>
<br><code>cast-</code> in the hand (12)
<br><code>bolt-</code> in flight (14)
<br><code>hit-</code> where something is struck (15)
<br><code>blast-</code> a big impact (8)
<br><code>wave-</code> a ring over the ground (4)
<br><code>beam-</code> a line (12)
<br><code>cone-</code> forward from a point (5)
<br><code>aura-</code> around a body (23)
<br><code>ground-</code> on the ground (25)
<br><code>cloud-</code> fills a place (5)
<br><code>hole-</code> eats light (2)
<br><code>column-</code> stands on a place (2)
<br><code>sky-</code> from above (4)
<br><code>orb-</code> a thing of its own (4)
</td>
</tr>
<tr>
<td colspan="2">
<img src="art/page/water-earth.gif" width="100%" alt="A tall crown of blue water bursts and leaves puddles, then stones and a cloud of brown dust fly out of the floor.">
<br><b>Water and earth.</b> Waves, boulders, cracks in the ground, dust under heavy feet.
<br><code>blast-water</code> <code>bolt-boulder</code> <code>ground-crack</code>
</td>
</tr>
<tr>
<td colspan="2">
<img src="art/page/auras.gif" width="100%" alt="Five figures side by side: one in flames, one with arcs of lightning, one inside a blue honeycomb shield, one circled by gold ribbons and one under a glowing mark with green motes.">
<br><b>Auras.</b> 23 effects round a body for buffs, curses and shields. Most run until you stop them.
<br><code>aura-shield</code> <code>aura-swords</code> <code>aura-heal</code>
</td>
</tr>
</table>

Every effect with its look, size, length and limits: [PIECES.md](PIECES.md).

## Put them together

![A golden sign on the floor, then a shaft of light, a bursting star and a ring of light. The name of each effect is listed as it joins.](art/page/sequence.gif)

A big moment is several effects in the right order. Write them in one line: `;` plays side by side, `>` waits for what came before.

```csharp
Fx.Play("ground-sigil for=800 > blast-frost", at);
Fx.Fly("bolt-star", caster, target, metresPerSecond: 25).Then("hit-star tint=gold");
```

19 ready sequences are included, such as `star-fall`, `portal-open` and `time-freeze`. Play them as they are, or give a sequence of your own a name with `Fx.Add`. See [sequences](docs/sequences.md).

## Bring your own

Your own pictures and effects play beside ours, and keyframes move any of them the way you like. The [Effect Builder](https://frostdev.io/kiln/effect-builder) makes the files, your mod reads them with one line, and `motion=` puts a motion behind an effect:

```csharp
Fx.AddMotion("my-mod:swoop", new() { Place = [new(0, -1.5, 0, 0), new(500, 1.5, 0.5, 0)], Curved = true });
Fx.Play("hit-star motion=my-mod:swoop", player);
```

This came with 0.1.1, so ask for `"glimmerfx": "^0.1.1"`. See [your own pictures and motion](docs/your-own.md).

## Look at all of them in the game

Type `/fx` in the chat as an admin. A panel opens at the side, with the effects as pictures, sorted by place. Click one and it plays in the world, for you alone. Change its colour, size and speed until it fits, then press **Take it along**: the lines for your mod are on your clipboard, in the log and in `effects.txt`. The panel speaks English, French and German.

The same works by typing:

```chat
/fx hit-star
/fx tint=frost size=2
/fx list aura
/fx stop
```

## The guide

- [Your first effect](docs/start.md): five minutes, without code and with C#
- [Every adjustment](docs/adjust.md): colour, size, speed, place, time, and how to change it while it runs
- [The C# interface](docs/csharp.md) and [the contract](docs/contract.md)
- [Sequences](docs/sequences.md): several effects as one
- [Your own pictures and motion](docs/your-own.md)
- [For players and server owners](docs/players.md)
- [The page with all effects](gallery/README.md): build it to look through them outside the game. The films are not in the repository; without them it shows the words about each effect
- [Changes](CHANGELOG.md)

## Examples

| folder | what it shows |
| --- | --- |
| [first-glow](examples/first-glow) | the smallest mod without code |
| [no-code](examples/no-code) | Bubble Berry: a bubble that pops with a star and a ring, without code |
| [first-effect](examples/first-effect) | one command in C# |
| [heart-wisp](examples/heart-wisp) | a light that circles you and shows your health by colour and beat |
| [fireworks](examples/fireworks) | sequences of your own, launched into the sky |
| [moonblade](examples/moonblade) | a picture of its own, a keyframed layer and a motion |
| [csharp](examples/csharp) | more of the C# interface |
| [contract](examples/contract) | the same through the contract |

## Installing

You need **Kiln 0.2.0-dev.33.28 or newer**. The server or host and everyone who joins need the same version of GlimmerFX. Get the ZIP from the Files tab of [the Nexus page](https://www.nexusmods.com/enshrouded/mods/559); the one `.kiln` file is inside.

- **Players and co-op hosts:** drop the ZIP or the `.kiln` file on the Kiln launcher. You can also copy it into `kiln/mods/` in the game folder.
- **Dedicated servers:** copy the `.kiln` file into `kiln/mods/` in the server folder and restart the server. Each player installs it too.
- **Mod makers:** add `"glimmerfx": "^0.1"` to the `dependencies` in your `kiln.mod.json`, and name GlimmerFX in the requirements of your mod's page.

A player who joins without it is turned away, and the message names the missing mod. More [for players and server owners](docs/players.md).

## Good to know

- **Size:** about 45 MB to download, about 48 MB unpacked. Its pictures take about 125 MB of graphics memory. While no effect plays, GlimmerFX does next to nothing.
- **Room for effects:** the game has a fixed number of places for new effects, for all mods together: up to 2,485 with Kiln 0.2.0-dev.33.29 or newer, 437 with 33.28. GlimmerFX takes 135 of them. Mods that share them through GlimmerFX need fewer of their own.
- **Pictures only:** no sound, no camera shake, nothing on the screen itself. Play a sound with Kiln's audio at the same moment.
- **Flashes:** some effects flash more than three times a second when they are played again and again. [Calmer](docs/adjust.md#calmer) names them.

## Building and testing from source

You need the .NET 10 SDK, and Python 3 for the tools. The Kiln SDK (0.2.0-dev.33.28) comes from that Kiln release's public NuGet feed, which `nuget.config` names. No game is needed.

- **Build the package:** `dotnet build mod/GlimmerFX.csproj -c Release -t:KilnPack` writes `mod/bin/Release/glimmerfx-0.1.1.kiln`.
- **Test:** `dotnet test tests/GlimmerFX.Tests.csproj` loads the library and the examples into Kiln's test harness, and compiles or reads every code sample in this file and in `docs/`.
- **Check the effects' entries:** `python3 -I -B tools/catalog.py --check`. Without `--check` it writes `mod/fx.json` and `PIECES.md` again.

| folder | what is in it |
| --- | --- |
| `mod/` | the library: a block file and a catalog entry for each effect, the shaders, the pictures and the C# code |
| `examples/` | the example mods |
| `docs/` | the guide |
| `tests/` | the tests |
| `tools/` | the checks, and the tools that film and measure effects (filming needs [things that are not here](tools/FILMS.md)) |
| `art/` | the scripts that make every picture in `mod/vfx` |
| `gallery/` | [the page with all effects](gallery/README.md) |

## Feedback and support

[![Kiln Discord](https://frostdev.io/kiln/discord-banner.png)](https://discord.gg/7pjr8SMTfU)

Which effect does your mod need that is not here? Open an effect wish in this repository's issues, or tell us on the [Kiln Discord](https://discord.gg/7pjr8SMTfU). For a problem, open an issue here, or on Discord go to [#support](https://discord.com/channels/1568454645683195976/1570878082993365042), choose **New Post** and select **Mods**. Put GlimmerFX and the name of the effect in the title, and add your Kiln and GlimmerFX versions.

Made something with it? Show us. We would love to see it.

[![Support Kiln and our mods on Ko-fi](https://frostdev.io/kiln/support/ko-fi-banner.png)](https://ko-fi.com/frostdev_ops)

Kiln and our mods are free. If they make your Enshrouded better, you can support us on [Ko-fi](https://ko-fi.com/frostdev_ops).

## Licence and credits

GlimmerFX is under the [MIT licence](LICENSE), with all its pictures and shaders. You may use the effects in your mods, change them, and [copy single ones into your own mod](docs/your-own.md) so that it does not need GlimmerFX at all. Keep the licence text with what you copy. Credit is welcome, not required. The fonts in `gallery/fonts` are under the SIL Open Font License.

Many of the effects were first made for [More Spells](https://www.nexusmods.com/enshrouded/mods/522). Generative AI assisted with code, visual effects, promotional artwork, and page copy.

GlimmerFX by Frostdev. An unofficial Enshrouded mod, not affiliated with or endorsed by Keen Games.
