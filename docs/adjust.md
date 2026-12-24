# Every adjustment

One effect can look many ways. You do not copy it for that. You say what is different about one play.

The same words work everywhere:

```fx
hit-star tint=frost size=1.5 speed=0.8
```

```csharp
Fx.Play("hit-star", at, new() { Tint = FxTint.Frost, Size = 1.5f, Speed = 0.8f });
Fx.Play("hit-star tint=frost size=1.5 speed=0.8", at);
```

In C# you can use properties or words. If both are there, the property wins.

## Look

| word | C# | what it does | good values |
| --- | --- | --- | --- |
| `tint` | `Tint` | the colour | `#rrggbb` or a name from the list below |
| `size` | `Size` | the whole effect larger or smaller. On a line: its thickness | 0.5 to 2 |
| `speed` | `Speed` | 0.5 takes twice as long, 2 half as long | 0.5 to 2 |
| `brightness` | `Brightness` | the sprites and the light on the ground | 0.5 to 2 |
| `count` | `Count` | how many sprites | 0.5 to 2 |

1 is the effect as it was made. Kiln takes numbers from 0 to 16.

`speed` changes how fast the sprites live and move. It does not change how long an effect keeps sending out new sprites. It does not move a delay inside the effect either. In a sequence, the library also stretches the `at=` of its steps.

## Where the limits of an effect are written

Not every effect looks right with every value. Each effect has a list of what was seen to work. You find it in three places:

- In the game: the knobs of the `/fx` panel mark them, and `/fx info hit-star` writes them.
- In C#: `Fx.Info("hit-star").Ranges`.
- In the file `mod/catalog/hit-star.json` under `adjust`.

`ok` means any value you are likely to use. `[0.5, 2]` means from 0.5 to 2. `only` lists the values that work. `no` says why the word does nothing on this effect, or why it reaches only a part of it.

Nothing stops you from going past a limit. `/fx` tells you when you do.

## Colour

The effects are white and grey, so the tint is the colour you see. A [sequence](sequences.md#the-colours-of-a-sequence) has colours of its own. A tint takes their place.

Named colours: `fire` `ember` `frost` `lightning` `thunder` `holy` `light` `life` `nature` `poison` `water` `wind` `earth` `shadow` `arcane` `force` `blood` `metal` `smoke` `bone` `moon` `rose` `white` `red` `orange` `gold` `green` `teal` `blue` `violet` `pink`.

What burns has the real colours of fire by itself: `aura-burst`, `aura-burst-beast`, `aura-flame`, `aura-gather`, `aura-gather-beast`, `aura-rise`, `aura-scatter`, `aura-scatter-beast`, `blast-flame`, `bolt-boulder`, `bolt-flame`, `cast-flame`, `cone-flame`, `ground-embers`, `ground-flame`, `hit-flame`, `orb-flame` and `orb-sun`. A tint takes their place too:

- A warm tint (more red than green, more green than blue, little blue) keeps the fire and only shifts its colour.
- Any other tint makes flames of that colour: `tint=frost` is a cold fire.
- `tint=white` makes a pale fire.

Only the library knows this. Kiln itself draws an effect white where nothing says a colour, so a [block file](#in-a-block-file) with one of these needs the tint of fire: `"tint": "#ff7a2e"`.

A few effects keep some of their colours under any tint. `aura-heat` keeps its orange seams, `bolt-water` keeps its blue water and `cast-berries` its berries and leaves. On dust, earth and thorns a tint is only a stain. Where a tint does not reach, the effect's `adjust` entry says `no` and why, and so does `/fx info`.

### Colours by day

Most layers of an effect add light to the picture. A dark colour adds almost no light, so by day you do not see it.

- Pick a bright colour. In `#rrggbb`, keep at least one of the three at `ff`. The named colours are made to glow.
- For a dark look, do not use a dark tint. Take an effect that brings its own black, such as `hit-shadow` or `bolt-shadow`, and tint it violet.
- If an effect is still faint by day, raise `brightness` or `size`, or take a bolder effect. Fine dots are hard to see in sunlight, whatever their colour.
- Effects of light nearly vanish on snow and against a bright sky. A tint does not help there. Take an effect with dark parts of its own, or show it larger.
- Look at it by day and at night before you ship it. `/fx` shows it where you stand.

## Calmer

```fx
aura-motes brightness=0.6 count=0.5 speed=0.7 in=800 out=1500
```

- Less `brightness`, less `count`, less `speed`.
- A longer fade in and out.
- A smaller `size`.
- Take an effect of the class `small` for things that happen all the time. `Fx.Find(where: "hit", ofClass: "small")` lists them.
- Do not put more than three bright flashes a second in one place. Some players get ill from that.
- An effect that is fine once can flash too fast when you play it again and again. Do not play `aura-rise`, `aura-gather`, `aura-burst`, `aura-gather-beast`, `aura-burst-beast`, `aura-scatter-beast`, `beam-earth`, `beam-vine`, `sky-rain`, `wave-dust` or `fire-arrival` three times a second or more: played that often, they flash more than three times a second.

## Place and direction

| word | C# | what it does |
| --- | --- | --- |
| `up` `ahead` `side` | `Up` `Ahead` `Side` | moves it, in metres. `side` is to the right |
| `yaw` `pitch` | `Yaw` `Pitch` | turns it right and up, in degrees |
| | `Turn` | the whole direction; `Fx.Towards` makes one |
| `spin` | `Spin` | turns while it plays, in degrees a second. With `ahead` or `side` it circles |
| `motion` | `play.Move(motion)` | follows keyframes of your own: [motions](your-own.md#motions) |
| `slot` | `Fx.On(who, Slot.HandL)` | which part of a body |

On a player or creature the library puts an effect where it belongs: a `cast-` effect in the right hand, `aura-` and `orb-` effects 1 m up, hits and bolts 1.05 m up, beams and cones 1.15 m up, everything else at the feet. Some effects have a height of their own, the `up` of their entry: the ones for a [body that comes or goes](csharp.md#a-body-that-comes-or-goes) stand at the feet, `orb-lamp` above the head.

```csharp
Fx.Play("orb-lamp", Fx.On(player, up: 1.6f, side: 0.8f), new() { Spin = 90 });
Fx.Play("cast-spark", Fx.On(player, Slot.HandL));
```

## Time

| word | C# | what it does |
| --- | --- | --- |
| `at` | `Delay` | starts later, in milliseconds |
| `for` | `Lifetime` | ends after this long, in milliseconds. A looped effect runs until you stop it |
| `in` | `FadeIn` | comes up over this long |
| `out` | `FadeOut` | goes out over this long |

## Who sees it

From a server's code, everybody within 120 m sees an effect. From a client's code, only that player sees it.

```csharp
Fx.Play("hit-star", at, new() { Radius = 40 });
Fx.Play("hit-star", at, new() { Only = [player] });
Fx.Play("hit-star", at, new() { Except = [player] });
```

A negative `Radius` means everybody, however far.

## While it plays

Keep what `Fx.Play` gives you back. It is the handle of that one play.

```csharp
var aura = Fx.Play("aura-motes tint=holy", player);
aura.To(new() { Tint = FxTint.Blood }, over: TimeSpan.FromSeconds(2));
aura.Pulse(new() { Brightness = 2 }, every: TimeSpan.FromSeconds(1), times: 3);
aura.Stop(TimeSpan.FromSeconds(1));
```

- `Set` changes it now. `To` changes it over a time.
- `Pulse` goes to the values and back, again and again.
- `Move` and `MoveLine` put it somewhere else. An effect on a body follows the body by itself.
- `Stop` ends it. Without a time it fades as it was made.

In a text, the words of a change are `over=`, `ease=` (`linear`, `soft`, `in`, `out`, `hold`), `pulse=` and `times=`. In the game:

```chat
/fx aura-motes on me
/fx tint=blood over=1000
/fx brightness=2 pulse=900
/fx stop
```

## In a block file

A block file is not C#. It has fewer words: `tint`, `size`, `offset`, `seconds`, `slot`, and `parameters` for `speed`, `brightness` and `count`.

```jsonc
{
  "format": 1,
  "effects": {
    "slow-star": {
      "vfx": { "name": "glimmerfx:hit-star", "tint": "#40a0ff", "size": 1.5, "offset": [0, 1.05, 0], "parameters": { "speed": 0.5, "brightness": 1.5 } }
    }
  }
}
```

- `offset` is sideways, up, ahead, in metres. A block file starts at the feet unless you say so.
- A looped effect needs `seconds`. On a status it follows whoever has the status and ends with it.
- When you slow a looped effect, write the same number for `count` as for `speed`. It stays as dense as before. From code, the library does this for you.
- Six loops keep their number at any speed, so leave `count` alone there: `aura-chain`, `aura-guardians`, `aura-swords`, `bolt-shard`, `ground-silk` and `orb-blade`.
- A block file cannot delay, turn or move an effect, or say who sees it. `ground-dial` and `ground-rim` stand upright there. Play those from code.

## What it cannot do

So that you do not search for these:

- No sound. Play one with Kiln's audio at the same moment.
- No camera shake and no effect on the screen.
- No second colour. One effect has one tint. For two colours, play two effects in one text, each with its own tint.
- The light of an effect does not follow `speed`.
- A block file cannot delay, turn or move an effect, and it does not know the named colours.
- A looped effect cannot be followed by another with `>`, unless it has `for=`.
- A single effect of the library cannot be left out: a player loads all of them.
- At most 256 plays of one mod run at the same time, and one play holds at most 64 effects.
