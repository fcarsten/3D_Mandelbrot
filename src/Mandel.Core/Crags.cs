using System.Numerics;

namespace Mandel.Core;

/// <summary>A position on the lattice of a level, see <see cref="Lattice"/>, in cells, modulo <see cref="Wrap"/>.</summary>
public readonly record struct Spot(double X, double Y, int Level)
{
    public const int Wrap = 1 << 22;

    public static Spot Of(BigInteger x, BigInteger y, int level) => new(Lattice.Mod(x, Wrap), Lattice.Mod(y, Wrap), level);

    public Spot Move(double x, double y) => this with { X = X + x, Y = Y + y };
}

/// <summary>
/// Rocks and ledges on the land. GPU twin: game/shaders/shape.glsl. The size of a ledge goes with the distance to the shore,
/// so every place has the same ones at any zoom, and there are finer ones towards the shore without end.
/// </summary>
public static class Crags
{
    private const int Finest = 2; // smallest ledges a grid can show, as a power of two in cells

    /// <param name="d">Distance to the shore in cells.</param>
    /// <returns>Height in cells.</returns>
    public static double Height(Spot at, double d)
    {
        if (!(d > 6)) return 0;
        double size = Math.Log2(d), sum = 0, gain = 1;
        for (int j = Math.Min((int)Math.Floor(size - 0.7), 12); j >= Math.Max(Finest, size - 6); j--)
        {
            double weight = Smooth(0.7, 2, size - j) * (1 - Smooth(4.5, 6, size - j)) * (j == Finest ? 0.5 : 1);
            double v = Smooth(0.36, 0.64, Noise(at, j)) - 0.5; // flat tops and steep sides
            sum += weight * gain * v * (1 << j);
            gain *= 1 + weight * 0.9 * v; // rough places next to smooth ones
        }
        return sum * 0.45;
    }

    private static double Noise(Spot at, int j)
    {
        double x = at.X / (1 << j), y = at.Y / (1 << j);
        double fx = Math.Floor(x), fy = Math.Floor(y);
        int i = (int)fx, k = (int)fy;
        uint seed = (uint)(at.Level + j);
        (x, y) = (x - fx, y - fy);
        (x, y) = (x * x * (3 - 2 * x), y * y * (3 - 2 * y));
        double a = Hash(i, k, seed), b = Hash(i + 1, k, seed), c = Hash(i, k + 1, seed), d = Hash(i + 1, k + 1, seed);
        return a + (b - a) * x + (c - a) * y + (a - b - c + d) * x * y;
    }

    private static double Hash(int x, int y, uint seed)
    {
        uint h = (uint)(x & 1023) * 374761393u + (uint)(y & 1023) * 668265263u + seed * 2246822519u;
        h = (h ^ (h >> 13)) * 1274126177u;
        h ^= h >> 16;
        return (h & 0xffffff) / 16777216.0;
    }

    private static double Smooth(double a, double b, double x)
    {
        double t = Math.Clamp((x - a) / (b - a), 0, 1);
        return t * t * (3 - 2 * t);
    }
}
