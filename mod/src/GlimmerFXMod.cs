// SPDX-License-Identifier: MIT
using Kiln;
using Offers = Kiln.Contracts.Glimmerfx;

namespace GlimmerFX;

public sealed class GlimmerFXMod : Mod
{
    private readonly Dictionary<EntityId, FxTry> _tries = [];
    private PanelWire? _panel;

    public override void OnLoad()
    {
        Fx.Warn = Log.Warn;
        GameStage.Asked = () => Context.Libraries.Caller;
        Fx.Wire = GameWire.Open();
        Offer(new(() => Context.Libraries.Caller));
        Context.Tick.Pre += OnServerTick;
        if (!Client.IsDedicatedServer) Client.Tick += OnClientTick;
        _panel = new(Tries, who => Commands.Find("fx") is { } fx && Commands.Allowed(CommandSource.ForPlayer(who), fx), Context.DataDirectory, Log);
        Commands.Register("fx", Try, CommandPermission.Admin, FxTry.Usage, "shows the library's effects in front of you, for you alone");
        Log.Info($"{Fx.ModId}: {Fx.All.Count(i => i.Steps.Count == 0)} effects, {Fx.All.Count(i => i.Steps.Count > 0)} sequence(s)");
    }

    public override void OnUnload()
    {
        _panel?.Close();
        Fx.Reset();
        GameStage.Asked = null;
        Fx.Wire = new GameWire(null);
    }

    // The server and a player's game need a member each: Kiln binds one to the tick it is called in.
    private void Offer(Contract c)
    {
        var l = Context.Libraries;
        l.Provide(Offers.Server.Play, a => Yes(c.Play(a)));
        l.Provide(Offers.Server.PlayOn, a => Yes(c.PlayOn(a)));
        l.Provide(Offers.Server.Line, a => Yes(c.Line(a)));
        l.Provide(Offers.Server.LineFrom, a => Yes(c.LineFrom(a)));
        l.Provide(Offers.Server.Between, a => Yes(c.Between(a)));
        l.Provide(Offers.Server.Change, a => Yes(c.Change(a)));
        l.Provide(Offers.Server.Move, a => Yes(c.Move(a)));
        l.Provide(Offers.Server.MoveLine, a => Yes(c.MoveLine(a)));
        l.Provide(Offers.Server.Stop, a => Yes(c.Stop(a)));
        l.Provide(Offers.Server.See, a => Yes(c.See(a)));
        l.Provide(Offers.Server.Playing, a => Yes(c.Playing(a)));
        l.Provide(Offers.Server.Look, a => Yes(c.Look(a)));
        l.Provide(Offers.Server.Position, a => Yes(c.Position(a)));
        l.Provide(Offers.Server.Ends, a => Yes(c.Ends(a)));
        l.Provide(Offers.Server.TimeLeft, a => Yes(c.TimeLeft(a)));
        l.Provide(Offers.Server.Find, a => Yes(c.Find(a)));
        l.Provide(Offers.Server.Pick, a => Yes(c.Pick(a)));
        l.Provide(Offers.Server.Info, a => Yes(c.Info(a)));
        l.Provide(Offers.Server.AddFile, a => Yes(c.AddFile(a)));

        l.Provide(Offers.Client.Play, a => Yes(c.Play(a)));
        l.Provide(Offers.Client.PlayOn, a => Yes(c.PlayOn(a)));
        l.Provide(Offers.Client.Line, a => Yes(c.Line(a)));
        l.Provide(Offers.Client.LineFrom, a => Yes(c.LineFrom(a)));
        l.Provide(Offers.Client.Between, a => Yes(c.Between(a)));
        l.Provide(Offers.Client.Change, a => Yes(c.Change(a)));
        l.Provide(Offers.Client.Move, a => Yes(c.Move(a)));
        l.Provide(Offers.Client.MoveLine, a => Yes(c.MoveLine(a)));
        l.Provide(Offers.Client.Stop, a => Yes(c.Stop(a)));
        l.Provide(Offers.Client.Playing, a => Yes(c.Playing(a)));
        l.Provide(Offers.Client.Look, a => Yes(c.Look(a)));
        l.Provide(Offers.Client.Position, a => Yes(c.Position(a)));
        l.Provide(Offers.Client.Ends, a => Yes(c.Ends(a)));
        l.Provide(Offers.Client.TimeLeft, a => Yes(c.TimeLeft(a)));
        l.Provide(Offers.Client.Find, a => Yes(c.Find(a)));
        l.Provide(Offers.Client.Pick, a => Yes(c.Pick(a)));
        l.Provide(Offers.Client.Info, a => Yes(c.Info(a)));
        l.Provide(Offers.Client.AddFile, a => Yes(c.AddFile(a)));

        static LibraryAnswer<T> Yes<T>(T value) => LibraryAnswer<T>.Accept(value);
    }

    private double _forget;

    private void OnServerTick(in TickInfo tick)
    {
        Fx.Tick(server: true);
        var now = Fx.Stage.Now;
        _panel?.Tick();
        foreach (var one in _tries.Values) one.Tick(now);
        Forget(now);
    }

    private void OnClientTick(in TickInfo tick)
    {
        Fx.Tick(server: false);
        // a player who has joined a game has no server tick
        if (!Client.IsHosting) Forget(Fx.Stage.Now);
    }

    private void Forget(double now)
    {
        if (now < _forget && !Catalog.Unstamped) return;
        _forget = now + 5;
        Catalog.Forget(Fx.Stage.Loaded);
    }

    private void Try(CommandContext ctx)
    {
        var who = ctx.Source.Player;
        if (string.IsNullOrWhiteSpace(ctx.ArgText) && _panel?.Show(who) == true) return;
        if (Tries(who).Do(ctx.ArgText, ctx.Reply) is { } wrong) ctx.Fail(wrong);
    }

    private FxTry Tries(EntityId who) => _tries.TryGetValue(who, out var one) ? one
        : _tries[who] = new(who, w => w.IsNone || World.Transform(w) is not { } t ? null : (t.Position, t.Rotation), Looks);

    private static WorldPosition? Looks(EntityId who)
    {
        try { return Players.GroundAimPoint(who, 20)?.Position; }
        catch (KilnUnavailableException) { return null; }       // then it is in front of them
    }
}
