// SPDX-License-Identifier: MIT
using Kiln;
using Effects = Kiln.Contracts.Glimmerfx;

namespace GlimmerFXContractUser;

/// <summary>The effect library through its contract: no DLL of it, only glimmerfx.contract.json.</summary>
public sealed class UserMod : Mod
{
    private LibraryBinding<(string effect, double x, double y, double z), int> _play, _show;
    private LibraryBinding<(string effect, uint who), int> _playOn;
    private LibraryBinding<(string effect, uint who, double toX, double toY, double toZ), int> _lineFrom;
    private LibraryBinding<(int play, string change), bool> _change;
    private LibraryBinding<(int play, int fade), bool> _stop;
    private LibraryBinding<(string where, string tag), string> _pick;
    private readonly Dictionary<EntityId, int> _auras = [];
    private readonly Queue<(EntityId Who, string What)> _asked = new();      // a contract is called from the mod's own tick, not from a command
    private bool _shown;

    public override void OnLoad()
    {
        var l = Context.Libraries;
        _play = l.Bind(Effects.Server.Play);
        _playOn = l.Bind(Effects.Server.PlayOn);
        _lineFrom = l.Bind(Effects.Server.LineFrom);
        _change = l.Bind(Effects.Server.Change);
        _stop = l.Bind(Effects.Server.Stop);
        _pick = l.Bind(Effects.Server.Pick);
        _show = l.Bind(Effects.Client.Play);
        Commands.Register("cspark", ctx => _asked.Enqueue((ctx.Source.Player, "spark")), CommandPermission.Admin, description: "a hit of frost, whichever the library has");
        Commands.Register("caura", ctx => _asked.Enqueue((ctx.Source.Player, "aura")), CommandPermission.Admin, description: "a glow on you; again: it turns red and goes");
        Commands.Register("cbolt", ctx => _asked.Enqueue((ctx.Source.Player, "bolt")), CommandPermission.Admin, description: "a bolt that flies 10 m to the east and bursts");
        Context.Tick.Pre += OnTick;
    }

    private void OnTick(in TickInfo tick)
    {
        var world = Context.Libraries.World;
        if (world.Role == LibraryRole.Client) { ShowOnce(); return; }
        while (_asked.TryDequeue(out var ask))
        {
            if (World.Position(ask.Who) is not { } at) continue;
            switch (ask.What)
            {
                case "spark":
                    var effect = Answer(_pick.TryCall(world, ("hit", "frost")), "");        // "hit-frost tint=frost"
                    Log.Info($"spark: {effect}: play {Answer(_play.TryCall(world, (effect + " size=1.5", at.X, at.Y + 1, at.Z)), 0)}");
                    break;
                case "bolt":
                    Log.Info($"bolt: play {Answer(_lineFrom.TryCall(world, ("bolt-star fly=20 > hit-star", ask.Who.Value, at.X + 10, at.Y + 1, at.Z)), 0)}");
                    break;
                case "aura":
                    if (!_auras.Remove(ask.Who, out var number))
                    {
                        Log.Info($"aura: play {_auras[ask.Who] = Answer(_playOn.TryCall(world, ("aura-motes tint=holy in=300", ask.Who.Value)), 0)}");
                        break;
                    }
                    var red = Answer(_change.TryCall(world, (number, "tint=blood over=1000")), false);
                    var off = Answer(_stop.TryCall(world, (number, 2000)), false);
                    Log.Info($"aura {number}: {(red && off ? "off" : "was over")}");
                    break;
            }
        }
    }

    private T Answer<T>(LibraryResult<T> reply, T otherwise)
    {
        if (reply.Succeeded) return reply.Value;
        Log.Warn($"{reply.Reason} {reply.Remedy}");
        return otherwise;
    }

    // the client's member: once, for this player alone, on a joined client
    private void ShowOnce()
    {
        if (_shown || World.Position(Client.LocalPlayer) is not { } at) return;
        _shown = true;
        Log.Info($"shown to this player: {Answer(_show.TryCall(Context.Libraries.World, ("hit-star tint=orange size=0.5", at.X, at.Y + 1, at.Z)), 0)}");
    }
}
