namespace Mandel.Core;

/// <summary>Turns fractal samples into heights. GPU twin: game/shaders/shape.glsl.</summary>
/// <param name="Steepness">Height per unit of distance estimate.</param>
/// <param name="Terraces">Strength of the iteration-count modulation, 0 to below 1.</param>
/// <param name="Period">Iterations per terrace.</param>
/// <param name="Crags">Strength of rocks and ledges, see <see cref="Core.Crags"/>.</param>
/// <param name="Ridge">False: the set is sea level. True: the set is a plateau.</param>
public readonly record struct TerrainShape(double Steepness, double Terraces, double Period, bool Ridge, double Crags = 0)
{
    /// <summary>Distance at which land far outside the set levels off, in complex-plane units.</summary>
    public const double PlaneDistanceLimit = 0.4;

    public static readonly TerrainShape Default = new(0.6, 0.35, 4, false);

    /// <summary>Height in cells for a sample taken with the given cell size.</summary>
    /// <param name="at">Where the sample was taken. Needed only for crags.</param>
    public double Height(Sample s, double cell, Spot at = default)
    {
        if (!s.Escaped) return 0;
        double t = Math.Clamp((s.D - 1.5) / 3.5, 0, 1);
        double fade = Terraces * t * t * (3 - 2 * t); // terraces finer than the grid would only be noise
        double d = s.D / (1 + s.D * cell / PlaneDistanceLimit);
        double h = Steepness * d * (1 + fade * Math.Sin(Math.Tau * s.Nu / Period));
        if (Crags > 0) h += Steepness * Crags * Core.Crags.Height(at, d);
        return Ridge ? -h : h;
    }

    /// <summary>Height at a grid vertex, with detail finer than the grid averaged out as on the GPU.</summary>
    /// <param name="sample">Returns the sample at an offset from the vertex, in cells.</param>
    public double SmoothedHeight(Func<int, int, Sample> sample, double cell, Spot at = default)
    {
        var s = sample(0, 0);
        double raw = Height(s, cell, at);
        if (s.D > 6) return raw;
        double sum = 0;
        for (int j = -2; j <= 2; j++)
            for (int i = -2; i <= 2; i++)
                sum += (3 - Math.Abs(i)) * (3 - Math.Abs(j)) * Height(i == 0 && j == 0 ? s : sample(i, j), cell, at.Move(i, j));
        double t = Math.Clamp((s.D - 2) / 4, 0, 1), keep = t * t * (3 - 2 * t);
        return sum / 81 * (1 - keep) + raw * keep;
    }

    /// <summary>Share of the set's inside around a grid vertex, as on the GPU.</summary>
    public static double Inside(Func<int, int, Sample> sample)
    {
        double distance = sample(0, 0).D, sum = 0;
        if (distance > 6) return 0;
        for (int j = -2; j <= 2; j++)
            for (int i = -2; i <= 2; i++)
                sum += (3 - Math.Abs(i)) * (3 - Math.Abs(j)) * (sample(i, j).Escaped ? 0 : 1);
        double t = Math.Clamp((distance - 2) / 4, 0, 1);
        return sum / 81 * (1 - t * t * (3 - 2 * t));
    }
}
