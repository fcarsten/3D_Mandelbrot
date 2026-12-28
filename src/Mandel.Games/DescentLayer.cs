using System.Numerics;
using Mandel.Core;
using Mandel.Engine;

namespace Mandel.Games;

/// <summary>Energy to collect. The position is relative to the entry of the layer, in units.</summary>
/// <param name="Returns">Tick at which a collected orb is back; 0 if it is there.</param>
public record struct Orb(float X, float Y, float Z, int Returns);

/// <summary>A place where a dive to the next layer is possible.</summary>
public sealed class Gate(BigComplex center, double width)
{
    public BigComplex Center { get; } = center;

    /// <summary>Scale of the layer below.</summary>
    public double Width { get; } = width;

    public bool Found { get; set; }

    /// <summary>Layer below; -1 until someone dives.</summary>
    public int Layer { get; set; } = -1;
}

/// <summary>
/// A landscape at one scale, where a part of the game takes place. Orbs and gates follow from the entry
/// point alone, so the same dive leads to the same place for everyone.
/// </summary>
public sealed class DescentLayer(int depth, int parent, Viewpoint entry)
{
    private const int Trails = 10, OrbsPerTrail = 5, Gates = 3;

    public int Depth { get; } = depth;

    /// <summary>Layer above, or -1.</summary>
    public int Parent { get; } = parent;

    public Viewpoint Entry { get; } = entry;

    /// <summary>False until orbs and gates have been placed.</summary>
    public bool Ready { get; set; }

    public Orb[] OrbList { get; set; } = [];
    public Gate[] GateList { get; set; } = [];

    /// <summary>Finds places for orbs and gates. Takes some tenths of a second.</summary>
    public static (Orb[] Orbs, Gate[] Gates) Build(Viewpoint entry, Rules rules)
    {
        var random = new Random(Seed(entry.Point));
        var reference = new Reference(entry.Point, Reference.IterationsFor(entry.Width));
        return (PlaceOrbs(entry, rules, reference, random), PlaceGates(entry, reference, random));
    }

    /// <summary>The same on every computer, unlike GetHashCode.</summary>
    private static int Seed(BigComplex c)
    {
        uint h = 2166136261;
        foreach (byte b in c.Re.ToByteArray().Concat(c.Im.ToByteArray())) h = (h ^ b) * 16777619;
        return (int)h;
    }

    private static Complex RandomPoint(Random random, double from, double to) =>
        Complex.FromPolarCoordinates(from + (to - from) * random.NextDouble(), Math.Tau * random.NextDouble());

    /// <summary>Trails of orbs along the rivers, so that collecting means flying low through valleys.</summary>
    private static Orb[] PlaceOrbs(Viewpoint entry, Rules rules, Reference reference, Random random)
    {
        const double step = 7, shore = 3;
        var ground = new ComputedGround(entry, () => rules);
        int max = Reference.IterationsFor(entry.Width);
        double Distance(Complex at) => reference.Sample(at * entry.Unit, entry.Unit, max).D; // to the set, in units
        var orbs = new List<Orb>();
        for (int attempt = 0; attempt < 2000 && orbs.Count < Trails * OrbsPerTrail; attempt++)
        {
            var at = RandomPoint(random, 20, Descent.Radius - 40);
            if (Distance(at) is < 1 or > 15) continue;
            var trail = new List<Orb>();
            Complex direction = 0;
            for (int i = 0; i < OrbsPerTrail * 3 && trail.Count < OrbsPerTrail; i++)
            {
                double d = Distance(at);
                var slope = new Complex(Distance(at + 1) - Distance(at - 1), Distance(at + Complex.ImaginaryOne) - Distance(at - Complex.ImaginaryOne));
                if (d <= 0 || slope.Magnitude < 1e-3) break;
                slope /= slope.Magnitude;
                if (Math.Abs(d - shore) > 1.5) // first get close to the river
                {
                    at -= slope * Math.Clamp(d - shore, -3, 3);
                    continue;
                }
                bool free = orbs.Concat(trail).All(o => (new Complex(o.X, o.Z) - at).Magnitude > step * 0.7);
                if (!free) break;
                float surface = rules.Surface(ground.Height(entry, (float)at.Real, (float)at.Imaginary));
                trail.Add(new Orb((float)at.Real, surface + 2.2f, (float)at.Imaginary, 0));
                var along = slope * Complex.ImaginaryOne;
                if ((along * Complex.Conjugate(direction)).Real < 0) along = -along; // do not turn back
                direction = along;
                at += along * step;
            }
            if (trail.Count >= 3) orbs.AddRange(trail);
        }
        return [.. orbs];
    }

    /// <summary>
    /// Gates are islands, small copies of the whole set. A step is at most 100 times, even if the island is smaller.
    /// Going on to the scale of the island itself would lead to islands within islands, whose periods multiply, and
    /// after a few layers there would be too many iterations.
    /// </summary>
    private static Gate[] PlaceGates(Viewpoint entry, Reference reference, Random random)
    {
        var gates = new List<Gate>();
        double below = entry.Width / 100;
        if (below < Viewpoint.MinWidth) return [];
        int max = Reference.IterationsFor(entry.Width);
        for (int attempt = 0; attempt < 1500 && gates.Count < Gates; attempt++)
        {
            var at = RandomPoint(random, 60, Descent.Radius - 30);
            var s = reference.Sample(at * entry.Unit, entry.Unit, max);
            if (!s.Escaped || s.D > 25) continue;
            var c = entry.Move(at.Real, at.Imaginary).Point;
            int period = Nucleus.FindPeriod(c, Math.Max(4, s.D * 1.5) * entry.Unit, 5000);
            if (period == 0 || Nucleus.Refine(c, period) is not { } island) continue;
            var offset = entry.OffsetTo(island);
            if (offset.Magnitude is < 50 or > Descent.Radius || gates.Any(g => (entry.OffsetTo(g.Center) - offset).Magnitude < 60)) continue;
            double width = Math.Max(below, Nucleus.Size(island, period) * 8);
            if (width < entry.Width / 25) gates.Add(new Gate(island, width));
        }
        return [.. gates];
    }
}
