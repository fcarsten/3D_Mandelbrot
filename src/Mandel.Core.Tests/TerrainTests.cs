using System.Numerics;
using Mandel.Core;
using Xunit;
using Xunit.Abstractions;

public class TerrainTests(ITestOutputHelper output)
{
    [Fact]
    public void AllPlacesResolve() => Assert.Equal(13, Places.All.Count);

    [Fact]
    public void KnownNucleusIsFound()
    {
        var near = BigComplex.From(-1.75, 0.001, 256);
        Assert.Equal(3, Nucleus.FindPeriod(near, 0.02, 100));
        var c = Nucleus.Refine(near, 3)!.Value.ToComplex();
        Assert.Equal(-1.7548776662466927, c.Real, 1e-14);
        Assert.Equal(0.019, Nucleus.Size(BigComplex.From(c.Real, 0, 256), 3), 2e-3);
    }

    public static TheoryData<int> PlaceIndices() => new(Enumerable.Range(0, Places.All.Count));

    /// <summary>Terrain must stay flyable everywhere: neither flat nor walls, at any depth.</summary>
    [Theory]
    [MemberData(nameof(PlaceIndices))]
    public void SlopesStayBounded(int index)
    {
        const int max = 12000, grid = 40;
        var place = Places.All[index];
        double cell = place.Width / 512;
        var orbit = Fractal.ReferenceOrbit(place.Center, max);
        var shape = TerrainShape.Default;
        var slopes = new List<double>();
        for (int i = 0; i < grid * grid; i++)
        {
            var at = new Complex((i % grid + .5) / grid - .5, (i / grid + .5) / grid - .5) * place.Width;
            var s = Fractal.Perturbed(orbit, at, cell, max);
            if (s.D < 6) continue; // below grid resolution
            double H(Complex o) => shape.Height(Fractal.Perturbed(orbit, at + o * cell, cell, max), cell);
            slopes.Add(new Complex(H(1) - H(-1), H(Complex.ImaginaryOne) - H(-Complex.ImaginaryOne)).Magnitude / 2);
        }
        slopes.Sort();
        double median = slopes[slopes.Count / 2], p99 = slopes[slopes.Count * 99 / 100];
        output.WriteLine($"{place.Name} | {place.Width:0.0e+0} | {median:0.00} | {p99:0.00} | n={slopes.Count}");
        Assert.InRange(median, 0.1, 2);
        Assert.InRange(p99, 0.2, 5);
    }
}
