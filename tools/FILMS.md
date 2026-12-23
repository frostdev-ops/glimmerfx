# Films of the effects

`tools/film.py` films any effect with any adjustment, on a machine with a graphics chip. It reads the files of this checkout as they are on disk, so
you do not need to commit first. It takes only the effects you name: a half-written file elsewhere does no harm.

**What it needs, and what is not in this repository.** The previewer of More Spells (`VFX_PREVIEW`, its `tools/vfx-preview`), a Kiln clone with the
commit that `tools/film.py` names (`KILN_REPO`), and a job runner (`KILN_RUN`) that takes `exec DIR --need TAG --send FROM:TO --result FROM:TO --
COMMAND` to a machine with a graphics chip. The previewer and the runner are not published, so without them no films can be made.

**One call is one job.** One film job runs at a time and others wait. Put all films you need into one call. A film takes a few seconds,
but the wait for your turn can be half an hour: run the call in the background and give it no time limit. A call that is stopped loses its place.

## Three examples

**1. A family with the standard set of adjustments**, one labelled sheet per effect:

    tools/film.py --family cast --probe --sheet

The set: none, tints ice, violet, green and orange, size 0.4, 2 and 4, speed 0.5 and 2, brightness 0.4 and 2, count 0.4 and 2. All by day; none, the
tints and the two brightness values also at night. Sheets: `films/probe/<effect>-probe.jpg` and `<effect>-probe-night.jpg`, one row per adjustment,
six moments from left to right.

**2. Is every effect still what it was?** Before you commit a change:

    tools/film.py hit-flame,hit-frost --same-as HEAD

It films each effect without adjustments from the files of that commit and from the checkout, by day and at night, and compares the raw pictures
before any video encoding. It prints `same` or `different` with the largest difference of a pixel (0 to 255) and the second where it is. Two films of
one file are equal to the bit, so any difference counts. An effect that burns is compared under `tint=white` too: that wakes its other layers.
For a different effect there is a picture: old, new, and the places that differ in pink. Exit code 1 when one is different or missing.

**3. Your own adjustments, several views:**

    tools/film.py hit-star,bolt-flame --adjust plain --adjust "big-blue: tint=#40a0ff size=3" --view near,side,caster --sheet

With `--adjust` you get only the adjustments you name, so ask for `plain` too. `--sheet` puts the best moment of every film into one picture.

## Sequences

A name of `mod/sequences/<name>.json` works like an effect, also uncommitted: `tools/film.py star-fall --view near,side --strip`. `--family sequences`
takes all of them. It is played at a point on the ground, or on a figure when it has an aura, an orb or a cast (`--on ground` or `--on being`
decides it). On a figure each effect sits where its kind belongs on a body, as in the mod. `--adjust` changes the whole sequence, and a tint there
takes the place of the tints of its steps.

With a `beam-` in it the whole sequence stands on the line between two figures, like the film of a single beam (`--adjust long=12` changes its
length). A beam starts at the caster's hand. Any other step is at the start, at the other end with `along=1`, or between them in proportion; at an
end it sits on the figure there. `up`, `ahead`, `side` and `yaw` are turned with the line, also at an end.

## The films for the page

A full run for the page is these commands together. Run them from the same state of the tool, so that the cameras match.

    tools/film.py --all --sky black,white --adjust plain --adjust "own: tint=#272727" --adjust "pale: tint=white"
    tools/film.py --family sequences --sky black,white
    tools/film.py --all --family sequences --sky day,night

`own` shows what keeps its own colour under a tint. It uses `#272727` because black does not work: the shaders undo no tint darker than 0.02.
`pale` shows what burns under `white`. Without a tint such an effect has the colours of fire, in its plain film too. Every other effect is white as
it is made, so the tool leaves out its film for `tint=white` when the plain one is asked for as well.

**Loops on black.** A loop is cut where it joins itself best. An adjusted film of a loop takes start and length from the plain film of the same
effect, so that the page can lay one over the other: from the plain film of the same call (it is made first), else from the one that is already in the
films folder. Only without both does it look for its own cut. An adjustment with `speed`, `count`, `at`, `for` or a change mid-play moves
differently and always has its own cut.

## Words for `--adjust`

`name: word=value word=value`. The name goes into the file name; without one the words are the name.

| Word | Meaning |
|---|---|
| `tint` | `#rrggbb`, a name of `FxTint` (`frost`, `fire`, `violet`, ...), or `ice` |
| `size`, `speed`, `brightness`, `count` | factors, 1 is as made |
| `yaw`, `pitch` | degrees to the right, degrees up |
| `up`, `ahead`, `side` | metres |
| `at`, `for` | start this much later, end after this long (milliseconds) |
| `long` | length of a beam in metres |

A change while it plays comes after a `;`, with the time in milliseconds: `"grow: size=1 ; @800 size=2 tint=ice"`.

## Other choices

| Option | Meaning |
|---|---|
| `EFFECT,EFFECT`, `--family a,b`, `--all` | which effects. Families: cast, bolt, hit, blast (with wave), wave, beam, sky (with cloud, hole, column), cloud, hole, column, cone, orb, things, aura, auras, ground, ground1, ground2 |
| `--view near,far,side,above,caster` | where the camera is; `near` without it |
| `--sky day,night,black,white` | `day` without it |
| `--strip` | per film, eight moments in one row: `<film>-strip.jpg` |
| `--size 1280x720` | size of the films |
| `--out DIR` | where the films go |
| `--dry-run` | only say which films would be made |

## Where the files are

Folder: `films/` in the repository (`VFX_FILMS` changes it). Never in git.

| File | What |
|---|---|
| `<effect>[~<adjustment>]-<view>[-night].mp4`, `.jpg` | a film and its best moment |
| `sheets/...jpg` | sheets of normal calls; the call prints the paths |
| `probe/`, `same/` | what `--probe` and `--same-as` make |
| `<effect>-black.mp4`, `-white.mp4`, `-black.jpg`, `films.json` | for the public page, from `--sky black,white` |
| `cameras.json` | how each film was taken (camera, times, sprites, layers), which `tools/measure.py` reads |

A later film with the same name replaces the earlier one.

## Read the pictures right

- On sheets, a flying effect is cut out of the picture and shown about twice as large as in its film.
- The camera moves back when an effect gets larger, so a size 4 film fills the picture much like size 1. The figure (1.8 m) and the 1 m mark show
  how large it really is.
- To see whether something hangs in the air or sinks into the ground, use `--view side`.
- Sprites are drawn as the game's shaders draw them, and Kiln's own code moves them. The ground, the figures, the trees and the light are stand-ins,
  not the game: its terrain, weather and bloom are not in the picture.
- Sound is not part of a film.
- What a play does at another speed is the library's rule, which the tool has a second time (`tools/film_render.py`). After a change in
  `mod/src/Show.cs` or `mod/src/Painter.cs`, run `python3 -I -B tests/film_test.py`: it holds the two against each other.

## When it does not work

Exit 0: all films made. 1: a film is missing or an effect is different; the lines say which. 2: a wrong word, or nothing to film. 4: the film
machine does not answer. The tool tries again by itself for up to 40 minutes while it is busy or away. The last lines name the log of the job.
