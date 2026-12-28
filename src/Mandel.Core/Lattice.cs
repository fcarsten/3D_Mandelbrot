using System.Numerics;

namespace Mandel.Core;

/// <summary>
/// Grid positions at any depth. Level k has a spacing of 2^k in the complex plane, so points of a
/// level are also points of every finer level.
/// </summary>
public static class Lattice
{
    /// <summary>Index of the grid point at or below a fixed-point coordinate.</summary>
    public static BigInteger Floor(BigInteger v, int bits, int level) => v >> Shift(bits, level);

    /// <summary>Position in grid cells, split into an index modulo m and a fraction.</summary>
    public static double Modulo(BigInteger v, int bits, int level, int m)
    {
        int shift = Shift(bits, level);
        var index = v >> shift;
        double fraction = new BigComplex(v - (index << shift), 0, shift).ToComplex().Real;
        return Mod(index, m) + fraction;
    }

    public static int Mod(BigInteger index, int m)
    {
        int r = (int)(index % m);
        return r < 0 ? r + m : r;
    }

    /// <summary>Offset of a grid point from a reference point.</summary>
    public static Complex OffsetFrom(BigInteger x, BigInteger y, int level, BigComplex reference)
    {
        int shift = Shift(reference.Bits, level);
        return new BigComplex((x << shift) - reference.Re, (y << shift) - reference.Im, reference.Bits).ToComplex();
    }

    private static int Shift(int bits, int level) => bits + level >= 0
        ? bits + level
        : throw new ArgumentOutOfRangeException(nameof(level), "Grid is finer than the number format");
}
