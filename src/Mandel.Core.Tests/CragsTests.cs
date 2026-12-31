using System.Numerics;
using Mandel.Core;
using Xunit;

public class CragsTests
{
    private static readonly BigInteger X = BigInteger.Parse("123456789012345678901234567890"), Y = -BigInteger.Parse("98765432109876543210");

    /// <summary>A grid with cells of half the size shows the same rocks, and only adds finer ones.</summary>
    [Fact]
    public void LevelsAgree()
    {
        double worst = 0, highest = 0;
        for (int i = 0; i < 2000; i++)
        {
            double d = 200 + i;
            double coarse = Crags.Height(Spot.Of(X + 7 * i, Y - 3 * i, -40), d);
            double fine = Crags.Height(Spot.Of(2 * (X + 7 * i), 2 * (Y - 3 * i), -41), 2 * d) / 2;
            worst = Math.Max(worst, Math.Abs(coarse - fine));
            highest = Math.Max(highest, Math.Abs(coarse));
        }
        Assert.True(highest > 5, $"flat: {highest}");
        Assert.True(worst < 1.5, $"levels differ by {worst} cells"); // half of the ledges that only the finer one shows
    }

    /// <summary>No jumps from one place, or one distance to the shore, to the next.</summary>
    [Fact]
    public void IsContinuous()
    {
        var at = Spot.Of(X, Y, -40);
        for (int i = 0; i < 20000; i++)
        {
            double d = 6 + i * 0.05, here = Crags.Height(at.Move(i * 0.01, 0), d);
            double next = Crags.Height(at.Move((i + 1) * 0.01, 0), d + 0.05);
            Assert.True(Math.Abs(next - here) < 0.1, $"jump of {next - here} at distance {d}");
        }
    }
}
