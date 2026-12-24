# Sequences

A sequence is several effects played as one: side by side, one after the other, or both. It is written as text.

```fx
ground-sigil for=800 > blast-frost
hit-star tint=frost; hit-spark at=150
bolt-comet fly=20 > hit-star size=2
```

- `;` plays side by side.
- `>` waits until everything before it is over, then goes on.
- Each effect takes its own words.

Give such a text to `Fx.Play`, `Fx.Line`, the contract or `/fx`. A block file cannot play one: it plays single effects only.

## Your own name for it

With the DLL, add a sequence once and play it like any effect:

```csharp
Fx.Add("my-mod:level-up",
    "ground-sigil size=0.4 speed=1.25",
    "column-light at=300",
    "hit-star up=1.3 at=500 tint=gold",
    "aura-motes at=600 for=3000");
Fx.Play("my-mod:level-up", player);
```

- The name is your mod's id, a colon and a word.
- The lines are joined with `;`, so they play side by side. A `>` in a line starts the next part for that line and all after it.
- `Fx.Add` returns false when a word is wrong. The log says which.

A contract has no `Add`. Keep your text in a constant and pass it to `play`, or put your sequences into a [file](your-own.md#the-file), which the contract can add too.

A line can name effects of your own, once the library [knows them](your-own.md#your-effect-beside-ours).

## The words of a step

| word | what it does |
| --- | --- |
| `tint` `size` `speed` `brightness` `count` | the look, as in [Every adjustment](adjust.md) |
| `up` `ahead` `side` `yaw` `pitch` `spin` | where it stands and how it is turned |
| `slot` | which part of a body |
| `at` | starts this much later, in milliseconds |
| `for` | ends after this long |
| `in` `out` | fades |
| `radius` | how far away players see it |
| `along` | where it stands between the two ends: 0 is the start, 1 the end |
| `fly` | flies from one end to the other, in metres a second |
| `arc` | lifts the middle of the flight, in metres |
| `motion` | follows keyframes of your own: [motions](your-own.md#motions) |

`at` counts from the start of its own part. After a `>`, it counts from the moment that part begins.

A beam with a burst at its end:

```csharp
Fx.Line("beam-hold for=1500; hit-spark along=1 at=300", from, to);
```

`along` needs no beam. This puts three bursts on the way between two places, one after the other:

```csharp
Fx.Line("hit-spark along=0.25; hit-spark along=0.5 at=100; hit-spark along=0.75 at=200", from, to);
```

When you play such a text with `Fx.Play`, there is only one place. Then the end is 10 m ahead of it, as for a beam.

## Words for the whole play

What you say when you play it goes to every step:

```csharp
Fx.Play("my-mod:level-up", player, new() { Size = 1.3f });
Fx.Play("my-mod:level-up tint=frost", player);
```

- `tint`: takes the place of every colour in the sequence. See below.
- `size`, `speed`, `brightness`, `count`: your number is multiplied with the step's.
- `up`, `ahead`, `side` of a step grow with `size`.
- `speed` also stretches or shortens the `at=` and `for=` of the steps.

## The colours of a sequence

The tints inside a sequence with a name are its own colours. It wears them until you ask for a tint. Then all of it takes yours:

```csharp
Fx.Play("blessing", player);                                                    // in its own gold
Fx.Play("blessing tint=violet", player);                                        // all of it violet
var gold = Fx.Play("blessing", player);
gold.To(new() { Tint = FxTint.Violet }, over: TimeSpan.FromSeconds(1));         // each part goes from its colour to violet
```

- It is the same for ours and for those you add, in the words, in `FxLook`, with `Set`, `To` and `Pulse`, and through the contract.
- `tint=white` is a tint too. Then you see every effect as it was made.
- `Look` gives you the tint you asked for. It is null while the sequence wears its own colours.

In a text that you write into the call, the tint of a single effect stays, whatever tint you ask for beside it:

```csharp
Fx.Play("hit-star tint=gold; wave-light", at, new() { Tint = FxTint.Frost });   // a gold star, a blue wave
Fx.Play("blessing tint=violet; hit-star", at);                                  // a violet blessing, a white star
```

## Ready ones

The library ships a few sequences, such as `star-fall`. `/fx list` shows everything, `/fx info star-fall` shows its steps:

```chat
/fx star-fall
/fx info star-fall
/fx stop
```

## Limits

- One play holds at most 64 effects.
- After a looped effect nothing can follow, unless it has `for=`.
- A sequence that has parts one after the other cannot play beside something else.
