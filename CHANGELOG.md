# Changes

## 0.2.0

Your own pictures, effects and motions. See [the guide page](docs/your-own.md).

- Your own effects play like the library's: `Fx.AddEffect`, with every word, in sequences, along lines and in `/fx`.
- Motions: keyframes for the way, turn, size, brightness, number of sprites and colour of any effect. The word `motion=`, `Fx.AddMotion` and `play.Move(motion)`. A new ease, `hold`.
- Files: `Fx.AddFile` reads `glimmer/<name>.json` from your mod, the files the Effect Builder writes. The contract has it too, as `addFile`.
- A keyframe module for single sprites, `shaders/motion-keys.hlsl`, that the Effect Builder writes your keys into.
- `/fx` and its panel show the effects and motions of other mods: `/fx list mods`, `/fx list motions`.
- A new example mod, [Moonblade](examples/moonblade).

**If your mod uses GlimmerFX 0.1:** Kiln reads `"glimmerfx": "^0.1"` as 0.1 only, so it does not load such a mod beside 0.2.0. Change the line to `"glimmerfx": ">=0.1 <0.3"` in `kiln.mod.json` (and in your project file) and release your mod again. Nothing in your code has to change.

## 0.1.0 (23 December 2026)

The first version.

- 135 effects for the places a mod needs one: hand, flight, hit, blast, wave, beam, cone, aura, ground, cloud, hole, column, sky and orb.
- 19 ready sequences of several effects, such as `star-fall`.
- Three ways to use them: block files, the library's contract and `GlimmerFX.dll`.
- One play can be tinted and changed in size, speed, brightness and amount, and changed again while it runs.
- Sequences of your own with `Fx.Add`.
- `/fx` for admins: a panel to choose and adjust effects in the game, in English, French and German, and the same by typing.
- Guides and example mods.
- A page with all effects that you build from this repository.
