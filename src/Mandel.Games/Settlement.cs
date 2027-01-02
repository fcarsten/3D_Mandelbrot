using System.Numerics;
using Mandel.Core;
using Mandel.Engine;

namespace Mandel.Games;

/// <summary>A house of a settlement, relative to the pad, in units at home scale.</summary>
/// <param name="Lift">How much higher its floor is than the land below its middle, so that no corner is buried.</param>
/// <param name="Turn">Direction of its front, which looks at the pad.</param>
/// <param name="Kind">Any number from 0; the display decides what it means.</param>
public readonly record struct House(float X, float Z, float Lift, float Turn, int Kind);

/// <summary>A place where people live, with a pad to land on. Fixed in the plane, and made for one scale, <see cref="Courier.HomeWidth"/>.</summary>
/// <param name="Size">Most houses it may have.</param>
public sealed record Settlement(string Name, BigComplex Pad, byte Size = 10)
{
    /// <summary>Size in the plane of a unit at home scale.</summary>
    public const double Unit = Courier.HomeWidth / Viewpoint.ViewUnits;
    public const float Radius = 45; // up to where houses stand

    /// <summary>Chosen by hand, around the place where players start. All others come from <see cref="SettlementFinder"/>.</summary>
    public static IReadOnlyList<Settlement> First { get; } =
        [At("Seahorse Landing", -242, 198), At("Fernhook", 139, 1521), At("Spiral Reach", -59, -2745)];

    /// <param name="x">In units at home scale, relative to the middle of the region.</param>
    private static Settlement At(string name, double x, double z) =>
        new(name, new Viewpoint(BigComplex.From(-0.7463, 0.1102, Places.Bits), Courier.HomeWidth).Move(x, z).Point);

    /// <summary>The settlement at home scale.</summary>
    public Viewpoint View => new(Pad, Courier.HomeWidth);

    /// <summary>Distance from a viewpoint in units at home scale, whatever its own scale.</summary>
    public double Distance(Viewpoint from) => View.OffsetTo(from.Point).Magnitude;

    public void Write(BinaryWriter w)
    {
        w.Write(Name);
        View.Write(w);
        w.Write(Size);
    }

    public static Settlement Read(BinaryReader r)
    {
        string name = r.ReadString();
        return name.Length is > 0 and < 40 ? new Settlement(name, Viewpoint.Read(r).Point, r.ReadByte()) : throw new InvalidDataException("Bad name");
    }

    /// <summary>Places for houses on dry and gentle land. The same for everyone with the same rules.</summary>
    public House[] Houses(Rules rules)
    {
        const float apart = 11, corner = 2.5f;
        var (ground, view) = (new ComputedGround(View, () => rules), View);
        var houses = new List<House>();
        for (int i = 0; i < 90 && houses.Count < Size; i++)
        {
            float away = 13 + (Radius - 13) * MathF.Sqrt(i / 90f), angle = i * 2.4f;
            var at = new Vector2(MathF.Cos(angle), MathF.Sin(angle)) * away;
            if (houses.Any(h => Vector2.Distance(new(h.X, h.Z), at) < apart)) continue;
            float middle = ground.Height(view, at.X, at.Y), low = middle, high = middle;
            for (int k = 0; k < 4; k++)
            {
                float h = ground.Height(view, at.X + (k % 2 == 0 ? corner : -corner), at.Y + (k < 2 ? corner : -corner));
                (low, high) = (Math.Min(low, h), Math.Max(high, h));
            }
            if (low < rules.Water + 0.5f || high - low > 2.2f) continue;
            houses.Add(new House(at.X, at.Y, high - middle, MathF.Atan2(-at.X, -at.Y), houses.Count));
        }
        return [.. houses];
    }

    /// <summary>Standing on the pad, looking towards another settlement.</summary>
    public StartPoint OnPad(Settlement towards)
    {
        var way = View.OffsetTo(towards.Pad);
        return new StartPoint(View, 1, MathF.Atan2(-(float)way.Real, -(float)way.Imaginary), -0.15f, Standing: true);
    }

    /// <summary>A start from which the settlement is in sight.</summary>
    public StartPoint Approach(Rules rules)
    {
        const float distance = 48, height = 9;
        var (ground, view) = (new ComputedGround(View, () => rules), View);
        float pad = rules.Surface(ground.Height(view, 0, 0)), best = float.MaxValue, bestAngle = 0;
        for (int i = 0; i < 24; i++)
        {
            float angle = MathF.Tau * i / 24, here = 0, cost = 0;
            for (int j = 1; j <= 6; j++)
            {
                float d = distance * j / 6;
                here = rules.Surface(ground.Height(view, MathF.Sin(angle) * d, MathF.Cos(angle) * d));
                cost = Math.Max(cost, here - pad); // what stands in the way
            }
            cost += 0.5f * Math.Abs(here - pad);
            if (cost < best) (best, bestAngle) = (cost, angle);
        }
        return new StartPoint(view.Move(MathF.Sin(bestAngle) * distance, MathF.Cos(bestAngle) * distance), height, bestAngle, -0.2f);
    }
}
