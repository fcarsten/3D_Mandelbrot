using System.Numerics;

namespace Mandel.Core;

/// <summary>A point with its precomputed orbit; nearby samples are evaluated relative to it.</summary>
public sealed class Reference
{
    public BigComplex Point { get; }
    public Complex[] Orbit { get; }

    private readonly Complex _point;

    public Reference(BigComplex point, int maxIterations) =>
        (Point, Orbit, _point) = (point, Fractal.ReferenceOrbit(point, maxIterations), point.ToComplex());

    public Sample Sample(Complex offset, double cell, int maxIterations) => InMainBody(_point + offset)
        ? new Sample(0, maxIterations, 0)
        : Fractal.Perturbed(Orbit, offset, cell, maxIterations);

    /// <summary>Main cardioid and period-2 disc, with the same safety margin as fractal.glsl.</summary>
    private static bool InMainBody(Complex c)
    {
        double x = c.Real - 0.25, y2 = c.Imaginary * c.Imaginary, q = x * x + y2;
        return q * (q + x) < 0.25 * y2 - 1e-5 || (c.Real + 1) * (c.Real + 1) + y2 < 0.0625 - 1e-5;
    }

    /// <summary>Iteration limit for a view of the given width.</summary>
    public static int IterationsFor(double width) =>
        Math.Clamp((int)(1500 + 550 * Math.Log10(3 / width)), 1500, 20000);
}
