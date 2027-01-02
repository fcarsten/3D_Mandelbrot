using Godot;

namespace MandelbrotFlyer.Games;

/// <summary>The surface of a landing pad, seen from above: dark slabs, rings, and the Mandelbrot set as the sign of the couriers.</summary>
internal static class PadPaint
{
    private const int Size = 512;

    /// <summary>A normal map without any bumps, so that the rock below does not show through.</summary>
    public static Texture2D Smooth()
    {
        var image = Image.CreateEmpty(4, 4, false, Image.Format.Rgba8);
        image.Fill(new Color(0.5f, 0.5f, 1));
        return ImageTexture.CreateFromImage(image);
    }

    /// <returns>Colours with a transparent surrounding, and the part that glows at night.</returns>
    public static (Texture2D Paint, Texture2D Glow) For(Color color)
    {
        Color slab = new("545b62"), joint = new("3a4046"), sign = new("f4f1e6");
        byte[] paint = new byte[Size * Size * 4], glow = new byte[Size * Size * 4];
        for (int y = 0; y < Size; y++)
        {
            for (int x = 0; x < Size; x++)
            {
                var p = new Vector2(x + 0.5f, y + 0.5f) / Size * 2 - Vector2.One;
                float r = p.Length(), angle = Mathf.PosMod(MathF.Atan2(p.Y, p.X) / Mathf.Tau * 12, 1);
                float along = Math.Min(angle, 1 - angle) * Mathf.Tau * r / 12, across = Math.Min(Math.Abs(r - 0.66f), Math.Abs(r - 0.4f));
                var c = slab.Lerp(joint, 1 - Mathf.SmoothStep(0.004f, 0.012f, Math.Min(r > 0.4f ? along : 1, across)));
                float ring = Band(r, 0.86f, 0.95f), inner = Band(r, 0.78f, 0.82f), set = r < 0.7f ? InSet(p / 0.44f) : 0;
                c = c.Lerp(color, ring).Lerp(sign, Math.Max(inner, set));
                Put(paint, x, y, c, 1 - Mathf.SmoothStep(0.985f, 1, r));
                Put(glow, x, y, Colors.Black.Lerp(color, ring).Lerp(sign, Math.Max(inner, set)), 1);
            }
        }
        return (Texture(paint), Texture(glow));
    }

    private static float Band(float r, float from, float to) => Mathf.SmoothStep(from - 0.004f, from + 0.004f, r) * (1 - Mathf.SmoothStep(to - 0.004f, to + 0.004f, r));

    /// <summary>Share of a pixel inside the set, which points upwards in the picture.</summary>
    private static float InSet(Vector2 p)
    {
        const float step = 1f / Size;
        int inside = 0;
        for (int k = 0; k < 4; k++)
        {
            float re = p.Y + (k & 1) * 2 * step - 0.65f, im = p.X + (k >> 1) * 2 * step, a = 0, b = 0;
            int n = 0;
            while (n < 50 && a * a + b * b < 4) (a, b, n) = (a * a - b * b + re, 2 * a * b + im, n + 1);
            if (n == 50) inside++;
        }
        return inside / 4f;
    }

    private static void Put(byte[] to, int x, int y, Color c, float alpha)
    {
        int i = (y * Size + x) * 4;
        (to[i], to[i + 1], to[i + 2], to[i + 3]) = ((byte)c.R8, (byte)c.G8, (byte)c.B8, (byte)(alpha * 255));
    }

    private static ImageTexture Texture(byte[] data)
    {
        var image = Image.CreateFromData(Size, Size, false, Image.Format.Rgba8, data);
        image.GenerateMipmaps();
        return ImageTexture.CreateFromImage(image);
    }
}
