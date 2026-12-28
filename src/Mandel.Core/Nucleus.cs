using System.Numerics;

namespace Mandel.Core;

/// <summary>Finds minibrots: small copies of the set, each centred on a periodic point (nucleus).</summary>
public static class Nucleus
{
    /// <summary>Lowest period of a nucleus within <paramref name="radius"/> of c, or 0 if none was found.</summary>
    public static int FindPeriod(BigComplex c, double radius, int maxPeriod)
    {
        var zb = BigComplex.Zero(c.Bits);
        double r = 0;
        Complex z = 0;
        for (int p = 1; p <= maxPeriod; p++)
        {
            r = r * r + 2 * z.Magnitude * r + radius; // radius of a disc containing the image of the start disc
            zb = zb.Square() + c;
            z = zb.ToComplex();
            if (z.Magnitude <= r) return p;
            if (z.Magnitude > 1e3 || r > 1e3) return 0;
        }
        return 0;
    }

    /// <summary>Newton iteration for z_period(c) = 0. Returns null if it does not converge.</summary>
    public static BigComplex? Refine(BigComplex c, int period)
    {
        for (int step = 0; step < 80; step++)
        {
            var zb = BigComplex.Zero(c.Bits);
            Complex dz = 0;
            for (int n = 0; n < period; n++)
            {
                var z = zb.ToComplex();
                if (z.Magnitude > 1e100) return null; // far outside the set; the number would grow without limit
                dz = 2 * z * dz + 1;
                zb = zb.Square() + c;
            }
            var delta = zb.ToComplex() / dz;
            if (!double.IsFinite(delta.Magnitude) || delta.Magnitude > 1) return null;
            c = c.Offset(-delta.Real, -delta.Imaginary);
            if (delta.Magnitude < Math.ScaleB(1, -c.Bits + 24)) return c;
        }
        return null;
    }

    /// <summary>Approximate size of the minibrot relative to the full set.</summary>
    public static double Size(BigComplex nucleus, int period)
    {
        var zb = BigComplex.Zero(nucleus.Bits);
        Complex l = 1, b = 1;
        for (int n = 1; n < period; n++)
        {
            zb = zb.Square() + nucleus;
            l *= 2 * zb.ToComplex();
            b += 1 / l;
        }
        return 1 / (l * l * b).Magnitude;
    }
}
