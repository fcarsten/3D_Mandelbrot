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

    [Fact]
    public void PositionsAreWrittenWithAllDigits()
    {
        var c = BigComplex.From(-0.75, 0.0625, 256).Offset(0, Math.ScaleB(1, -100));
        Assert.Equal(("-0.750", "+0.062"), c.ToDecimal(3));
        Assert.Equal("+0.0625000000000000000000000000007888", c.ToDecimal(34).Im); // 2^-100 = 7.888e-31
        Assert.Equal(("-12", "+3"), BigComplex.From(-12, 3, 256).ToDecimal(0));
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

    [Theory]
    [InlineData(-0.7463, 0.1102, 1e-2)]
    [InlineData(0.2925, 0.0149, 2e-2)]
    [InlineData(-1.7548, 0, 5e-2)]
    [InlineData(-0.1565, 1.0322, 3e-2)]
    public void StoppingAtACycleChangesNothing(double re, double im, double width)
    {
        const int max = 3000;
        var center = new Complex(re, im);
        var orbit = Fractal.ReferenceOrbit(BigComplex.From(re, im, 128), max);
        var rng = new Random(3);
        int inside = 0, differ = 0;
        for (int i = 0; i < 4000; i++)
        {
            var dc = new Complex(rng.NextDouble() - .5, rng.NextDouble() - .5) * width;
            bool full = Fractal.Direct(center + dc, width / 512, max).Escaped, early = Fractal.Perturbed(orbit, dc, width / 512, max).Escaped;
            if (!full) inside++;
            if (full != early) differ++;
        }
        Assert.True(inside > 50, $"only {inside} inside");
        Assert.True(differ <= 4, $"{differ} of 4000 differ"); // chaotic ones at the very edge
    }
}
