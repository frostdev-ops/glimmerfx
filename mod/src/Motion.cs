// SPDX-License-Identifier: MIT
using System.Numerics;
using Kiln;

namespace GlimmerFX;

/// <summary>An <see cref="FxMotion"/> that has been checked, ready to be asked where it is. It never changes, so plays share it. The formulas are
/// those of the keyframe module (shaders/motion-keys.hlsl) and of the Effect Builder, in float32.</summary>
internal sealed class Motion
{
    internal const int MostKeys = 32;
    internal const float MostAt = 600_000, MostPlace = 64, MostTurn = 3600;
    internal static readonly string[] Names = ["place", "turn", "size", "brightness", "count", "tint"];
    private static readonly int[] Wide = [3, 2, 1, 1, 1, 3];
    internal const int Place = 0, Turn = 1, Size = 2, Brightness = 3, Count = 4, Tint = 5;

    /// <summary>One track: a time, <paramref name="Wide"/> numbers and an ease for each key.</summary>
    internal sealed record Track(float[] At, float[] To, FxEase[] Ease);

    internal readonly Track?[] Tracks;
    internal readonly bool Curved, Loop;
    private readonly float _long;       // when a loop begins again, ms

    internal static readonly Motion None = new(new Track?[6], false, false);

    internal Motion(Track?[] tracks, bool curved, bool loop)
    {
        (Tracks, Curved, Loop) = (tracks, curved, loop);
        foreach (var t in tracks) if (t is not null) _long = Math.Max(_long, t.At[^1]);
    }

    /// <summary>It takes the effect somewhere or turns it, which Kiln cannot do to what is attached to somebody.</summary>
    internal bool Moving => Tracks[Place] is not null || Tracks[Turn] is not null;

    internal bool Tinted => Tracks[Tint] is not null;

    /// <summary>What it holds at a moment. A track that is not there changes nothing.</summary>
    internal readonly record struct Held(Vector3 Place, float Yaw, float Pitch, float Size, float Brightness, float Count, Color? Tint)
    {
        internal static readonly Held Still = new(default, 0, 0, 1, 1, 1, null);
    }

    internal Held At(double time)
    {
        var ms = Loop && _long > 0 ? time % _long : time;
        var now = Held.Still;
        Span<float> v = stackalloc float[3];
        if (Value(Place, ms, v)) now = now with { Place = new(v[0], v[1], v[2]) };
        if (Value(Turn, ms, v)) now = now with { Yaw = v[0], Pitch = v[1] };
        if (Value(Size, ms, v)) now = now with { Size = v[0] };
        if (Value(Brightness, ms, v)) now = now with { Brightness = v[0] };
        if (Value(Count, ms, v)) now = now with { Count = v[0] };
        if (Value(Tint, ms, v)) now = now with { Tint = new Color(Shown(v[0]), Shown(v[1]), Shown(v[2])) };
        return now;
    }

    // the time in float64: a loop that has run for hours would go in jerks
    private bool Value(int which, double ms, Span<float> into)
    {
        if (Tracks[which] is not { } t) return false;
        var (wide, last) = (Wide[which], t.At.Length - 1);
        var i = 0;
        while (i < last && ms >= t.At[i + 1]) i++;
        var e = i == last ? 0 : Eased(t.Ease[i], (float)Math.Clamp((ms - t.At[i]) / (t.At[i + 1] - t.At[i]), 0, 1));
        for (var c = 0; c < wide; c++)
        {
            float Key(int k) => which == Tint ? Linear(t.To[k * wide + c]) : t.To[k * wide + c];
            var (p1, p2) = (Key(i), Key(Math.Min(i + 1, last)));
            if (which != Place || !Curved) { into[c] = p1 + (p2 - p1) * e; continue; }
            // Catmull-Rom through the keys, the ends doubled
            var (p0, p3) = (Key(Math.Max(i - 1, 0)), Key(Math.Min(i + 2, last)));
            into[c] = 0.5f * (2 * p1 + e * (p2 - p0 + e * (2 * p0 - 5 * p1 + 4 * p2 - p3 + e * (3 * (p1 - p2) + p3 - p0))));
        }
        return true;
    }

    /// <summary>How far the next key's value has come at <paramref name="u"/> of the way to it.</summary>
    internal static float Eased(FxEase ease, float u) => ease switch
    {
        FxEase.Soft => u * u * (3 - 2 * u),
        FxEase.In => u * u,
        FxEase.Out => 1 - (1 - u) * (1 - u),
        FxEase.Hold => 0,
        _ => u,
    };

    // colours are mixed as light adds up
    private static float Linear(float c) => c <= 0.04045f ? c / 12.92f : MathF.Pow((c + 0.055f) / 1.055f, 2.4f);
    private static byte Shown(float c)
    {
        c = Math.Clamp(c, 0, 1);
        var s = c <= 0.0031308f ? c * 12.92f : 1.055f * MathF.Pow(c, 1 / 2.4f) - 0.055f;
        return (byte)Math.Clamp(MathF.Round(s * 255), 0, 255);
    }

    // ---- from C# and from a file ----

    /// <summary>Checks a motion; null when something is wrong, which goes into the list with its place: <c>place[1]: ...</c>.</summary>
    internal static Motion? Of(FxMotion motion, List<string> wrong)
    {
        var before = wrong.Count;
        var tracks = new Track?[6];
        tracks[Place] = Read(Place, motion.Place, k => (k.At, k.Ease), k => [k.Side, k.Up, k.Ahead], -MostPlace, MostPlace);
        tracks[Turn] = Read(Turn, motion.Turn, k => (k.At, k.Ease), k => [k.Yaw, k.Pitch], -MostTurn, MostTurn);
        tracks[Size] = Read(Size, motion.Size, k => (k.At, k.Ease), k => [k.To], 0, Show.Most);
        tracks[Brightness] = Read(Brightness, motion.Brightness, k => (k.At, k.Ease), k => [k.To], 0, Show.Most);
        tracks[Count] = Read(Count, motion.Count, k => (k.At, k.Ease), k => [k.To], 0, Show.Most);
        tracks[Tint] = Read(Tint, motion.Tint, k => (k.At, k.Ease), k => [k.To.R / 255.0, k.To.G / 255.0, k.To.B / 255.0], 0, 1);
        return wrong.Count > before ? null : new(tracks, motion.Curved, motion.Loop);

        Track? Read<T>(int which, IReadOnlyList<T>? keys, Func<T, (double At, FxEase Ease)> when, Func<T, double[]> values, float least, float most)
        {
            var name = Names[which];
            if (keys is null || keys.Count == 0) return null;
            if (keys.Count > MostKeys) { wrong.Add($"{name}: {keys.Count} keys; {MostKeys} is the most"); return null; }
            var wide = Wide[which];
            var (at, to, ease) = (new float[keys.Count], new float[keys.Count * wide], new FxEase[keys.Count]);
            for (var i = 0; i < keys.Count; i++)
            {
                var (t, e) = when(keys[i]);
                if (!(t >= 0 && t <= MostAt)) wrong.Add(FormattableString.Invariant($"{name}[{i}]: a time is from 0 to {MostAt} milliseconds, not {t}"));
                else if (i > 0 && (float)t <= at[i - 1]) wrong.Add($"{name}[{i}]: the keys of a track go in the order of their times, and no two at one time");
                if (!Enum.IsDefined(e)) wrong.Add($"{name}[{i}]: there is no such ease");
                var v = values(keys[i]);
                for (var c = 0; c < wide; c++)
                {
                    if (!(v[c] >= least && v[c] <= most)) wrong.Add(FormattableString.Invariant($"{name}[{i}]: {v[c]} is out of range; from {least} to {most}"));
                    to[i * wide + c] = (float)v[c];
                }
                (at[i], ease[i]) = ((float)t, e);
            }
            return new(at, to, ease);
        }
    }

    // ---- between the server and a player's game ----

    internal void Write(NetWriter w)
    {
        var there = 0;
        for (var i = 0; i < Tracks.Length; i++) if (Tracks[i] is not null) there |= 1 << i;
        w.Byte((byte)(there | (Curved ? 64 : 0) | (Loop ? 128 : 0)));
        for (var i = 0; i < Tracks.Length; i++)
        {
            if (Tracks[i] is not { } t) continue;
            w.Byte((byte)t.At.Length);
            for (var k = 0; k < t.At.Length; k++)
            {
                w.Single(t.At[k]);
                for (var c = 0; c < Wide[i]; c++)
                    if (i == Tint) w.Byte((byte)MathF.Round(t.To[k * 3 + c] * 255)); else w.Single(t.To[k * Wide[i] + c]);
                w.Byte((byte)t.Ease[k]);
            }
        }
    }

    internal static Motion Read(ref NetReader r)
    {
        var flags = r.Byte();
        var tracks = new Track?[6];
        for (var i = 0; i < tracks.Length; i++)
        {
            if ((flags >> i & 1) == 0) continue;
            int n = r.Byte();
            if (n is 0 or > MostKeys) throw new NetFormatException($"a motion has {n} keys in a track");
            var (at, to, ease) = (new float[n], new float[n * Wide[i]], new FxEase[n]);
            for (var k = 0; k < n; k++)
            {
                at[k] = Sound(r.Single());
                if (k > 0 && at[k] <= at[k - 1]) throw new NetFormatException("the keys of a motion are out of order");
                for (var c = 0; c < Wide[i]; c++) to[k * Wide[i] + c] = i == Tint ? r.Byte() / 255f : Sound(r.Single());
                ease[k] = (FxEase)r.Byte();
            }
            tracks[i] = new(at, to, ease);
        }
        return new(tracks, (flags & 64) != 0, (flags & 128) != 0);
    }

    /// <summary>A number of a note that something is worked out with. A later version may go further than this one, but not without end.</summary>
    internal static float Sound(float v) => MathF.Abs(v) <= 1e6f ? v : throw new NetFormatException("a number is out of range");
}
