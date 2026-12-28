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

    private static readonly Complex Forward = new(0, -1);

    private static ZoomFlight Start(int place)
    {
        var f = new ZoomFlight(Places.All[place].Center, Places.All[place].Width);
        f.PlaceAt(0, ZoomFlight.IdealDistance);
        return f;
    }

    [Fact]
    public void HalvingTheDistanceHalvesTheWidth()
    {
        var f = Start(7);
        double width = f.Width, distance = (f.Focus!.Value - f.Position).ToComplex().Magnitude;
        while ((f.Focus!.Value - f.Position).ToComplex().Magnitude > distance / 2) f.Move(0, -0.05);
        Assert.Equal(0.5, f.Width / width, 0.01);
        Assert.Equal(ZoomFlight.IdealDistance, f.FocusOffset!.Value.Magnitude, 0.5);
    }

    [Fact]
    public void FlyingAwayZoomsOutAndCruiseKeepsScale()
    {
        var f = Start(7);
        double width = f.Width;
        for (int i = 0; i < 100; i++) f.Move(0, 0.3);
        Assert.True(f.Width > width * 1.5);
        width = f.Width;
        f.Mode = FocusMode.Cruise;
        f.Move(20, -20);
        Assert.Equal(width, f.Width);
    }

    /// <summary>A long dive must stay on the boundary: land in view, and never only open sea.</summary>
    [Theory]
    [InlineData(1)]
    [InlineData(3)]
    [InlineData(4)]
    public void DiveKeepsSceneryInView(int place)
    {
        var f = Start(place);
        f.Update(Forward, true, 0.01);
        while (f.Width > 1e-20)
        {
            f.Move(0, -0.5);
            // Steer towards the focus, as a pilot would.
            var o = f.FocusOffset!.Value;
            f.Move(o.Real * 0.02, 0);
            f.Update(o / o.Magnitude, true, 0.01);
            f.WaitForSearch();
        }
        var at = (f.Focus!.Value - f.Reference.Point).ToComplex();
        double unit = f.Unit, highest = 0;
        int max = Reference.IterationsFor(f.Width) + 3000;
        for (int i = 0; i < 400; i++)
        {
            var c = at + new Complex(i % 20 - 9.5, i / 20 - 9.5) * unit * 4;
            highest = Math.Max(highest, f.Reference.Sample(c, unit, max).D);
        }
        Assert.InRange(highest, 2, 300);
    }

    [Fact]
    public void NewFocusIsAheadAndOnTheBoundary()
    {
        var f = Start(7);
        var old = f.Focus!.Value;
        for (int i = 0; i < 50; i++) f.Update(new Complex(1, 0), true, 0.01);
        f.WaitForSearch();
        f.Update(new Complex(1, 0), false, 0.01);
        Assert.NotEqual(old, f.Focus!.Value);
        var o = f.FocusOffset!.Value;
        Assert.InRange(Math.Abs(o.Phase), 0, 0.61);
        Assert.True(f.Reference.Sample(Complex.Zero, f.Unit, 8000).D < 0.05);
    }
}
