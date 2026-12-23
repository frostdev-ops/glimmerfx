// SPDX-License-Identifier: MIT
// The server's side of the panel. The panel is a second way to say things to a player's FxTry, the object behind /fx: it sends the same lines, and
// gets back how things stand. So chat and panel never disagree, and a line typed in chat moves the panel's knobs.
using System.Collections.Concurrent;
using Kiln;

namespace GlimmerFX;

/// <summary>What a panel asks. <paramref name="Number"/> counts its questions, so that it can tell an answer to the last one from an older one.</summary>
/// <param name="Number">Counts up with every question.</param>
/// <param name="Line">What to do, as after <c>/fx</c>; null: the panel was closed.</param>
internal sealed record PanelAsk(uint Number, string? Line);

/// <summary>How things stand on the server.</summary>
/// <param name="Number">The last question it has heard.</param>
/// <param name="Open">Open the panel.</param>
/// <param name="Effect">What is being tried; more than one effect when it has <c>;</c> or <c>&gt;</c>.</param>
/// <param name="Words">The adjustments: <c>tint=frost size=2</c>.</param>
/// <param name="Where">Where it plays.</param>
/// <param name="Repeats">Again and again.</param>
/// <param name="Playing">It is to be seen right now.</param>
/// <param name="Wrong">What was wrong with the last question; <see cref="PanelDesk.Refused"/> for somebody who may not ask; empty when nothing was.</param>
internal sealed record PanelState(uint Number, bool Open, string Effect, string Words, FxTry.Way Where, bool Repeats, bool Playing, string Wrong);

/// <param name="tries">The one object of a player that knows what they try.</param>
/// <param name="may">Whether a player may use <c>/fx</c>.</param>
/// <param name="shows">Whether a player's game has the panel and is still here.</param>
/// <param name="tell">Sends a player's game how things stand.</param>
internal sealed class PanelDesk(Func<EntityId, FxTry> tries, Func<EntityId, bool> may, Func<EntityId, bool> shows, Action<EntityId, PanelState> tell)
{
    internal const string Refused = "!refused";
    private const int Most = 256, Longest = 4096;

    private readonly ConcurrentQueue<(EntityId Who, PanelAsk Ask)> _asks = new();
    private readonly Dictionary<EntityId, PanelState> _open = [];

    /// <summary>Players with an open panel.</summary>
    internal int Open => _open.Count;

    /// <summary>Opens it on a player's screen; false when their game cannot show it.</summary>
    internal bool Show(EntityId who)
    {
        if (!shows(who)) return false;
        var number = _open.TryGetValue(who, out var was) ? was.Number : 0;
        Tell(who, Stands(who, number, "") with { Open = true });
        return true;
    }

    /// <summary>A question from a player's game, from any thread. The answer comes with the next tick.</summary>
    internal void Ask(EntityId who, PanelAsk ask)
    {
        if (_asks.Count < Most && !who.IsNone && ask.Line is not { Length: > Longest }) _asks.Enqueue((who, ask));
    }

    /// <summary>In the server's tick. Does nothing while nobody has a panel open.</summary>
    internal void Tick()
    {
        if (_asks.IsEmpty && _open.Count == 0) return;
        while (_asks.TryDequeue(out var a)) Answer(a.Who, a.Ask);
        if (_open.Count == 0) return;
        foreach (var (who, last) in _open.ToArray())
        {
            if (!shows(who)) { Close(who); continue; }
            // it ended by itself, or somebody typed a line in chat
            var now = Stands(who, last.Number, last.Wrong);
            if (now != last) Tell(who, now);
        }
    }

    private void Answer(EntityId who, PanelAsk ask)
    {
        if (ask.Line is not { } line) { if (_open.ContainsKey(who)) Close(who); return; }
        if (!may(who))
        {
            if (_open.ContainsKey(who)) Close(who);
            tell(who, new(ask.Number, false, "", "", default, false, false, Refused));
            return;
        }
        var wrong = tries(who).Do(line, _ => { });      // the panel shows by itself what chat is told
        Tell(who, Stands(who, ask.Number, wrong ?? ""));
    }

    private PanelState Stands(EntityId who, uint number, string wrong)
    {
        var one = tries(who);
        return new(number, false, one.Effect, one.Adjustments, one.Where, one.Repeats, one.Now is { IsPlaying: true }, wrong);
    }

    private void Tell(EntityId who, PanelState state)
    {
        _open[who] = state with { Open = false };
        tell(who, state);
    }

    /// <summary>Nothing goes on playing for a panel that is gone.</summary>
    private void Close(EntityId who)
    {
        _open.Remove(who);
        tries(who).Do("stop", _ => { });
    }
}
