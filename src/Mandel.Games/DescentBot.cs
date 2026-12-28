using System.Numerics;
using Mandel.Engine;

namespace Mandel.Games;

/// <summary>
/// Plays <see cref="Descent"/> through the normal controls: collects energy, then takes the nearest gate. It knows
/// where everything is. Used by tests; could become a demonstration.
/// </summary>
public static class DescentBot
{
    public static PilotInput Play(World world, Player p, byte style)
    {
        var s = p.State;
        var hover = new PilotInput(0, 0, 0, 0, s.Heading, s.Pitch, style);
        var game = (Descent)world.Game;
        if (game.Find(p.Id) is not { Gate: < 0 } diver) return hover;
        var layer = game.Layers[diver.Layer];
        if (!layer.Ready) return hover;

        var at = -s.View.OffsetTo(layer.Entry.Point);
        var target = new Complex(double.MaxValue, 0);
        float height = 0;
        bool dive = layer.GateList.Length > 0 && diver.Energy >= Math.Min(Descent.DiveCost(layer.Depth) + 10, 97);
        if (dive)
        {
            foreach (var g in layer.GateList)
                if (s.View.OffsetTo(g.Center) is var o && o.Magnitude < target.Magnitude) target = o;
            height = 9;
        }
        else
        {
            foreach (var orb in layer.OrbList)
                if (orb.Returns == 0 && new Complex(orb.X, orb.Z) - at is var o && o.Magnitude < target.Magnitude) (target, height) = (o, orb.Y + 1);
        }
        if (target.Magnitude > 1e6) return hover;

        float distance = (float)target.Magnitude, wanted = distance > 1 ? MathF.Atan2(-(float)target.Real, -(float)target.Imaginary) : s.Heading;
        float turn = MathF.IEEERemainder(wanted - s.Heading, MathF.Tau);
        float heading = s.Heading + Math.Clamp(turn, -1, 1) * FlightStyle.All[style].TurnSpeed * World.TickSeconds;
        // Stay high on the way and come down near the target.
        if (distance > 40) height = Math.Max(height, 12);
        return hover with
        {
            Heading = heading, Pitch = -0.25f,
            Forward = Math.Min(1, distance / 12) * Math.Max(0, 1 - Math.Abs(turn)),
            Climb = Math.Clamp((height - s.Y) / 4, -1, 1),
            Zoom = dive && distance < Descent.GateRadius ? 1 : 0,
        };
    }
}
