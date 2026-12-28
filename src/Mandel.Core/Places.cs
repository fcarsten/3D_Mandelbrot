namespace Mandel.Core;

public sealed record Place(string Name, BigComplex Center, double Width);

/// <summary>Hand-picked views, from the full set to far beyond double precision.</summary>
public static class Places
{
    public const int Bits = 256; // precision of every position in the program

    public static IReadOnlyList<Place> All { get; } = Build();

    private static List<Place> Build()
    {
        var spiral = Fractal.Misiurewicz(new(-0.77568377, 0.13646737), 23, 2, Bits);
        var list = new List<Place>
        {
            new("Whole set", At(-0.75, 0), 3),
            new("Seahorse valley", At(-0.7463, 0.1102), 1e-2),
            new("Elephant valley", At(0.2925, 0.0149), 2e-2),
            new("Triple spirals", At(-0.0885, 0.6545), 1e-2),
            new("Double hook", At(-0.1011, 0.9563), 1e-2),
            new("Lightning", BigComplex.From(0, 1, Bits), 1e-3),
            new("Western needle", Fractal.Misiurewicz(new(-1.5436890, 0), 3, 1, Bits), 1e-3),
            new("Spiral, near", spiral, 1e-4),
            new("Spiral, 10^12", spiral, 1e-12),
            new("Spiral, 10^25", spiral, 1e-25),
        };
        AddMinibrot(list, "Seahorse island", spiral.Offset(3e-4, 2e-4), 2e-5);
        AddMinibrot(list, "Needle island", At(-1.7687, 0.0017), 1e-3);
        AddMinibrot(list, "Spiral island", spiral.Offset(1.1e-7, 0.4e-7), 2e-8);
        return list;
    }

    private static BigComplex At(double re, double im) => BigComplex.From(re, im, Bits);

    private static void AddMinibrot(List<Place> list, string name, BigComplex near, double radius)
    {
        for (double r = radius; r < radius * 100; r *= 2)
        {
            int period = Nucleus.FindPeriod(near, r, 20000);
            if (period == 0 || Nucleus.Refine(near, period) is not { } c) continue;
            if ((c - near).ToComplex().Magnitude > 0.01) continue; // Newton ran off to a distant nucleus
            list.Add(new Place(name, c, Nucleus.Size(c, period) * 8));
            return;
        }
        throw new InvalidOperationException($"No minibrot found for {name}");
    }
}
