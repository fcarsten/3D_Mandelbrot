using System.Numerics;

namespace Mandel.Core;

/// <param name="D">Distance estimate in units of the cell size; 0 inside the set.</param>
/// <param name="Nu">Smooth iteration count.</param>
/// <param name="Iterations">Iterations performed.</param>
public readonly record struct Sample(double D, double Nu, int Iterations)
{
    /// <summary>Not inside the set. Includes points so close to its edge that they did not escape in time.</summary>
    public bool Escaped => D > 0;
}

/// <summary>CPU reference for game/shaders/fractal.glsl. Keep both in step.</summary>
public static class Fractal
{
    public const double Bailout = 1e6;
    private static readonly double LogBailout = Math.Log(Bailout);

    // Squared derivatives. Inside the set the derivative stays bounded, at its edge it explodes. Beyond the first limit, the
    // point is less than about 1e-10 cells from the edge; the second tells the two apart when the iterations run out.
    private const double Hopeless = 1e34, Edge = 1e4;

    private static double Square(Complex a) => a.Real * a.Real + a.Imaginary * a.Imaginary;

    /// <summary>
    /// A point that did not escape. At the edge that depends on rounding, so such points count as outside, at distance
    /// almost zero.
    /// </summary>
    private static Sample Stay(double derivative, int n) => new(derivative > Edge ? 1e-9 : 0, n, n);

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
            if (Square(dz) > Hopeless) return Stay(Square(dz), n - 1);
            z = z * z + c;
            if (z.Real * z.Real + z.Imaginary * z.Imaginary > Bailout * Bailout) return Finish(z, dz, n);
        }
        return Stay(Square(dz), maxIterations);
    }

    /// <summary>Slow, high-precision iteration used as ground truth.</summary>
    public static Sample Exact(BigComplex c, double cell, int maxIterations)
    {
        var zb = BigComplex.Zero(c.Bits);
        Complex z = 0, dz = 0;
        for (int n = 1; n <= maxIterations; n++)
        {
            dz = 2 * z * dz + cell;
            if (Square(dz) > Hopeless) return Stay(Square(dz), n - 1);
            zb = zb.Square() + c;
            z = zb.ToComplex();
            if (z.Magnitude > Bailout) return Finish(z, dz, n);
        }
        return Stay(Square(dz), maxIterations);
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
        // Inside the set, orbit and derivative settle into a cycle. Comparing them with an earlier state, taken at growing
        // intervals, saves most of the iterations there. The derivative must settle, too: near the edge, orbits can almost
        // repeat for a while, but then the derivative grows.
        double oldZr = 0, oldZi = 0, oldWr = 0, oldWi = 0;
        int next = 64;
        for (int n = 1; n <= maxIterations; n++)
        {
            (wr, wi) = (2 * (zr * wr - zi * wi) + cell, 2 * (zr * wi + zi * wr));
            if (wr * wr + wi * wi > Hopeless) return Stay(Hopeless, n - 1);
            double tr = 2 * orbit[m].Real + dr, ti = 2 * orbit[m].Imaginary + di;
            (dr, di) = (tr * dr - ti * di + cr, tr * di + ti * dr + ci);
            m++;
            zr = orbit[m].Real + dr;
            zi = orbit[m].Imaginary + di;
            double r2 = zr * zr + zi * zi;
            if (r2 > Bailout * Bailout) return Finish(new(zr, zi), new(wr, wi), n);
            if (r2 < dr * dr + di * di || m == last) (dr, di, m) = (zr, zi, 0);
            double away = (zr - oldZr) * (zr - oldZr) + (zi - oldZi) * (zi - oldZi);
            if (away < 1e-12 * r2 && (wr - oldWr) * (wr - oldWr) + (wi - oldWi) * (wi - oldWi) < 1e-12 * (wr * wr + wi * wi))
                return Stay(wr * wr + wi * wi, maxIterations);
            if (n == next) (oldZr, oldZi, oldWr, oldWi, next) = (zr, zi, wr, wi, next * 3 / 2);
        }
        return Stay(wr * wr + wi * wi, maxIterations);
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
