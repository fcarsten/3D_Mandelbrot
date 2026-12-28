namespace Mandel.Core;

/// <summary>Turns fractal samples into heights. GPU twin: game/shaders/shape.glsl.</summary>
/// <param name="Steepness">Height per unit of distance estimate.</param>
/// <param name="Terraces">Strength of the iteration-count modulation, 0 to below 1.</param>
/// <param name="Period">Iterations per terrace.</param>
/// <param name="Ridge">False: the set is sea level. True: the set is a plateau.</param>
public readonly record struct TerrainShape(double Steepness, double Terraces, double Period, bool Ridge)
{
    /// <summary>Distance at which land far outside the set levels off, in complex-plane units.</summary>
    public const double PlaneDistanceLimit = 0.4;

    public static readonly TerrainShape Default = new(0.6, 0.35, 4, false);

    /// <summary>Height in cells for a sample taken with the given cell size.</summary>
    public double Height(Sample s, double cell)
    {
        if (!s.Escaped) return 0;
        double t = Math.Clamp((s.D - 1.5) / 3.5, 0, 1);
        double fade = Terraces * t * t * (3 - 2 * t); // terraces finer than the grid would only be noise
        double d = s.D / (1 + s.D * cell / PlaneDistanceLimit);
        double h = Steepness * d * (1 + fade * Math.Sin(Math.Tau * s.Nu / Period));
        return Ridge ? -h : h;
    }
}
