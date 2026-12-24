// SPDX-License-Identifier: MIT
using System.Numerics;
using Kiln;

namespace GlimmerFX;

/// <summary>Plays the library's effects. In a server's code every player near who has the library sees them; in a client's code only that player does.
/// Any thread, but what a thread of your own plays on a player who hosts is for that player alone: play what all should see in the server's tick. Nothing
/// here throws for a wrong name or a wrong word: the log says it once, with what would be right. What a mod started ends when it unloads and when the world
/// closes.</summary>
public static class Fx
{
    /// <summary>The library's mod id: <c>"glimmerfx:hit-star"</c> is the same effect in a block file.</summary>
    public const string ModId = "glimmerfx";

    internal static readonly Engine Everybody = new(server: true), Local = new(server: false);
    internal static IStage Stage = new GameStage();
    internal static IWire Wire = new GameWire(null);
    internal static Action<string> Warn = _ => { };
    private static readonly HashSet<string> Said = [];

    // ---- play ----

    /// <summary>Plays an effect or a sequence. One that goes from one point to another (<see cref="FxInfo.Line"/>) is 10 m long here and goes where
    /// <see cref="FxLook.Turn"/> looks; <see cref="Line"/> gives it its end. On somebody and without a turn it goes the way they look when it starts; what a
    /// player's own game plays goes to +Z then, because Kiln cannot tell a client yet where somebody looks.</summary>
    /// <param name="effect">Its name, or a line of text with what is different: <c>"hit-star tint=frost size=2"</c>, <c>"wave-light size=0.5; hit-star up=1.3 at=300"</c>.</param>
    /// <param name="at">A <see cref="WorldPosition"/>, a player or creature (<see cref="EntityId"/>), or <see cref="On"/>.</param>
    /// <param name="look">What is different, in C#. It wins over the words behind a name. In a text with several effects it is for all of them, and a tint
    /// that one of them has in the text stays.</param>
    public static FxPlay Play(string effect, FxPlace at, FxLook? look = null) => Start(effect, look, at, null, [], null, 0);

    /// <summary>From one end to the other. Ends that are somebody are followed. What is no line itself stands at the start and faces the end.</summary>
    public static FxPlay Line(string effect, FxPlace from, FxPlace to, FxLook? look = null) => Start(effect, look, from, to, [], null, 0);

    /// <summary>Flies from one end to the other and ends there; <see cref="FxPlay.Then(string)"/> says what comes next. An end that is somebody is
    /// followed.</summary>
    /// <param name="effect">Its name, or a line of text.</param>
    /// <param name="from">Where it starts.</param>
    /// <param name="to">Where it arrives.</param>
    /// <param name="look">What is different.</param>
    /// <param name="metresPerSecond">How fast it flies. It arrives when it was going to, also when its end moves.</param>
    /// <param name="arc">How many metres it rises above the straight way.</param>
    public static FxPlay Fly(string effect, FxPlace from, FxPlace to, FxLook? look = null, float metresPerSecond = 20, float arc = 0) => Start(effect, look, from, to, [], metresPerSecond, arc);

    /// <summary>Flies along a path, in a smooth curve through every point.</summary>
    public static FxPlay Fly(string effect, IReadOnlyList<FxPlace> path, FxLook? look = null, float metresPerSecond = 20)
    {
        if (path is null || path.Count < 2) return Start(effect, look, default, default(FxPlace), [], metresPerSecond, 0);
        var stage = Stage;
        var via = path.Skip(1).Take(Math.Min(path.Count - 2, 64)).Select(p => p.Who.IsNone ? p.At : stage.Where(stage.Server, p.Who) ?? default).Where(p => p != default);
        return Start(effect, look, path[0], path[^1], [.. via], metresPerSecond, 0);
    }

    /// <summary>Ends everything your mod started.</summary>
    public static void StopAll()
    {
        if (Caller is not { } mod) return;
        Everybody.StopAll(mod);
        Local.StopAll(mod);
    }

    // ---- places and directions ----

    /// <summary>On a player or creature. Without a slot and an offset the effect goes where it belongs: an aura round the body, a ring to the feet, a cast
    /// to the right hand, a line from the right hand to the chest.</summary>
    /// <param name="who">The player or creature.</param>
    /// <param name="slot">A part of the body; <see cref="Slot.Root"/> is between the feet.</param>
    /// <param name="up">Metres above it.</param>
    /// <param name="ahead">Metres ahead of it.</param>
    /// <param name="side">Metres to its right.</param>
    public static FxPlace On(EntityId who, Slot? slot = null, float up = 0, float ahead = 0, float side = 0) => new(who, slot, new(side, up, ahead));

    /// <summary>A turn for <see cref="FxLook.Turn"/> that looks along a direction, such as the way out of a wall.</summary>
    public static Quaternion Towards(Vector3 direction) => Show.Towards(direction);

    /// <summary>A turn for <see cref="FxLook.Turn"/> that looks from one place to another.</summary>
    public static Quaternion Towards(WorldPosition from, WorldPosition to) => Show.Towards(Show.Way(from, to));

    // ---- find ----

    /// <summary>Every effect and sequence, by name.</summary>
    public static IReadOnlyList<FxInfo> All => Catalog.All;

    /// <summary>What the library knows about one; null when there is none of that name.</summary>
    public static FxInfo? Info(string name) => Catalog.Info(name ?? "");

    /// <summary>Those that fit, best first: <c>Fx.Find(where: "hit", tag: "frost")</c>.</summary>
    /// <param name="where"><see cref="FxInfo.Where"/>.</param>
    /// <param name="tag">One of <see cref="FxInfo.Tags"/>.</param>
    /// <param name="ofClass"><see cref="FxInfo.Class"/>.</param>
    public static IReadOnlyList<FxInfo> Find(string? where = null, string? tag = null, string? ofClass = null)
    {
        var wrong = new List<string>();
        var found = Catalog.Find(where, tag, ofClass, wrong);
        Say(wrong);
        return found;
    }

    /// <summary>One that fits, ready to play, in the tag's colour: <c>Pick("hit", "frost")</c> is <c>"hit-frost tint=frost"</c>. Without one of that tag it
    /// takes a plain one of the same kind in that colour, so there is always something to see.</summary>
    public static string Pick(string where, string? tag = null, string? ofClass = null)
    {
        var wrong = new List<string>();
        var picked = Catalog.Pick(where ?? "", tag, ofClass, wrong);
        Say(wrong);
        return picked;
    }

    /// <summary>What is wrong with a line of text, with what would be right; null when it is fine. For your tests and your config.</summary>
    public static string? Check(string effect)
    {
        var wrong = new List<string>();
        Catalog.Plan(effect ?? "", wrong, Caller);
        return wrong.Count == 0 ? null : string.Join("\n", wrong);
    }

    /// <summary>A single effect for Kiln's own calls, like <c>Vfx.PlayAt</c>. A sequence has none, for only this library plays it: that and a wrong name
    /// give <see cref="VfxId.None"/>, which plays nothing. What burns needs <see cref="FxTint.Fire"/> as its colour there.</summary>
    public static VfxId Id(string name)
    {
        var info = Info(name);
        if (info is null) Say([Catalog.NoSuch(name ?? "")]);
        else if (info.Groups is not null) Say([$"\"{name}\" is a sequence: only Fx.Play plays it"]);
        return info is null or { Groups: not null } ? VfxId.None : info.Block;
    }

    // ---- your own sequences ----

    /// <summary>Adds a sequence of your own: <c>Fx.Add("my-mod:nova", "wave-light size=0.5", "hit-star up=1.3 at=300 tint=#ffd080")</c>. Then it plays like
    /// any effect. The tints in it are its colours for as long as a play asks for no other. Its name starts with your mod's id, so it never collides with a
    /// later effect of the library. Added again it takes the place of the old one.</summary>
    /// <returns>False when something is wrong, or when another mod has one of that name; the log says which word.</returns>
    public static bool Add(string name, params string[] steps)
    {
        var wrong = new List<string>();
        var added = Catalog.Add(Caller, name ?? "", steps ?? [], wrong);
        Say(wrong);
        return added;
    }

    // ---- your own effects and motions ----

    /// <summary>Makes an effect of your own play like one of the library's: <c>Fx.AddEffect("my-mod:slash", new() { Seconds = 0.8, Where = "hit", Up = 1.2 })</c>.
    /// The name is the block's: your mod's id, a colon, and its name in your block file. Then <see cref="Play"/>, sequences, <c>/fx</c> and the contract
    /// know it. Added again it takes the place of the old one.</summary>
    /// <returns>False when something is wrong, or when another mod has one of that name; the log says what.</returns>
    public static bool AddEffect(string name, FxEffect effect)
    {
        var wrong = new List<string>();
        var added = Catalog.AddEffect(Caller, name ?? "", effect ?? new(), wrong);
        Say(wrong);
        return added;
    }

    /// <summary>Gives a motion a name, for <c>motion=my-mod:swoop</c> behind an effect in a text. The name is your mod's id, a colon and a word. Added
    /// again it takes the place of the old one.</summary>
    /// <returns>False when something is wrong with it, or when another mod has one of that name; the log says what.</returns>
    public static bool AddMotion(string name, FxMotion motion)
    {
        var wrong = new List<string>();
        var added = Catalog.AddMotion(Caller, name ?? "", motion ?? new(), wrong);
        Say(wrong);
        return added;
    }

    /// <summary>Reads a file of your mod, <c>glimmer/my-effect.json</c>, and adds its effects, motions and sequences, each with your mod's id in front.
    /// The Effect Builder writes these files.</summary>
    /// <returns>False when something is wrong: the log says where in the file, and what would be right. What is fine in the file is added all the same.</returns>
    public static bool AddFile(string path)
    {
        var wrong = new List<string>();
        var added = FxFile.Add(Caller, path ?? "", wrong);
        Say(wrong);
        return added;
    }

    // ---- inside ----

    internal static string? Caller => Engine.ActingFor ?? Stage.Caller;

    private static FxPlay Start(string effect, FxLook? look, FxPlace from, FxPlace? to, WorldPosition[] via, float? fly, float arc)
    {
        var (wrong, owner, stage) = (new List<string>(), Caller, Stage);
        effect ??= "";
        var plan = Catalog.Plan(effect, wrong, owner);
        var engine = stage.Server ? Everybody : Local;
        if (fly is { } speed)
        {
            // what the text says itself wins; a step that has its own place on the way stays there
            if (plan.Groups.Length == 0) plan = plan with { Groups = [[new FxStep(effect.Split(' ')[0])]] };
            plan = plan with { Groups = [plan.Groups[0].Select(s => s.Along is null ? s with { Fly = s.Fly ?? (speed > 0 ? speed : 20), Arc = s.Arc ?? arc } : s).ToArray(), .. plan.Groups[1..]] };
        }
        var nowhere = from.Nowhere || to is { Nowhere: true };
        if (nowhere) wrong.Add($"\"{effect}\" has no place to play: the {(to is null ? "place" : "start or the end")} is empty, or that player or creature is EntityId.None");
        Say(wrong, owner);

        var all = plan.Own.With(look);
        var show = new Show(plan, all, from, to) { Effect = effect, Owner = owner, Via = via };
        var audience = new Audience();
        audience.Take(all);
        var play = new FxPlay(engine, show, audience, stage.World(engine.Server)) { Effect = effect, Mod = owner is null ? null : stage.Load(owner) };
        // Nothing to see and nothing to wait for: it is over before it began.
        var empty = nowhere || !plan.Groups.Any(g => g.Any(s => s.Fly is not null || Catalog.Info(s.Name) is not null));
        if (empty || !engine.Add(play)) (show.Over, show.Lost, play.LeftOut) = (true, nowhere, !empty);
        return play;
    }

    /// <summary>Each thing that is wrong is said once.</summary>
    internal static void Say(IReadOnlyCollection<string> wrong, string? owner = null)
    {
        if (wrong.Count == 0) return;
        owner ??= Caller;
        foreach (var what in wrong)
        {
            var line = Readable(owner is null or ModId ? what : $"\"{owner}\": {what}");
            lock (Said)
            {
                if (Said.Count >= 500 || !Said.Add(line)) continue;
            }
            Warn(line);
        }

        // it repeats what somebody wrote, or what stood in a file: one line of the log, and no page of it
        static string Readable(string line)
        {
            if (line.Length > 1000) line = line[..1000] + "...";
            return line.Any(char.IsControl) ? string.Concat(line.Select(c => char.IsControl(c) ? ' ' : c)) : line;
        }
    }

    internal static void Send(FxPeer to, byte[] note)
    {
        if (to.Here) Local.Receive(note);
        else Wire.Send(to, note);
    }

    /// <summary>One tick of the server's or of this player's world.</summary>
    internal static void Tick(bool server) => (server ? Everybody : Local).Tick();

    internal static void Reset()
    {
        Everybody.Close();
        Local.Close();
        lock (Said) Said.Clear();
    }
}
