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
        var place = Places.All[7];
        var v = new Viewpoint(place.Center, place.Width).Move(3, -4);
        Assert.Equal(place.Width, v.Width);
        Assert.Equal(5, v.OffsetTo(place.Center).Magnitude, 1e-9);
        var z = v.Zoom(0.5);
        Assert.Equal(v.Point, z.Point);
        Assert.Equal(10, z.OffsetTo(place.Center).Magnitude, 1e-9);
    }

    /// <summary>The reference must follow the viewer, or deep grids lose their precision.</summary>
    [Fact]
    public void ReferenceStaysNearDuringLongZoom()
    {
        var target = Places.All[7].Center;
        var v = new Viewpoint(target, 1e-4).Move(5, 0);
        var tracker = new ReferenceTracker(v);
        while (v.Width > 1e-28)
        {
            var o = v.OffsetTo(target);
            v = v.Move(o.Real * 0.5, o.Imaginary * 0.5);
            Assert.True(tracker.CoastInReach(v));
            v = v.Zoom(0.7);
            tracker.Update(v);
            tracker.Wait();
            tracker.Update(v);
            Assert.InRange(v.OffsetTo(tracker.Reference.Point).Magnitude, 0, 200);
            Assert.True(tracker.Reference.Orbit.Length > 1);
        }
    }

    [Theory]
    [InlineData(1.0, 1.0)]    // far outside, only smooth land
    [InlineData(-0.2, 0.0)]   // middle of the main lake
    public void NoCoastWhereThereIsNoFinerDetail(double re, double im)
    {
        var v = new Viewpoint(BigComplex.From(re, im, Places.Bits), 3);
        var tracker = new ReferenceTracker(v);
        int steps = 0;
        while (tracker.CoastInReach(v) && steps < 1000)
        {
            v = v.Zoom(0.8);
            tracker.Update(v);
            tracker.Wait();
            steps++;
        }
        Assert.InRange(steps, 2, 60);
    }
}
