// SPDX-License-Identifier: MIT
using System.Diagnostics;
using System.Numerics;
using Kiln;

namespace GlimmerFX;

/// <summary>What the library needs from the game. The tests put a notebook in its place.</summary>
internal interface IStage
{
    /// <summary>Seconds.</summary>
    double Now { get; }
    /// <summary>The code that is running now belongs to the server's world: everybody near sees what it plays.</summary>
    bool Server { get; }
    /// <summary>The mod whose code called the library.</summary>
    string? Caller { get; }
    bool Loaded(string mod);
    /// <summary>Another object for each time the mod is loaded; null while Kiln does not say.</summary>
    object? Load(string mod);
    /// <summary>Another number for each world of that side.</summary>
    uint World(bool server);

    /// <summary>A file of a mod; null with the reason.</summary>
    byte[]? Read(string mod, string path, out string? why);

    /// <summary>Where somebody stands, in the server's world or in this player's. Only in that side's tick.</summary>
    WorldPosition? Where(bool server, EntityId who);
    /// <summary>Where somebody of the server's world looks: degrees from +Z to the right. Null when it cannot be told; a player's game never can yet.</summary>
    float? Facing(EntityId who);
    /// <summary>This player's game can say where somebody stands.</summary>
    bool Sees { get; }

    // drawing, for this player alone: only in the client's tick
    VfxHandle At(VfxId vfx, WorldPosition at, Quaternion? turn, float scale, VfxParams values, TimeSpan? lifetime);
    VfxHandle On(VfxId vfx, EntityId who, Slot slot, Offset offset, VfxParams values, TimeSpan? lifetime);
    void Stop(VfxHandle handle, bool immediate);
    void Move(VfxHandle handle, WorldPosition to, Quaternion? turn);
    void Set(VfxHandle handle, string name, float value);
    void Set(VfxHandle handle, Color tint);
}

internal sealed class GameStage : IStage
{
    private static readonly Stopwatch Clock = Stopwatch.StartNew();
    // through the contract the library itself is the current mod: this names the one that asked
    internal static Func<string?>? Asked;

    public double Now => Clock.Elapsed.TotalSeconds;
    // the same question Kiln's Vfx asks itself: a play goes on in the world it started in
    public bool Server => Client.IsDedicatedServer || (Client.IsHosting && Game.IsTickThread && !Client.IsClientThread);
    public string? Caller => Asked?.Invoke() ?? Mods.Current?.Id;
    public bool Loaded(string mod) => Mods.IsLoaded(mod) || Mods.Current?.Id == mod;       // a mod that is still in its OnLoad counts
    public object? Load(string mod) => Mods.Get(mod)?.Info;
    public uint World(bool server) => server ? Client.ServerWorldSession : Client.ClientWorldSession;

    public byte[]? Read(string mod, string path, out string? why)
    {
        // a mod that is in its OnLoad is in the list already, with its folder or package
        if (Mods.Get(mod)?.Directory is { Length: > 0 } at) return FxFile.Bytes(at, path, out why);
        why = "Kiln does not say where the mod is";
        return null;
    }

    public WorldPosition? Where(bool server, EntityId who)
    {
        if (!server && !Sees) return null;
        try { return server ? World_(who) : ClientItems.Position(who); }
        catch (Exception e) when (e is KilnUnavailableException or InvalidOperationException) { return null; }

        static WorldPosition? World_(EntityId who) => global::Kiln.World.Position(who);
    }

    public float? Facing(EntityId who)
    {
        try { return (float?)global::Kiln.World.Transform(who)?.YawDegrees; }
        catch (Exception e) when (e is KilnUnavailableException or InvalidOperationException) { return null; }
    }

    public bool Sees => ClientItems.ReadsAvailable;

    public VfxHandle At(VfxId vfx, WorldPosition at, Quaternion? turn, float scale, VfxParams values, TimeSpan? lifetime) => Vfx.PlayAt(vfx, at, turn, scale, values, lifetime);
    public VfxHandle On(VfxId vfx, EntityId who, Slot slot, Offset offset, VfxParams values, TimeSpan? lifetime) => Vfx.PlayOn(vfx, who, slot, offset, values, lifetime);
    public void Stop(VfxHandle handle, bool immediate) => Vfx.Stop(handle, immediate);
    public void Move(VfxHandle handle, WorldPosition to, Quaternion? turn) => Vfx.Move(handle, to, turn);
    public void Set(VfxHandle handle, string name, float value) => Vfx.Set(handle, name, value);
    public void Set(VfxHandle handle, Color tint) => Vfx.Set(handle, "color", tint);
}
