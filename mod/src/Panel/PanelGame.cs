// SPDX-License-Identifier: MIT
// The panel in a player's game: its window, the strip that stays while they walk, its keys, and the way to the server. Nothing of it runs while it is
// closed: the windows and keys are made when it is first opened, and it listens to the game's tick only while it is open.
#pragma warning disable KILNX033  // the game-look widget set
using Kiln;

namespace GlimmerFX;

/// <summary>The way between a panel and the server. A host's own game hands it over; everybody else has a channel, which nobody is required to have.</summary>
internal sealed class PanelWire
{
    internal const string Name = Fx.ModId + ":panel";
    private readonly NetChannel? _channel;
    private readonly PanelDesk _desk;
    private readonly PanelGame? _game;

    internal PanelWire(Func<EntityId, FxTry> tries, Func<EntityId, bool> may, string folder, Logger log)
    {
        _desk = new(tries, may, Shows, Tell);
        var draws = !Client.IsDedicatedServer && Ui.Available;
        if (draws) _game = new(Ask, folder, log);
        // A game that cannot draw does not open the channel, so the server knows and answers /fx in chat.
        if (Network.Available && (draws || Client.IsDedicatedServer))
            _channel = Network.Channel(Name, "1", required: false)
                .Register<PanelAsk>(1, Write, ReadAsk, (ask, from) => _desk.Ask(from.Player, ask), NetDirection.ToServer)
                .Register<PanelState>(2, Write, ReadState, (state, _) => _game?.Receive(state), NetDirection.ToClient);
    }

    /// <summary>Opens the panel for somebody who wrote <c>/fx</c>; false when their game has none.</summary>
    internal bool Show(EntityId who) => _desk.Show(who);

    /// <summary>In the server's tick.</summary>
    internal void Tick() => _desk.Tick();

    internal void Close() => _game?.Dispose();

    // the host's own player, as the server knows them
    private EntityId _host;
    private static bool Host(EntityId who) => Client.IsHosting && Game.IsHostPlayer(who);

    private bool Shows(EntityId who) => !who.IsNone && (Host(who) ? _game is not null : _channel is not null && Network.PeerOf(who) is { State: NetPeerState.Ready } peer && peer.HasChannel(Name));

    private void Tell(EntityId who, PanelState state)
    {
        if (Host(who))
        {
            _host = who;
            _game?.Receive(state);
        }
        else if (_channel is not null && Network.PeerOf(who) is { } peer) _channel.SendTo(peer, state);
    }

    private void Ask(PanelAsk ask)
    {
        if (Client.IsHosting) _desk.Ask(_host, ask);
        else if (_channel is { ReachesServer: true }) _channel.SendToServer(ask);
    }

    internal static void Write(PanelAsk a, NetWriter w)
    {
        w.UInt32(a.Number);
        w.Bool(a.Line is not null);
        if (a.Line is not null) w.String(a.Line);
    }

    internal static PanelAsk ReadAsk(ref NetReader r) => new(r.UInt32(), r.Bool() ? r.String() : null);

    internal static void Write(PanelState s, NetWriter w)
    {
        w.UInt32(s.Number);
        w.Byte((byte)((s.Open ? 1 : 0) | (s.Repeats ? 2 : 0) | (s.Playing ? 4 : 0)));
        w.Byte((byte)s.Where);
        w.String(s.Effect);
        w.String(s.Words);
        w.String(s.Wrong);
    }

    internal static PanelState ReadState(ref NetReader r)
    {
        var (number, flags, where) = (r.UInt32(), r.Byte(), r.Byte());
        return new(number, (flags & 1) != 0, r.String(), r.String(), (FxTry.Way)where, (flags & 2) != 0, (flags & 4) != 0, r.String());
    }
}

internal sealed class PanelGame : IDisposable
{
    private readonly PanelModel _m = new();
    private readonly PanelPage _page;
    private readonly UiKit _kit = new(), _stripKit = new();
    private readonly Action<PanelAsk> _ask;
    private readonly string _folder;
    private readonly Logger _log;
    private PanelStills? _stills;
    private UiScreen? _screen;
    private UiWindow? _strip;
    private KeyBinding? _walk, _previous, _next, _play;
    private bool _up;
    private volatile bool _walking;

    private readonly Func<bool> _inWorld;
    private readonly Action<Action> _post;

    /// <param name="ask">The way to the server.</param>
    /// <param name="folder">The mod's data folder on this computer.</param>
    /// <param name="log">The mod's log.</param>
    /// <param name="inWorld">Whether the player is in a world. The tests have none.</param>
    /// <param name="post">What brings work to the game's own thread. In the tests nothing steps a player's world.</param>
    internal PanelGame(Action<PanelAsk> ask, string folder, Logger log, Func<bool>? inWorld = null, Action<Action>? post = null) =>
        (_page, _ask, _folder, _log, _inWorld, _post) = (new(_m), ask, folder, log, inWorld ?? (() => Client.InGame), post ?? Client.Post);

    internal bool Up => _up;
    internal bool Walking => _walking;
    internal UiScreen? Screen => _screen;

    private static PanelText Texts => PanelText.For(GameLanguage.Current);
    private static double Now => Environment.TickCount64 / 1000.0;

    /// <summary>What the server says, from any thread.</summary>
    internal void Receive(PanelState state) => _post(() =>
    {
        if (!_up && !state.Open) return;        // the last word to a panel that was just closed
        lock (_m.Gate) _m.Hear(state);
        if (state.Open) Open();
    });

    private void Open()
    {
        if (!_up)
        {
            Make();
            _up = true;
            Client.Tick += OnTick;
            lock (_m.Gate) { _m.Refresh(); _m.Reveal = true; }
        }
        Back();
    }

    private void Make()
    {
        if (_screen is not null) return;
        var t = Texts;
        _stills = new();
        _screen = Ui.Screen(PanelText.Ui("panel/title"), Draw, new UiScreenOptions
        {
            Width = PanelPage.WindowWidth, Height = PanelPage.WindowHeight, Position = (0.99f, 0.5f), RememberPlacement = true, PlacementId = "panel", DimBackground = false,
        });
        _strip = Ui.Window(t["panel/title"], DrawStrip, new UiWindowOptions
        {
            Interactive = false, StartOpen = false, Width = PanelPage.StripWidth, Height = PanelPage.StripHeight, Position = (0.99f, 0.5f), FirstUsePivot = (1, 0.5f),
            PlacementId = "panel-strip", Movable = false, Resizable = false, TitleBar = false,
        });
        var category = t["key/category"];
        _walk = KeyBindings.Register(Fx.ModId + ".panel.walk", "F4", Turn, t["key/walk"], category);
        _previous = KeyBindings.Register(Fx.ModId + ".panel.previous", "Left", () => InWalk(m => m.Step(-1)), t["key/previous"], category);
        _next = KeyBindings.Register(Fx.ModId + ".panel.next", "Right", () => InWalk(m => m.Step(1)), t["key/next"], category);
        _play = KeyBindings.Register(Fx.ModId + ".panel.play", "Down", () => InWalk(m => m.Play()), t["key/play"], category);
        Keys();
        ReadMixes();
    }

    // A key that is off is the game's.
    private void Keys()
    {
        if (_walk is null) return;
        _walk.Enabled = _up;
        _previous!.Enabled = _next!.Enabled = _play!.Enabled = _up && _walking;
    }

    private void InWalk(Action<PanelModel> what) { if (_walking) lock (_m.Gate) what(_m); }

    private void Turn()
    {
        if (!_up) return;
        if (_walking) Back(); else Walk();
    }

    /// <summary>The mouse goes back to the game, the effect goes on.</summary>
    private void Walk()
    {
        _walking = true;
        _screen!.Close();
        _strip!.Show();
        Keys();
    }

    private void Back()
    {
        _walking = false;
        _strip!.Hide();
        _screen!.Open();
        Keys();
    }

    private void OnTick(in TickInfo tick) => Step();

    /// <summary>One step of the player's world while the panel is open.</summary>
    internal void Step()
    {
        if (!_up) return;
        // Esc, the X, or the way out of the world
        if (!_inWorld() || !_walking && _screen is not { IsOpen: true }) { End(); return; }
        IReadOnlyList<PanelAsk> due;
        lock (_m.Gate)
        {
            due = _m.Due(Now);
            if (_m.Unsaved) WriteMixes();
        }
        foreach (var ask in due) _ask(ask);
    }

    private void End()
    {
        if (!_up) return;
        (_up, _walking) = (false, false);
        Client.Tick -= OnTick;
        _strip!.Hide();
        _screen!.Close();
        Keys();
        PanelAsk last;
        lock (_m.Gate) last = _m.Closed();
        _ask(last);
    }

    public void Dispose()
    {
        if (_up) Client.Tick -= OnTick;
        _up = false;
        _stills?.Dispose();
    }

    // ---- drawing, on the render thread ----

    private static string KeyName(KeyBinding? key) => key is null || key.Key.IsNone ? "?" : KeyBindings.HintKey(key) ?? key.Key.ToString();

    private void Draw(UiDraw ui)
    {
        var canvas = new PanelCanvas(_kit.Begin(ui), _stills!);
        PanelWish wish;
        lock (_m.Gate) wish = _page.Draw(canvas, Texts, Now, KeyName(_walk));
        if (wish == PanelWish.Walk) _post(() => { if (_up) Walk(); });
        else if (wish == PanelWish.Take) _post(Take);
    }

    private void DrawStrip(UiDraw ui)
    {
        var canvas = new PanelCanvas(_stripKit.Begin(ui), _stills!);
        lock (_m.Gate) _page.Strip(canvas, Texts, KeyName(_walk), KeyName(_previous), KeyName(_next), KeyName(_play));
    }

    // ---- files of the player's own, in the mod's data folder ----

    private void Take()
    {
        lock (_m.Gate)
        {
            if (_m.Effect.Length == 0) return;
            var lines = PanelTake.All(_m, DateTime.Now);
            _log.Info("taken from the panel:\n" + lines);
            var path = Path.Combine(_folder, PanelTake.FileName);
            try
            {
                Directory.CreateDirectory(_folder);
                File.AppendAllText(path, lines + "\n");
                var copied = Client.ClipboardAvailable && Client.CopyToClipboard(lines) == ClipboardResult.Copied;
                _m.Note = Texts[copied ? "take/copied" : "take/written", path];
            }
            catch (Exception e) when (e is IOException or UnauthorizedAccessException)
            {
                _m.Note = Texts["take/failed", path];
                _log.Warn($"{path}: {e.Message}");
            }
        }
    }

    private string Mixes => Path.Combine(_folder, "colours.txt");

    private void ReadMixes()
    {
        try
        {
            if (!File.Exists(Mixes)) return;
            lock (_m.Gate)
                foreach (var line in File.ReadLines(Mixes).Take(PanelModel.MostMixes))
                    if (FxTint.Read(line.Trim()) is { } colour) _m.Mixes.Add(colour);
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException) { _log.Warn($"{Mixes}: {e.Message}"); }
    }

    private void WriteMixes()
    {
        _m.Unsaved = false;
        try
        {
            Directory.CreateDirectory(_folder);
            File.WriteAllLines(Mixes, _m.Mixes.Select(PanelModel.Hex));
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException) { _log.Warn($"{Mixes}: {e.Message}"); }
    }
}
