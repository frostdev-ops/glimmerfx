// SPDX-License-Identifier: MIT
using System.Numerics;
using Kiln;

namespace GlimmerFX;

/// <summary>Draws the plays of this player's game: turns what a <see cref="Show"/> says into Kiln's calls, and calls only for what changed.</summary>
internal static class Painter
{
    internal static void Draw(FxPlay play, double now, IStage stage)
    {
        var show = play.Show;
        foreach (var part in show.Ended) LetGo(part, stage, cut: part.Info is { Loops: true } && show.Seen(part) <= 0);
        if (show.Over)
        {
            foreach (var part in show.Parts) LetGo(part, stage, show.Cut);
            return;
        }
        foreach (var part in show.Parts)
        {
            if (!part.Begun || part.Missed || part.Info is null) continue;
            if (part.Done) LetGo(part, stage, cut: show.Seen(part) <= 0);
            else if (part.Paint.On) Follow(show, part, now, stage);
            else if (part.Paint.Since == 0 || part.Paint.Away) Start(show, part, now, stage);
        }
    }

    private static void Start(Show show, Part part, double now, IStage stage)
    {
        var pose = show.Place(part, Carried(show));
        if (pose.On is null && (!show.From.Placed || show.To is { Placed: false })) return;
        // Somebody this game does not see yet, which may take a moment after they came near, or not any more.
        if (stage.Sees && show.Stands(part) is { Who.IsNone: false } on && (!on.Seen || on.Missing > 0))
        {
            if (on.Missing < 2 || !on.Placed || part.Paint.Away) return;
            pose = show.Place(part, carried: true);         // nobody there: it plays where the server saw them
        }
        var shades = show.Shade(part);
        var values = new VfxParams();
        if (show.Tinted || (part.Step.Look.Tint ?? part.Default) is not null || shades.Tint.A < 255) values.Set("color", shades.Tint);
        Number("size", shades.Size);
        Number("speed", shades.Speed);
        Number("brightness", shades.Brightness);
        Number("count", shades.Count);
        // Kiln ends an effect by itself, as long after its start as it takes at speed 1; on somebody it wants to be told, and without a word it goes on
        // for ever. Our shaders stretch a sprite's life when it is slower, so then it needs longer. It never needs less: what Kiln does, when it bears
        // sprites and how long the light is on, takes the same time at every speed. The half second is for the last wisps, which Seconds leaves out.
        TimeSpan? told = part.Info!.Loops ? Vfx.UntilStopped : TimeSpan.FromSeconds((part.Info.Seconds + 0.5) / Math.Clamp(shades.Speed, Show.Slowest, 1));
        var life = part.Info.Loops || shades.Speed < 1 ? told : null;
        var vfx = VfxId.Named(Fx.ModId, part.Info.Name);
        var paint = part.Paint;
        paint.Handle = pose.On is { } who
            ? stage.On(vfx, who.Who, pose.Slot, new(Local: pose.Offset with { Y = 0 }, World: new(0, pose.Offset.Y, 0), Rotation: pose.Turn), values, told)
            : stage.At(vfx, pose.At, pose.Turn, pose.Scale, values, life);
        paint.Away = false;
        (paint.On, paint.Attached, paint.Scale, paint.Since, paint.At, paint.Turn, paint.Shades) = (true, pose.On is not null, pose.Scale, Math.Max(now, 1e-9), pose.At, pose.Turn ?? Quaternion.Identity, shades);

        void Number(string name, float value) { if (value != 1) values.Set(name, value); }
    }

    private static void Follow(Show show, Part part, double now, IStage stage)
    {
        var paint = part.Paint;
        // They left this game's sight. What nobody was there for from the start stays where it is.
        if (stage.Sees && show.Stands(part) is { Who.IsNone: false, Seen: true, Gone: true })
        {
            stage.Stop(paint.Handle, false);
            (paint.On, paint.Away) = (false, part.Info!.Loops);
            return;
        }
        if (paint.Attached)
        {
            // What stands on somebody cannot be moved by Kiln: a loop that starts to circle is put down anew and carried from then on.
            if (Carried(show) && part.Info!.Loops && now - paint.Since > 0.1) { Again(); return; }
        }
        else
        {
            var pose = show.Place(part, carried: true);
            // Kiln cannot change the scale of a running effect, which is a line's length. A looped line is laid again when its ends are clearly
            // nearer or farther than it reaches: the new one comes up while the old one goes out. Goes when Vfx.Move takes a scale.
            if (part.Info is { Line: true, Loops: true } && Math.Abs(pose.Scale / paint.Scale - 1) > 0.15f && now - paint.Since > 0.5) { Again(); return; }
            var turn = pose.Turn ?? Quaternion.Identity;
            if (pose.At.DistanceTo(paint.At) > 0.001 || Math.Abs(Quaternion.Dot(turn, paint.Turn)) < 0.999999f)
            {
                stage.Move(paint.Handle, pose.At, turn);
                (paint.At, paint.Turn) = (pose.At, turn);
            }
        }
        var (shades, old) = (show.Shade(part), paint.Shades);
        if (shades.Tint != old.Tint) stage.Set(paint.Handle, shades.Tint);
        paint.Shades = new(shades.Tint, Number("size", shades.Size, old.Size), Number("speed", shades.Speed, old.Speed),
            Number("brightness", shades.Brightness, old.Brightness), Number("count", shades.Count, old.Count));

        // tells Kiln when it differs enough to be seen, and gives back what Kiln has now
        float Number(string name, float value, float last)
        {
            if (value == last || Math.Abs(value - last) < 0.002f && value is not (0 or 1)) return last;
            stage.Set(paint.Handle, name, value);
            return value;
        }

        void Again()
        {
            var handle = paint.Handle;
            Start(show, part, now, stage);
            stage.Stop(handle, false);
        }
    }

    // Kiln follows somebody better than we could, but it cannot turn or shift what it follows with.
    private static bool Carried(Show show) => show.Shifted || show.Angle != 0 || show.Tracks[(int)Dial.Spin].To != 0;

    private static void LetGo(Part part, IStage stage, bool cut)
    {
        if (!part.Paint.On) return;
        part.Paint.On = false;
        // what plays once and is over has ended by itself, unless it was told to end sooner
        if (part.Info is { Loops: true } || cut || Show.Flies(part) || !part.Done || part.Step.Look.Lifetime is not null) stage.Stop(part.Paint.Handle, cut);
    }

    internal static void Drop(FxPlay play)
    {
        foreach (var part in play.Show.Parts.Concat(play.Show.Ended))
            try { LetGo(part, Fx.Stage, true); }
            catch (Exception) { part.Paint.On = false; }     // its world is gone, and it with it
    }
}
