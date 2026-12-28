using System.Numerics;

namespace Mandel.Core;

/// <summary>Finds a point on the boundary of the set worth zooming into.</summary>
public static class FocusFinder
{
    /// <summary>
    /// Walks from a start offset to the boundary by repeatedly moving to where the distance estimate
    /// is smallest. Returns null if there is no boundary nearby.
    /// </summary>
    /// <param name="tolerance">Stop once the distance estimate is below this many units.</param>
    public static (Complex Offset, Sample Sample)? Walk(
        Reference reference, Complex start, double unit, double tolerance, int maxIterations)
    {
        var at = start;
        var s = reference.Sample(at, unit, maxIterations);
        for (double r = 1; !s.Escaped && r <= 64; r *= 2) (at, s) = Best(start, r); // leave the interior
        if (!s.Escaped) return null;
        for (int step = 0; step < 200 && s.D > tolerance; step++)
        {
            var next = Best(at, s.D * 0.5);
            if (!next.Item2.Escaped || next.Item2.D >= s.D) next = Best(at, s.D * 0.2);
            if (!next.Item2.Escaped || next.Item2.D >= s.D) break;
            (at, s) = next;
        }
        return (at, s);

        (Complex, Sample) Best(Complex center, double radius)
        {
            (Complex, Sample) best = (center, default);
            for (int i = 0; i < 16; i++)
            {
                var c = center + Complex.FromPolarCoordinates(radius * unit, Math.Tau * i / 16);
                var q = reference.Sample(c, unit, maxIterations);
                if (q.Escaped && (!best.Item2.Escaped || q.D < best.Item2.D)) best = (c, q);
            }
            return best;
        }
    }

    /// <summary>
    /// Picks the most intricate boundary point near a position ahead of the viewer. Among points equally
    /// close to the boundary, a higher iteration count means more winding surroundings.
    /// </summary>
    public static Complex? Find(Reference reference, Complex viewer, Complex heading, double distance, double unit, int maxIterations)
    {
        Complex? best = null;
        double bestScore = double.MinValue;
        for (int i = 0; i < 9; i++)
        {
            double angle = (i % 3 - 1) * 0.22, reach = distance * (0.75 + 0.25 * (i / 3));
            var start = viewer + heading * Complex.FromPolarCoordinates(reach * unit, angle);
            if (Walk(reference, start, unit, 0.02, maxIterations) is not { } hit) continue;
            var relative = (hit.Offset - viewer) / unit;
            double away = relative.Magnitude, off = Math.Abs((relative / heading).Phase);
            if (away < 10 || off > 0.6) continue;
            double score = Math.Log2(hit.Sample.Nu) - 3 * off - 2 * Math.Abs(Math.Log2(away / distance));
            if (score > bestScore) (best, bestScore) = (hit.Offset, score);
        }
        return best;
    }
}
