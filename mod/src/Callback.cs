// SPDX-License-Identifier: MIT
using System.Reflection;
using System.Runtime.CompilerServices;
using Kiln;

namespace GlimmerFX;

/// <summary>Another mod's code, to be called later. Held by that mod's own assembly and only weakly by us: a mod that unloads while a bolt of it is in
/// the air is free at once.</summary>
internal sealed class Callback
{
    private static readonly ConditionalWeakTable<Assembly, List<Action<WorldPosition>>> Held = [];
    private readonly WeakReference<Action<WorldPosition>> _call;
    private readonly WeakReference<Assembly> _holder;

    internal Callback(Action<WorldPosition> call)
    {
        var (code, target) = (call.Method.Module.Assembly, call.Target?.GetType().Assembly);
        var holder = target is { IsCollectible: true } ? target : code;
        (_call, _holder) = (new(call), new(holder));
        var list = Held.GetOrCreateValue(holder);
        lock (list) list.Add(call);
    }

    internal void Run(WorldPosition at) { if (_call.TryGetTarget(out var call)) call(at); }

    internal void Drop()
    {
        if (!_call.TryGetTarget(out var call) || !_holder.TryGetTarget(out var holder) || !Held.TryGetValue(holder, out var list)) return;
        lock (list) list.Remove(call);
    }
}
