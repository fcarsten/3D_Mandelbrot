using System.Numerics;

namespace Mandel.Core;

/// <param name="D">Distance estimate in units of the cell size; 0 when the point did not escape.</param>
/// <param name="Nu">Smooth iteration count.</param>
/// <param name="Iterations">Iterations performed.</param>
public readonly record struct Sample(double D, double Nu, int Iterations)
{
    public bool Escaped => D > 0;
}

/// <summary>CPU reference for game/shaders/fractal.glsl. Keep both in step.</summary>
public static class Fractal
{
    public const double Bailout = 1e6;
    private static readonly double LogBailout = Math.Log(Bailout);

    private static Sample Finish(Complex z, Complex dz, int n)
    {
        double a = z.Magnitude, la = Math.Log(a);
        return new Sample(2 * a * la / dz.Magnitude, n - Math.Log2(la / LogBailout), n);
    }

    /// <summary>Direct iteration in double precision. The derivative is pre-multiplied by the cell size.</summary>
    public static Sample Direct(Complex c, double cell, int maxIterations)
    {
        Complex z = 0, dz = 0;
        for (int n = 1; n <= maxIterations; n++)
        {
            dz = 2 * z * dz + cell;
            z = z * z + c;
            if (z.Real * z.Real + z.Imaginary * z.Imaginary > Bailout * Bailout) return Finish(z, dz, n);
        }
        return new Sample(0, maxIterations, maxIterations);
    }

    /// <summary>Slow, high-precision iteration used as ground truth.</summary>
    public static Sample Exact(BigComplex c, double cell, int maxIterations)
    {
        var zb = BigComplex.Zero(c.Bits);
        Complex z = 0, dz = 0;
        for (int n = 1; n <= maxIterations; n++)
        {
            dz = 2 * z * dz + cell;
            zb = zb.Square() + c;
            z = zb.ToComplex();
            if (z.Magnitude > Bailout) return Finish(z, dz, n);
        }
        return new Sample(0, maxIterations, maxIterations);
    }

    /// <summary>Orbit Z[0]=0, Z[1]=c, ... ending at escape or after maxIterations.</summary>
    public static Complex[] ReferenceOrbit(BigComplex c, int maxIterations)
    {
        var orbit = new List<Complex>(maxIterations + 1) { Complex.Zero };
        var z = BigComplex.Zero(c.Bits);
        for (int n = 1; n <= maxIterations; n++)
        {
            z = z.Square() + c;
            var v = z.ToComplex();
            orbit.Add(v);
            if (v.Magnitude > Bailout) break;
        }
        return orbit.ToArray();
    }

    /// <summary>Perturbation with rebasing. <paramref name="dc"/> is the offset from the reference point.</summary>
    public static Sample Perturbed(Complex[] orbit, Complex dc, double cell, int maxIterations)
    {
        // Written out in real numbers: System.Numerics.Complex is several times slower here.
        double dr = 0, di = 0, zr = 0, zi = 0, wr = 0, wi = 0, cr = dc.Real, ci = dc.Imaginary;
        int m = 0, last = orbit.Length - 1;
        for (int n = 1; n <= maxIterations; n++)
        {
            (wr, wi) = (2 * (zr * wr - zi * wi) + cell, 2 * (zr * wi + zi * wr));
            double tr = 2 * orbit[m].Real + dr, ti = 2 * orbit[m].Imaginary + di;
            (dr, di) = (tr * dr - ti * di + cr, tr * di + ti * dr + ci);
            m++;
            zr = orbit[m].Real + dr;
            zi = orbit[m].Imaginary + di;
            double r2 = zr * zr + zi * zi;
            if (r2 > Bailout * Bailout) return Finish(new(zr, zi), new(wr, wi), n);
            if (r2 < dr * dr + di * di || m == last) (dr, di, m) = (zr, zi, 0);
        }
        return new Sample(0, maxIterations, maxIterations);
    }

    /// <summary>Newton refinement of a pre-periodic (Misiurewicz) point: z(pre+period) = z(pre).</summary>
    public static BigComplex Misiurewicz(Complex guess, int pre, int period, int bits)
    {
        var c = BigComplex.From(guess.Real, guess.Imaginary, bits);
        for (int step = 0; step < 60; step++)
        {
            var zb = BigComplex.Zero(bits);
            var zPre = zb;
            Complex dz = 0, dzPre = 0;
            for (int n = 1; n <= pre + period; n++)
            {
                dz = 2 * zb.ToComplex() * dz + 1;
                zb = zb.Square() + c;
                if (n == pre) { zPre = zb; dzPre = dz; }
            }
            var delta = (zb - zPre).ToComplex() / (dz - dzPre);
            c = c.Offset(-delta.Real, -delta.Imaginary);
            if (delta.Magnitude < Math.ScaleB(1, -bits + 16)) break;
        }
        return c;
    }
}
