using System.Numerics;

namespace Mandel.Core;

/// <summary>Complex number in binary fixed point with <see cref="Bits"/> fractional bits.</summary>
public readonly record struct BigComplex(BigInteger Re, BigInteger Im, int Bits)
{
    public static BigComplex Zero(int bits) => new(0, 0, bits);

    public static BigComplex From(double re, double im, int bits) => new(ToFixed(re, bits), ToFixed(im, bits), bits);

    /// <summary>Adds an offset that may be far below double resolution relative to this value.</summary>
    public BigComplex Offset(double re, double im) => new(Re + ToFixed(re, Bits), Im + ToFixed(im, Bits), Bits);

    public static BigComplex operator +(BigComplex a, BigComplex b) => new(a.Re + b.Re, a.Im + b.Im, a.Bits);
    public static BigComplex operator -(BigComplex a, BigComplex b) => new(a.Re - b.Re, a.Im - b.Im, a.Bits);

    public BigComplex Square() => new(((Re + Im) * (Re - Im)) >> Bits, (Re * Im) >> (Bits - 1), Bits);

    public Complex ToComplex() => new(ToDouble(Re, Bits), ToDouble(Im, Bits));

    /// <summary>Both parts as decimal numbers with this many digits after the point, rounded down.</summary>
    public (string Re, string Im) ToDecimal(int digits) => (ToDecimal(Re, Bits, digits), ToDecimal(Im, Bits, digits));

    private static string ToDecimal(BigInteger v, int bits, int digits)
    {
        string s = ((BigInteger.Abs(v) * BigInteger.Pow(10, digits)) >> bits).ToString().PadLeft(digits + 1, '0');
        return (v.Sign < 0 ? "-" : "+") + s[..^digits] + (digits > 0 ? "." + s[^digits..] : "");
    }

    /// <summary>Exact conversion of a double, truncated to the available fractional bits.</summary>
    private static BigInteger ToFixed(double v, int bits)
    {
        if (v == 0) return BigInteger.Zero;
        if (!double.IsFinite(v)) throw new ArgumentOutOfRangeException(nameof(v));
        int shift = Math.ILogB(v) - 52;
        var mantissa = new BigInteger(Math.ScaleB(v, -shift));
        int s = bits + shift;
        return s >= 0 ? mantissa << s : mantissa >> -s;
    }

    private static double ToDouble(BigInteger v, int bits)
    {
        int extra = Math.Max(0, (int)BigInteger.Abs(v).GetBitLength() - 64);
        return Math.ScaleB((double)(v >> extra), extra - bits);
    }
}
