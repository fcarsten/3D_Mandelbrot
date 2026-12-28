using System.Numerics;
using Mandel.Core;
using Xunit;

public class FractalTests
{
    private static readonly BigComplex Spiral = Fractal.Misiurewicz(new(-0.77568377, 0.13646737), 23, 2, 256);

    [Theory]
    [InlineData(0, 0)]
    [InlineData(-1, 0)]
    [InlineData(-0.1, 0.7)]
    public void InteriorPointsDoNotEscape(double re, double im) =>
        Assert.False(Fractal.Direct(new(re, im), 1, 5000).Escaped);

    [Fact]
    public void DistanceOnRealAxisIsWithinKoebeBounds()
    {
        // The nearest set point to 0.5 is the cusp at 0.25, so the true distance is 0.25.
        double d = Fractal.Direct(new(0.5, 0), 1, 5000).D;
        Assert.InRange(d, 0.25 / 2, 0.25 * 4);
    }

    [Theory]
    [InlineData(1.5)]
    [InlineData(-0.7766105925997019)]
    [InlineData(1e-40)]
    [InlineData(-3.7e-25)]
    public void FixedPointRoundTrips(double v) =>
        Assert.Equal(v, BigComplex.From(v, 0, 256).ToComplex().Real, Math.Abs(v) * 1e-15);

    [Fact]
    public void OffsetsBelowDoubleResolutionSurvive()
    {
        var moved = Spiral.Offset(1e-40, 0);
        Assert.Equal(1e-40, (moved - Spiral).ToComplex().Real, 1e-52);
    }

    [Theory]
    [InlineData(1e-3)]
    [InlineData(1e-10)]
    [InlineData(1e-20)]
    [InlineData(1e-30)]
    public void PerturbationMatchesExact(double width)
    {
        const int max = 6000;
        var orbit = Fractal.ReferenceOrbit(Spiral, max);
        var rng = new Random(1);
        double cell = width / 512;
        int escaped = 0;
        for (int i = 0; i < 40; i++)
        {
            var dc = new Complex(rng.NextDouble() - .5, rng.NextDouble() - .5) * width;
            var e = Fractal.Exact(Spiral.Offset(dc.Real, dc.Imaginary), cell, max);
            var p = Fractal.Perturbed(orbit, dc, cell, max);
            Assert.Equal(e.Escaped, p.Escaped);
            if (!e.Escaped) continue;
            escaped++;
            // Rounding is amplified along chaotic orbits; these limits are far below anything visible.
            Assert.Equal(e.Nu, p.Nu, 1e-4);
            Assert.Equal(1, p.D / e.D, 1e-3);
        }
        Assert.True(escaped > 30, $"only {escaped} samples escaped");
    }
}
