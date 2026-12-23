# The page with all effects

One page that shows every effect of the library. Visitors find an effect, change its tint, size, speed, brightness and amount, put up to six of them
on a time line, and copy the text for their mod. Plain files: it works on any web server and from the disk. It asks no other server for anything.

## Build it

    python3 -I gallery/build.py OUT [--films DIR]

`DIR` is the folder with the films of `tools/film.py`. Without `--films` it is `films/` in the repository.

It writes `OUT/index.html` (styles, scripts, fonts and data are inside), `OUT/films/`, `OUT/data.json` (the same data for other tools) and the font
licences. It needs Python 3 and ffmpeg. A second run only makes the films that changed. The first run encodes every film, about two minutes.

| It reads | For |
|---|---|
| `mod/catalog/*.json`, `mod/sequences/*.json` | the effects, what they look like, what suits them, what flashes |
| `mod/kiln.mod.json` | the name, id and version of the library and the Kiln it needs. The name is in no other place |
| `mod/src/FxTint.cs` | the named tints |
| `DIR/<effect>-black.mp4`, `.jpg`, `DIR/films.json` | the films without a tint, their stills, and where the camera stood (`tools/film.py --sky black,white`) |
| `DIR/<effect>-white.mp4` | how much of the background comes through smoke and holes |
| `DIR/<effect>~own-black.mp4` | what keeps its own colour under a tint, such as leaves, dust and bone (`--sky black --adjust "own: tint=#272727"`: the darkest tint the shaders can undo, so not black) |
| `DIR/<effect>~pale-black.mp4`, `.jpg`, `~pale-white.mp4` | what burns, once more without the colours of fire, for tints that are not warm (`--sky black,white --adjust "pale: tint=white"`) |

Films may be missing. The page then shows the effect's words. The build names what is missing, and every film whose light runs over the picture's edge.
Films of one effect are laid over each other, so they need the same camera and the same length: make them in one go. `cameras.json`, which the film tool
writes beside them, tells the build. It leaves out what does not fit, and says so.
A sequence needs only its black film for the grid. The large picture plays it from its parts.

The page follows the library's rule for colours: a sequence has its own and what burns has those of fire, until a tint takes their place. So a sequence of
the library is copied as `name` or `name tint=violet`, and only as parts of your own when they differ in more than that. "All parts" in the tint row says
whether a tint goes to all of them or to the marked one.

## What is in it

`src/text.js` is every text one can copy, and the address. `src/stage.js` is the large picture. `src/page.js` is the rest. A new tag, a new effect or a new
sequence needs no change here. A new kind of place (`where` in the catalog) needs a line in `PLACES` and a picture `p-<where>` in `src/icons.svg`.

## What the large picture can and cannot show

It is a film, not the game. Tint, size, speed, brightness and the times are close to the game. The small films in the grid are simpler: there a tint also
colours what would keep its own colour. The amount is only a hint: fewer sprites are drawn fainter,
more are drawn twice. A beam gets thicker with its size, not longer. A sequence with a beam (`line` in the catalog) goes from one person to another, each part at
its `along=`, and is copied as `Fx.Line`. The light on the ground is painted by the page. The page says so where it matters. What an effect does not suit is marked on the
slider and in words, from the catalog, and never hidden.

What flashes (`flash` in the catalog) never starts by itself. With `prefers-reduced-motion`, or after "Pause films", nothing moves until somebody asks.

## Check it

    node --test gallery/tests/text.test.mjs
    node gallery/tests/shots.mjs OUT PICTURES [web|disk]

The first tests the texts. The second needs Playwright (`KILN_PW_PKG`). It uses the page as a visitor does, wide and on a phone, takes pictures, and fails on an error in
the page, a request to anywhere else, or sideways scrolling. With `SHOTS=gallery/tests/speed.mjs` it measures how smoothly the page runs.
