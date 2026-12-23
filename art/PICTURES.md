# Where the library's pictures come from

Every picture in `mod/vfx` is computed by a script in this folder. No picture reads a file of the game or of anybody else.

```
python3 -I art/make.py OUT                      all that need only NumPy and Pillow (about 2 minutes)
python3 -I art/make.py OUT models gas           the ones made with Blender (about 5 minutes)
python3 -I art/make.py OUT fluid plume          the ones made on an OpenGL 4.6 graphics card
python3 -I art/check.py OUT                     compares OUT with mod/vfx
```

`OUT` is any folder. `mod/vfx` puts the pictures back under their library names (`tools/names.json`). A script name after `OUT` runs that script alone:
`python3 -I art/make.py OUT water`.

## Each picture

Checked 2026-12-22 with Python 3.14, NumPy 2.5.5, Pillow 13.0.0 and Blender 5.3.1. "Same file" means byte for byte. Differences are on a scale of 0
to 255, colour counted by how opaque it is. Times are of one run on a computer with 16 threads; Blender ran on an Apple M5 Pro.

| Script (`art/make.py` name) | Pictures | Time | A new run against `mod/vfx` |
|---|---|---|---|
| `dots.py` (dots) | glow, smoke, sparkle | 0.2 s | same file |
| `drawn.py` (drawn) | ash, beam, bolt, clod, cracks, embers, fork, heat, ribbon, rime, ring, sigil, spike, star, swirl | 55 s with kick | same file |
| `drawn.py` (drawn) | kick | | same but for single steps: at most 1 |
| `water.py` (water) | flare, gleam, gust, pool, ray | 17 s with spray | same file |
| `water.py` (water) | spray | | at most 1 |
| `liquid.py` (liquid) | crown, gob, seam, string, wave, wet | 22 s | same file |
| `shapes.py` (shapes) | dial, hands, hold, plate, run, shaft, veil, vine, web | 2 s | same file |
| `eclipse.py` (eclipse) | cloud, corona, stroke, void | 2 s | same file |
| `billow.py` (billow) | billow | 0.3 s | same pixels (the old file was written by another program) |
| `briar.py` (briar) | briar | 13 s | same file |
| `webs.py` (webs) | silk, thorn | 7 s | same file |
| `tendril.py` (tendril) | tendril | 0.5 s | same file |
| `wolf.py` (wolf) | paw, wolf | 2 s | same file |
| `thread.py` (thread) | thread | 0.2 s | same file |
| `venom.py` (venom) | venom | 0.7 s | same file |
| `strand.py` (strand) | strand | 1 s | same file |
| `models.py`, `model-sheets.py` (models) | berry, blade, feather, grasp, link, sword | 22 s with guardian | same pixels |
| `models.py`, `model-sheets.py` (models) | guardian | | at most 4 (mean 0.008) |
| `gas.py`, `gas-sheets.py` (gas) | dust-1, dust-2, dust-3, dust-left, dust-right, fireball, fireball-pale | 280 s with the fire | a new simulation on the Apple computer: at most 1. From the kept simulation: same file |
| `gas.py`, `gas-sheets.py` (gas) | fire, fire-pale | | close, not the same: 2 to 3 pixels in 100 differ, at most 18 in one channel, mean under 0.01 |
| `fluid.py` (fluid) | drop, leaf, sun | 9 s or less each | in software: at most 1 |
| `fluid.py` (fluid) | shell | 3 s | in software: at most 5 |
| `fluid.py` (fluid) | crystal | 2 s | in software: the same splinter, its bright edges about a pixel elsewhere (mean 4, most 172) |
| `fluid.py` (fluid) | burst, flame, wisp | 16 to 163 s | in software: close (mean under 0.4, 999 pixels in 1000 within 11, most 42) |
| `plume.py` (plume) | smoke-plume | 120 s | in software: close (mean 0.3, 999 pixels in 1000 within 9, most 26) |

That is all 79 pictures the effects use.

## Notes

- **The graphics card pictures** were checked without one: Mesa draws them on the processor of another machine (16 threads, the times above), with
  `LIBGL_ALWAYS_SOFTWARE=1 GALLIUM_DRIVER=llvmpipe MESA_GL_VERSION_OVERRIDE=4.6 MESA_GLSL_VERSION_OVERRIDE=460`. A run on the card that made
  them was not tried.
- **crystal** places its faces with numbers from `fract(sin(x) * 43758.5)`. Every processor rounds `sin` a little differently, which most likely is
  why its edges move. The four that are simulated (burst, flame, wisp, smoke-plume) add up such rounding differences step by step.
- **fire and fire-pale.** The same difference comes out of the kept simulation and out of a new one, so the simulation is not the cause. In More Spells
  the sheet script was changed a few times after these two files were last written (the later runs drew only the fireball), which most likely explains it.
- **Order.** `heat` reads `cracks` (both in `drawn.py`). `gas-sheets.py` reads what `gas.py` saw of the simulation.
- **Keep what is slow.** `--keep DIR` holds Blender's frames and the gas simulation, so that sheets and colours can be changed without them.
- **A splinter** (`shard`) is in `models.py` but no effect uses it, so it is only rendered when asked for by name.

## History

The scripts were written for the More Spells mod. `drawn`, `water`, `liquid`, `shapes`, `models`, `model-sheets`, `gas`, `gas-sheets` and `fluid` are
its `tools/kit-*.py`; `eclipse` and `plume` are its `tools/orbital-art.py` and `orbital-fluid.py`; `billow` is one picture of
`orbital-impact-art.mjs`, written again in Python. `briar`, `webs`, `tendril` and `wolf` were written for More Spells too, and `thread` and
`dots` were single commands there. `venom` and `strand` were made for this library.
