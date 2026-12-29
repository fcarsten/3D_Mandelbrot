using System.Numerics;
using Mandel.Core;

namespace Mandel.Engine;

/// <summary>Where a drone appears. The height is above the land.</summary>
public readonly record struct StartPoint(Viewpoint View, float Height, float Heading, float Pitch)
{
    /// <summary>Finds a start from which the view of a place is clearest.</summary>
    public static StartPoint Facing(Place place, Rules rules)
    {
        var center = new Viewpoint(place.Center, place.Width);
        bool whole = place.Width >= 2;
        bool cave = rules.Enclosed;
        float height = cave ? 2.5f : whole ? 55 : 10, distance = whole ? 60 : cave ? 25 : 45;
        int max = Reference.IterationsFor(place.Width);
        var reference = new Reference(place.Center, max);
        float best = float.MaxValue, bestAngle = 0;
        for (int i = 0; i < (whole && !cave ? 1 : 24); i++)
        {
            float angle = MathF.Tau * i / 24, cost = 0;
            var back = new Vector2(MathF.Sin(angle), MathF.Cos(angle));
            for (int j = 1; j <= 8; j++)
            {
                float f = j / 8f;
                for (int side = -1; side <= 1; side++) // centre line and both edges of the view
                {
                    var at = back * distance * f + new Vector2(back.Y, -back.X) * side * (1 - f) * distance * 0.5f;
                    var s = reference.Sample(new Complex(at.X, at.Y) * center.Unit, center.Unit, max);
                    float land = rules.Flattened((float)rules.Shape.Height(s, center.Unit), (float)s.Nu, s.Escaped ? 0 : 1);
                    if (cave) // tunnels, rather than rock or the bare halls inside the set
                    {
                        cost += (rules.Room(land) < Math.Max(3, rules.Headroom) ? 1.5f : s.Escaped ? 0 : 1)
                            * (rules.Lid > 0 ? f * f : 1); // the places are in walls then, so the end counts most
                        continue;
                    }
                    cost += Math.Max(0, land - height * f + 2) * (side == 0 ? 2 : 1);
                }
            }
            if (cost < best) (best, bestAngle) = (cost, angle);
        }
        return new StartPoint(center.Move(MathF.Sin(bestAngle) * distance, MathF.Cos(bestAngle) * distance),
            height, bestAngle, cave ? -0.1f : -MathF.Atan2(height, distance) * (whole ? 1 : 0.8f));
    }
}
