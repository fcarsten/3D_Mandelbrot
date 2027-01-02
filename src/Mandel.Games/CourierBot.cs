using System.Numerics;
using Mandel.Core;
using Mandel.Engine;

namespace Mandel.Games;

/// <summary>Plays <see cref="Courier"/> through the normal controls. For tests.</summary>
public static class CourierBot
{
    /// <summary>Takes jobs at settlements and delivers them, the nearest first.</summary>
    /// <param name="offer">Which of the offers to take, if it fits; otherwise any.</param>
    /// <param name="travel">Zooms out on the way.</param>
    /// <param name="most">How many parcels to take.</param>
    public static PilotInput Work(World world, Player p, int offer, bool travel, int most = 1)
    {
        var game = (Courier)world.Game;
        var c = game.Find(p.Id)!;
        int wanted = !c.OnPad || c.Parcels.Count >= most ? -1
            : Enumerable.Range(0, Courier.Offers).OrderBy(i => i != offer).FirstOrDefault(i => game.Offer(c.Base, i) is { } j && c.Load + j.Size <= Courier.HoldSize, -1);
        if (wanted < 0 && c.Parcels.Count > 0)
            return Play(world, p, c.Parcels.MinBy(x => game.Settlements[x.Job.To].Distance(p.State.View))!.Job.To, travel);
        var button = wanted < 0 ? Buttons.None : c.Choice != wanted ? Buttons.Next : Buttons.Action;
        return new PilotInput(0, 0, 0, 0, p.State.Heading, p.State.Pitch, Buttons: button);
    }

    /// <summary>Spends a day: chooses a list, completes it by always going to the nearest place with something to do, and rests until morning.</summary>
    public static PilotInput Day(World world, Player p, Plan plan)
    {
        var game = (Courier)world.Game;
        var c = game.Find(p.Id)!;
        PilotInput Press(Buttons b) => new(0, 0, 0, 0, p.State.Heading, p.State.Pitch, Buttons: world.Tick % 2 == 0 ? b : Buttons.None);
        if (c.Broken) return Press(Buttons.Action);
        if (!c.OnPad && c.Plan == Plan.None) return Play(world, p, game.Nearest(p.State).Index, true);
        bool Fits(Duty d) => c.Load + d.Job.Size <= Courier.HoldSize;
        if (c.OnPad)
        {
            int wanted = c.Plan == Plan.None ? Courier.PlanLines + (int)plan
                : c.Duties.FindIndex(d => d.State == DutyState.Waiting && d.Job.From == c.Base && Fits(d)) is >= 0 and var i ? Courier.DutyLines + i
                : c.Duties.All(d => d.State == DutyState.Done) ? Courier.RestLine : -1;
            if (wanted >= 0) return Press(c.Choice == wanted ? Buttons.Action : Buttons.Next);
            if (c.Energy < Courier.Tank && c.Credits > 0) return Press(Buttons.None);
        }
        var goals = c.Duties.Where(d => d.State == DutyState.Aboard).Select(d => (int)d.Job.To)
            .Concat(c.Duties.Where(d => d.State == DutyState.Waiting && Fits(d)).Select(d => (int)d.Job.From)).ToArray();
        int to = goals.Length == 0 ? c.Base : goals.MinBy(g => game.Settlements[g].Distance(p.State.View));
        return Play(world, p, to, c.Parcels.All(x => x.Job.Kind != Cargo.Living));
    }

    /// <summary>Accepts a call and brings help, leaving other parcels behind if necessary. Without a call, it waits.</summary>
    public static PilotInput Help(World world, Player p)
    {
        var game = (Courier)world.Game;
        var c = game.Find(p.Id)!;
        PilotInput Press(Buttons b) => new(0, 0, 0, 0, p.State.Heading, p.State.Pitch, Buttons: world.Tick % 2 == 0 ? b : Buttons.None);
        if (c.Call is not { } call) return Press(Buttons.None);
        if (c.OnPad && game.Lines(c).Contains(Courier.CallLine)) return Press(c.Choice == Courier.CallLine ? Buttons.Action : Buttons.Next);
        if (call.State == CallState.Ringing) return Press(Buttons.Next);
        if (c.OnPad && c.Energy < Courier.Tank && c.Credits > 0) return Press(Buttons.None);
        if (Courier.AtPerson(p.State, c)) return Press(Buttons.Action);
        return call.State == CallState.Aboard ? Play(world, p, call.Job.To, !call.Person) : Play(world, p, call.Place, true);
    }

    /// <summary>Flies to a settlement and lands on its pad.</summary>
    /// <param name="travel">Zooms out on the way.</param>
    public static PilotInput Play(World world, Player p, int to, bool travel, byte style = 0) =>
        Play(world, p, ((Courier)world.Game).Settlements[to].View, travel, style);

    private static PilotInput Play(World world, Player p, Viewpoint to, bool travel, byte style = 0)
    {
        var s = p.State;
        var o = s.View.OffsetTo(to.Point);
        double ratio = s.View.Width / Courier.HomeWidth;
        var c = ((Courier)world.Game).Find(p.Id)!;
        bool ready = c.Ready;
        // Zooming back takes some seconds, in which the drone goes on.
        float zoom = o.Magnitude < 25 && ratio > 1 ? 1 : travel && ready | ratio > 1 && o.Magnitude > 60 && ratio < Courier.Reach[c.Wings].Zoom ? -1 : 0;
        bool there = o.Magnitude < 1 && ratio == 1;
        if (travel) o = AroundStorms((Courier)world.Game, s, o);
        float heading = o.Magnitude < 1 ? s.Heading : MathF.Atan2(-(float)o.Real, -(float)o.Imaginary);
        return new PilotInput(there ? 0 : (float)Math.Min(1, o.Magnitude / 12), 0, there ? -1 : Math.Clamp((10 - s.Chosen) / 4, -1, 1), zoom, heading, -0.2f, style);
    }

    /// <summary>Turns a way towards the edge of a storm that lies on it.</summary>
    private static Complex AroundStorms(Courier game, in DroneState s, Complex way)
    {
        double ratio = s.View.Width / Courier.HomeWidth, length = way.Magnitude;
        var here = Courier.PlaceOf(s.View.Point);
        foreach (var storm in game.Weather.Storms)
        {
            var to = (storm.Middle - here) / ratio;
            double keep = storm.Radius * 0.9 / ratio, distance = to.Magnitude;
            if (storm.Strength < 0.2 || storm.Level == 1 || distance < keep || distance > length + keep) continue;
            var side = to * Complex.Conjugate(way) / length; // along the way, and to its side
            if (side.Real < 0 || Math.Abs(side.Imaginary) > keep) continue;
            double angle = Math.Asin(keep / distance) * (side.Imaginary > 0 ? -1 : 1);
            way = to / distance * Complex.FromPolarCoordinates(length, angle);
        }
        return way;
    }
}
