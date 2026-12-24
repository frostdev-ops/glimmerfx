# The contract

The contract is Kiln's way to call another mod without its DLL. You keep one small file, `glimmerfx.contract.json`, in your project. Kiln makes the C# types from it.

Take the contract when your mod should build without the library's DLL. Take the [DLL](csharp.md) when you want handles and callbacks.

## Set up

1. Take the contract out of the library's package with Kiln's tool: `kiln library add glimmerfx-0.1.1.kiln --out glimmerfx.contract.json`.
2. Add it to the project file, and say that you need the library:

```xml
<ItemGroup>
  <KilnLibraryReference Include="glimmerfx.contract.json" />
</ItemGroup>
```

3. In `kiln.mod.json`, name the library under `dependencies` and each member you call under `libraries`. This is the start of that part:

```json from=examples/contract/kiln.mod.json
"gate": 1,
"entryAssembly": "GlimmerFXContractUser.dll",
"dependencies": {"kiln": ">=0.2.0-dev.33.28", "glimmerfx": "^0.1"},
"libraries": {
"format": 1,
"binding": 1,
"uses": [
```

And this is one member, `server.playOn`:

```json from=examples/contract/kiln.mod.json
{
"id": "glimmerfx:server.playOn",
"major": 1,
"range": "^1.0",
"kind": "call",
"role": "authority",
"thread": "serverTick",
"scope": "world",
"effect": "query",
"input": {"fields": [{"name": "effect", "type": "text", "maxBytes": 4096}, {"name": "who", "type": "u32"}]},
"output": "i32",
"units": "playNumber"
},
```

The whole manifest is in [examples/contract](../examples/contract/kiln.mod.json).

## Call it

Bind once. Call from your own tick, not from a command or an event: that is Kiln's rule for contracts.

```csharp contract
using Kiln;
using Effects = Kiln.Contracts.Glimmerfx;

public sealed class SparkMod : Mod
{
    private LibraryBinding<(string effect, uint who), int> _playOn;
    private readonly Queue<EntityId> _asked = new();

    public override void OnLoad()
    {
        _playOn = Context.Libraries.Bind(Effects.Server.PlayOn);
        Commands.Register("myspark", ctx => _asked.Enqueue(ctx.Source.Player));
        Context.Tick.Pre += OnTick;
    }

    private void OnTick(in TickInfo tick)
    {
        var world = Context.Libraries.World;
        if (world.Role == LibraryRole.Client) return;
        while (_asked.TryDequeue(out var who))
        {
            var reply = _playOn.TryCall(world, ("hit-star tint=frost", who.Value));
            if (!reply.Succeeded) Log.Warn($"{reply.Reason} {reply.Remedy}");
        }
    }
}
```

`Effects.Server.*` is for the server's tick: everybody near sees it. `Effects.Client.*` is for a client's tick: only that player sees it. Both have the same members, except `see`, which only the server has.

## The members

`effect` is a line of text with the same [words](adjust.md) as everywhere. `x y z` are `f64`. `who` is `EntityId.Value`. A play is a number of type `i32`.

| member | what you give | what you get |
| --- | --- | --- |
| `play` | `effect, x, y, z` | the number of the play |
| `playOn` | `effect, who` | the number |
| `line` | `effect, x, y, z, toX, toY, toZ` | the number |
| `lineFrom` | `effect, who, toX, toY, toZ` | the number |
| `between` | `effect, who, whom` | the number |
| `change` | `play, change` | true if it was still playing |
| `move` | `play, x, y, z` | true if it moved |
| `moveLine` | `play, x, y, z, toX, toY, toZ` | true if it moved |
| `stop` | `play, fade` in milliseconds. -1: as the effect was made. 0: at once | true if it stopped |
| `see` | `play, who, sees` | true if it was still playing |
| `playing` | `play` | true while it plays |
| `look` | `play` | its look now, in the words that `change` takes: `tint=#8fd9ff size=2 speed=1 ...`. No `tint` while an effect or a sequence wears its own colours. Empty when it is over |
| `position` | `play` | `known, x, y, z`: where it is now. `known` is false when it is over |
| `ends` | `play` | `known, x, y, z, toX, toY, toZ`: both ends of a line or a flight. `known` is false for anything else |
| `timeLeft` | `play` | milliseconds until it is over. -1: it runs until you stop it. 0: it is over |
| `find` | `where, tag`, each may be empty | effect names, one a line, best first |
| `pick` | `where, tag` | a line of text you can play |
| `info` | `name` | JSON about the effect |
| `addFile` | `path`, from your mod's folder, such as `glimmer/my-effect.json` | true if all of it was added |

A play gives 0 when there is no such effect. A number belongs to the mod that got it. There are no callbacks.

`addFile` adds the effects, motions and sequences of a [file](your-own.md#the-file) of your mod. Call it once, from your tick, before the first play. After it, `effect` and `change` can name them, with your mod's id in front: `my-mod:slash motion=my-mod:swoop`. `info` and `find` know your effects too. `addFile` came with 0.1.1: a mod that calls it asks for `"glimmerfx": "^0.1.1"`.

`see` chooses who sees a play: `true` shows it only to the players you name, `false` shows it to everybody but them. Call it in the same tick as the play.

## The same things as in C#

A bolt that flies and bursts, a change over time and a pulse are all text:

```fx
bolt-star fly=20 > hit-star
ground-sigil for=800 > blast-frost
aura-motes tint=holy in=300 for=8000
```

For `change`, give only the words, without an effect name:

```chat
/fx aura-motes on me
/fx tint=blood over=2000
/fx brightness=1.6 pulse=900
/fx stop
```

`/fx` takes the same words as `change`, so you can try a change in the game before you write it.

A whole mod that uses the contract, with a beam, a change and a stop, is in [examples/contract](../examples/contract/src/UserMod.cs).
