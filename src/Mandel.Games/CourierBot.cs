using Mandel.Engine;

namespace Mandel.Games;

/// <summary>Plays <see cref="Courier"/> through the normal controls. For tests.</summary>
public static class CourierBot
{
    /// <summary>Takes jobs at settlements and delivers them.</summary>
    /// <param name="offer">Which of the offers to take.</param>
    /// <param name="travel">Zooms out on the way.</param>
    public static PilotInput Work(World world, Player p, int offer, bool travel)
    {
        var c = ((Courier)world.Game).Find(p.Id)!;
        if (c.Job is { } job) return Play(world, p, job.To, travel);
        var button = !c.OnPad ? Buttons.None : c.Choice != offer ? Buttons.Next : Buttons.Action;
        return new PilotInput(0, 0, 0, 0, p.State.Heading, p.State.Pitch, Buttons: button);
    }

    /// <summary>Flies to a settlement and lands on its pad.</summary>
    /// <param name="travel">Zooms out on the way.</param>
    public static PilotInput Play(World world, Player p, int to, bool travel, byte style = 0)
    {
        var s = p.State;
        var o = s.View.OffsetTo(Settlement.All[to].Pad);
        double ratio = s.View.Width / Courier.HomeWidth;
        bool ready = ((Courier)world.Game).Find(p.Id)!.Ready;
        // Zooming back takes some seconds, in which the drone goes on.
        float zoom = o.Magnitude < 25 && ratio > 1 ? 1 : travel && ready | ratio > 1 && o.Magnitude > 60 && ratio < 10 ? -1 : 0;
        bool there = o.Magnitude < 1 && ratio == 1;
        float heading = o.Magnitude < 1 ? s.Heading : MathF.Atan2(-(float)o.Real, -(float)o.Imaginary);
        return new PilotInput(there ? 0 : (float)Math.Min(1, o.Magnitude / 12), 0, there ? -1 : Math.Clamp((10 - s.Chosen) / 4, -1, 1), zoom, heading, -0.2f, style);
    }
}
