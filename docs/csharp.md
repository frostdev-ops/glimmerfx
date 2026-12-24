# The C# interface

Everything is on `Fx`. Set up the project as in [Your first effect](start.md#with-c).

- In a server's code, everybody near sees what you play. In a client's code, only that player does.
- You can call from any thread. A call takes hold at the next tick.
- Nothing here throws for a wrong name or a wrong word. The log says once what is wrong, with names that are close.

The samples below use `at`, `from` and `to` for places, and `player`, `caster`, `target`, `healer` and `friend` for players or creatures.

## Play at a place or on somebody

```csharp
Fx.Play("hit-star", at);
Fx.Play("aura-motes", player);                              // follows them
Fx.Play("cast-frost", Fx.On(caster, Slot.HandL));           // in the left hand
Fx.Play("orb-lamp", Fx.On(player, up: 1.8f, side: 0.6f));   // beside the head
```

A looped effect runs until you stop it. Everything else plays once.

## A beam between two creatures

```csharp
var beam = Fx.Line("beam-hold tint=life", healer, friend);
beam.Stop();
```

The beam follows both. With `Fx.Play` on one player or creature, a beam is 10 m long and goes the way they look when it starts. In a client's code it goes to +Z then, because Kiln cannot tell a client yet where somebody looks. Give it a `Turn` there.

`Fx.Line` also takes two places. To move the ends of a line between places, call `MoveLine` as often as you like:

```csharp
var ray = Fx.Line("beam-hold", from, to);
ray.MoveLine(from, at);
```

## A bolt that flies and bursts

```csharp
Fx.Fly("bolt-star", caster, target, metresPerSecond: 25).Then("hit-star tint=gold");
Fx.Fly("bolt-boulder", from, to, arc: 3).Then("blast-flame");
Fx.Fly("bolt-spark", [caster, target, friend], metresPerSecond: 40);
```

- `Then` plays where the flight ends. It keeps the look of the first play. Its own words win.
- `arc` lifts the middle of the way, in metres.
- A list of places is a chain: it goes from one to the next.

## Do something when it arrives

```csharp
Fx.Fly("bolt-flame", caster, target).Then(where => Fx.Play("ground-scorch", where));
```

Your code runs when the flight ends, with the place. It runs on time even when an effect name is wrong, so your damage never depends on a picture. It does not run after `Stop`.

## Several effects as one

```csharp
Fx.Play("hit-star tint=frost; hit-spark at=150", at);
Fx.Play("ground-sigil for=800 > blast-frost", at);
```

`;` plays side by side. `>` plays one after the other. To give such a text a name of your own, see [sequences](sequences.md).

## A body that comes or goes

`aura-gather` runs in as fire and stands as a burning figure after half a second. `aura-burst` throws flames off a body in its shape. `aura-scatter` turns a body to a husk that crumbles. Each has a `-beast` twin for an animal on four legs, and `fire-arrival` plays the first two with a scorched patch of ground.

Show your real body about 0.45 s after the fire starts, inside the flames:

```csharp
using GlimmerFX;
using Kiln;

public sealed class Arrival : Mod
{
    public async Task Arrive(WorldPosition at)      // call it on the game's tick
    {
        Fx.Play("aura-gather", at);                 // a figure of fire stands there after 0.45 s
        await Task.Delay(450);
        // now spawn or show the real body
        Fx.Play("aura-burst", at);                  // the flames spring off it
    }
}
```

These effects stand at the feet: give them the place where the body stands. At `speed=1.5` the figure stands sooner, so wait 0.45 s divided by the speed. To let a body go, play `aura-scatter` and take the real one away at once.

## Change it while it runs

```csharp
var glow = Fx.Play("aura-motes tint=holy", player);
glow.To(new() { Tint = FxTint.Blood, Brightness = 1.5f }, over: TimeSpan.FromSeconds(2), FxEase.In);
glow.Pulse(new() { Size = 1.5f }, every: TimeSpan.FromMilliseconds(800));
glow.Pulse(new(), every: TimeSpan.Zero);        // ends the pulse
if (!glow.IsPlaying) return;
glow.Stop(TimeSpan.FromSeconds(1.5));
```

All adjustments are in [Every adjustment](adjust.md).

## Ask how it is now

```csharp
var aura = Fx.Play("aura-motes tint=holy for=20000", player);
aura.Set(new() { Size = aura.Look?.Size * 1.2f });                              // a fifth larger than it is now
if (aura.TimeLeft < TimeSpan.FromSeconds(2)) aura.To(new() { Brightness = 2 }, over: TimeSpan.FromSeconds(1));

var bolt = Fx.Fly("bolt-star", caster, target);
if (bolt.Position is { } here) Fx.Play("hit-spark", here);                      // where it is on its way
if (bolt.Ends is var (start, end)) Fx.Play("wave-light size=0.4", end);
```

- `Look` is an `FxLook` with everything you can set, also in the middle of a change or a pulse. A tint, a turn, a height or a time that nobody gave is null. So is the tint of a sequence that wears its own colours.
- `Position` is the place, the player or the bolt in the air. `Ends` is both ends of a line or a flight.
- `TimeLeft` counts what comes with `Then` too. It is `TimeSpan.MaxValue` for an effect that runs until you stop it.
- All of them are null when the effect is over or stopped. They work on a server too.

## Stop it when the buff ends

When you know how long it lasts, say so:

```csharp
Fx.Play("aura-motes tint=poison for=20000", player);
```

A buff can also end early: a cure, a death. Then watch for the end. This mod shows a green glow while somebody is poisoned:

```csharp
using GlimmerFX;
using Kiln;

public sealed class PoisonGlow : Mod
{
    private readonly Dictionary<EntityId, FxPlay> _glows = [];

    public override void OnLoad()
    {
        Events.On<BuffGainedEvent>(e =>
        {
            if (e.Buff.DisplayName == "Hemotoxin" && !_glows.ContainsKey(e.Target))
                _glows[e.Target] = Fx.Play("aura-motes tint=poison", e.Target);
        });
        Events.On<BuffEndedEvent>(e =>
        {
            if (e.Buff.DisplayName == "Hemotoxin" && _glows.Remove(e.Target, out var glow)) glow.Stop();
        });
    }
}
```

It needs `Abilities` in `<KilnServices>`.

A status in a block file needs no code for this: its `vfx` ends with the status.

## Your own effects and motions

```csharp
Fx.AddEffect("my-mod:slash", new() { Seconds = 0.8, Where = "hit" });    // a block of your mod
Fx.AddMotion("my-mod:swoop", new() { Place = [new(0, -1, 0, 0), new(500, 1, 0.5, 0)], Curved = true });
Fx.Play("my-mod:slash motion=my-mod:swoop", player);
```

`Fx.AddFile("glimmer/my-effect.json")` does the same from a file, as the Effect Builder writes it. This came with 0.1.1, so ask for `"glimmerfx": "^0.1.1"`. [Your own pictures and motion](your-own.md) has all of it.

## Ask the library what it has

```csharp
var names = Fx.All.Select(i => i.Name).ToArray();
var frost = Fx.Find(where: "hit", tag: "frost");        // best first
var burst = Fx.Pick("blast", "poison");                 // a line of text you can play
Fx.Play(burst, at);
var about = Fx.Info("hit-star")?.About;
var wrong = Fx.Check("hit-star tint=frost size=2");     // null when it is fine
```

- `Find` and `Pick` let a mod ask for "a hit of frost" without knowing names.
- `Check` is for your config files and your tests.
- `FxInfo` also says the class, how wide and how long, whether it loops, and its limits.

`Fx.Id("hit-star")` gives the id for Kiln's own calls, such as `Vfx.PlayAt`. A sequence has no such id.

## Looks from a config file

```csharp
var look = FxLook.From("tint=#ffd080 size=1.5");
Fx.Play("hit-star", at, look);
```

## Stop everything

`Fx.StopAll()` ends what your mod started. You do not need it when your mod unloads or the world closes: that happens by itself.

## When to use the contract instead

With the DLL you get handles, callbacks and compile errors. You must ship your mod with the version you built against.

The [contract](contract.md) needs no DLL. A play is a number there, and there are no callbacks. Use it when your mod should not depend on the library's types.
