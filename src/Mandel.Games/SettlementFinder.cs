using System.Numerics;
using Mandel.Core;
using Mandel.Engine;

namespace Mandel.Games;

/// <summary>
/// Chooses places for settlements. The plane is divided into cells of 1 km at home scale; the best site of a cell follows from the land, and a
/// seed decides which cells are used. Only the host searches: the last digit of the results may differ between computers, so the
/// settlements are sent as they are. Takes some milliseconds per cell, so it can also be used during a game.
/// </summary>
public sealed class SettlementFinder(Rules rules, int seed)
{
    private const int Cell = 1000, Tries = 300;
    private const double Apart = 1300;

    /// <summary>Distances from the first settlement for the others, in km, in the order in which they are
    /// founded: near ones, and two areas further out for better wings, see <see cref="Courier.Reach"/>.</summary>
    private static readonly (double From, double To)[] Rings =
        [(1.5, 3.5), (2.5, 5), (3.5, 6), (7, 10), (8, 12), (10, 14), (11, 16), (13, 16.5), (18, 24), (20, 28), (24, 34), (28, 40), (32, 45)];

    private static readonly string[] Starts = ["Moss", "Amber", "Heron", "Tide", "Copper", "Willow", "Lantern", "Salt", "Ember", "Drift", "Star", "Cusp", "Mirror", "Otter", "Thistle", "Cloud"];
    private static readonly string[] Ends = ["haven", "point", "hollow", "wick", "ford", "mere", "rest", "gate", "holm", "cove"];

    private readonly Random _random = new(seed);

    /// <summary>The first settlements, and others up to this number.</summary>
    public List<Settlement> World(int count)
    {
        var all = Settlement.First.Take(count).ToList();
        for (int i = 0; all.Count < count && i < 3 * count; i++)
        {
            var (from, to) = Rings[i % Rings.Length];
            if (Find(all, from * 1000, to * 1000) is { } s) all.Add(s);
        }
        return all;
    }

    /// <summary>A new settlement at some distance from the first one and not too close to any, or null if there is no room.</summary>
    public Settlement? Find(IReadOnlyList<Settlement> others, double from, double to)
    {
        var home = others[0].Pad.ToComplex() / Settlement.Unit;
        int reach = (int)(to / Cell) + 1, x = (int)Math.Floor(home.Real / Cell), z = (int)Math.Floor(home.Imaginary / Cell);
        var cells = new List<(int X, int Z)>();
        for (int i = -reach; i <= reach; i++)
            for (int j = -reach; j <= reach; j++)
                if ((Middle(x + i, z + j) - home).Magnitude is var d && d >= from && d <= to) cells.Add((x + i, z + j));
        var order = cells.ToArray();
        _random.Shuffle(order);
        foreach (var c in order)
        {
            if (others.Any(o => (o.Pad.ToComplex() / Settlement.Unit - Middle(c.X, c.Z)).Magnitude < Apart - Cell)) continue;
            if (Site(c.X, c.Z) is not { } pad) continue;
            var s = new Settlement(Name(others), pad, (byte)_random.Next(5, 13));
            if (others.All(o => o.Distance(s.View) > Apart) && s.Houses(rules).Length >= 5) return s;
        }
        return null;
    }

    private static Complex Middle(int x, int z) => new((x + 0.5) * Cell, (z + 0.5) * Cell);

    private string Name(IReadOnlyList<Settlement> others)
    {
        string name;
        int tries = 0;
        do name = Starts[_random.Next(Starts.Length)] + Ends[_random.Next(Ends.Length)];
        while (tries++ < 1000 && others.Any(o => o.Name == name || tries < 200 && o.Name[..3] == name[..3]));
        return name;
    }

    /// <summary>The best level and dry place of a cell with room for houses and water in sight. The same for every seed.</summary>
    public BigComplex? Site(int cellX, int cellZ)
    {
        var random = new Random(unchecked(cellX * 7919 + cellZ * 104729 + 1));
        var middle = Middle(cellX, cellZ) * Settlement.Unit;
        var view = new Viewpoint(BigComplex.From(middle.Real, middle.Imaginary, Places.Bits), Courier.HomeWidth);
        var ground = new ComputedGround(view, () => rules);
        float Height(double x, double z) => ground.Height(view, (float)x, (float)z);
        (double X, double Z, double Flaws)? best = null;
        for (int i = 0; i < Tries; i++)
        {
            double x = (random.NextDouble() - 0.5) * Cell, z = (random.NextDouble() - 0.5) * Cell;
            float height = Height(x, z);
            if (height < rules.Water + 0.6f || height > 25) continue;
            double slope = Slope(x, z, height), room = slope > 0.3 ? 0 : Room(x, z);
            if (room < 0.55 || WaterNear(x, z) is not { } water) continue;
            double flaws = slope * 1.5 - room + water / 300;
            if (best is not { } b || flaws < b.Flaws) best = (x, z, flaws);
        }
        return best is { } found ? view.Move(Math.Round(found.X), Math.Round(found.Z)).Point : null;

        double Slope(double x, double z, float height)
        {
            double worst = 0;
            for (int k = 0; k < 8; k++)
            {
                var (sin, cos) = Math.SinCos(k * Math.PI / 4);
                foreach (double r in (ReadOnlySpan<double>)[2, 5, 7])
                {
                    float h = Height(x + r * cos, z + r * sin);
                    if (h < rules.Water + 0.5f) return 9;
                    worst = Math.Max(worst, Math.Abs(h - height) / r);
                }
            }
            return worst;
        }

        // Share of the surroundings where houses can stand
        double Room(double x, double z)
        {
            int good = 0;
            for (int k = 0; k < 60; k++)
            {
                double r = 10 + 35 * Math.Sqrt(k / 60.0), a = k * 2.4, u = x + r * Math.Cos(a), v = z + r * Math.Sin(a);
                var slope = new Vector2(Height(u + 2, v) - Height(u - 2, v), Height(u, v + 2) - Height(u, v - 2)) / 4;
                if (Height(u, v) > rules.Water + 0.5f && slope.Length() < 0.45f) good++;
            }
            return good / 60.0;
        }

        double? WaterNear(double x, double z)
        {
            for (double r = 10; r <= 150; r += 10)
                for (int k = 0; k < 16; k++)
                    if (Height(x + r * Math.Cos(k * Math.PI / 8), z + r * Math.Sin(k * Math.PI / 8)) < rules.Water) return r;
            return null;
        }
    }
}
