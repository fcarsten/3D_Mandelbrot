using System.Numerics;
using Mandel.Core;
using Xunit;

public class ZoomTests
{
    [Theory]
    [InlineData(-5)]
    [InlineData(-40)]
    [InlineData(-100)]
    public void LatticeRoundTrips(int level)
    {
        var p = Places.All[7].Center;
        var x = Lattice.Floor(p.Re, p.Bits, level);
        var y = Lattice.Floor(p.Im, p.Bits, level);
        var offset = Lattice.OffsetFrom(x, y, level, p) / Math.ScaleB(1, level);
        Assert.InRange(offset.Real, -1, 0);
        Assert.InRange(offset.Imaginary, -1, 0);
        Assert.Equal(Lattice.Mod(x, 528) - offset.Real, Lattice.Modulo(p.Re, p.Bits, level, 528), 1e-9);
    }

    [Fact]
    public void FlyingKeepsTheScaleAndZoomingThePosition()
    {
        var f = new ZoomFlight(Places.All[7].Center, Places.All[7].Width);
        f.Move(3, -4);
        Assert.Equal(Places.All[7].Width, f.Width);
        Assert.Equal(5, f.OffsetTo(Places.All[7].Center).Magnitude, 1e-9);
        var before = f.Position;
        Assert.True(f.Zoom(0.5));
        Assert.Equal(before, f.Position);
        Assert.Equal(10, f.OffsetTo(Places.All[7].Center).Magnitude, 1e-9);
    }

    /// <summary>The reference must follow the viewer, or deep grids lose their precision.</summary>
    [Fact]
    public void ReferenceStaysNearDuringLongZoom()
    {
        var target = Places.All[7].Center;
        var f = new ZoomFlight(target, 1e-4);
        f.Move(5, 0);
        while (f.Width > 1e-28)
        {
            var o = f.OffsetTo(target);
            f.Move(o.Real * 0.5, o.Imaginary * 0.5);
            Assert.True(f.Zoom(0.7));
            f.Update();
            f.Wait();
            f.Update();
            Assert.InRange(f.OffsetTo(f.Reference.Point).Magnitude, 0, 200);
            Assert.True(f.Reference.Orbit.Length > 1);
        }
    }

    [Theory]
    [InlineData(1.0, 1.0)]    // far outside, only smooth land
    [InlineData(-0.2, 0.0)]   // middle of the main lake
    public void ZoomStopsWhereThereIsNoFinerDetail(double re, double im)
    {
        var f = new ZoomFlight(BigComplex.From(re, im, 256), 3);
        int steps = 0;
        while (f.Zoom(0.8) && steps < 1000)
        {
            f.Update();
            f.Wait();
            steps++;
        }
        Assert.InRange(steps, 2, 60);
        Assert.True(f.Zoom(1.25)); // out is always possible
    }
}
