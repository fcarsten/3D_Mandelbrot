using System.Numerics;

namespace Mandel.Games;

/// <summary>A storm at travel scale. Positions are absolute, in units at home scale.</summary>
/// <param name="Drift">Units per second.</param>
/// <param name="Strength">0 to 1; storms grow and fade.</param>
public readonly record struct Storm(Complex Middle, Complex Drift, float Radius, float Strength)
{
    /// <summary>Strength at a place: full in the inner half, none at the rim.</summary>
    public float At(Complex place) => Strength * Smooth(2 * (1 - (float)((place - Middle).Magnitude / Radius)));

    internal static float Smooth(float x) => Math.Clamp(x, 0, 1) is var t ? t * t * (3 - 2 * t) : 0;
}

/// <summary>A wind that blows along a curve from one settlement to another.</summary>
public sealed class AirStream(Complex from, Complex bend, Complex to, float strength)
{
    public const float HalfWidth = 380;
    public const int Parts = 32;

    public float Strength { get; } = strength;

    /// <summary>Points along the curve, in the direction of the wind.</summary>
    public Complex[] Path { get; } = [.. Enumerable.Range(0, Parts + 1).Select(i =>
    {
        double t = (double)i / Parts;
        return (1 - t) * (1 - t) * from + 2 * t * (1 - t) * bend + t * t * to;
    })];

    /// <summary>Direction of the wind, with its share of the full speed as length.</summary>
    public Complex At(Complex place)
    {
        double best = HalfWidth;
        Complex way = 0;
        for (int i = 0; i < Parts; i++)
        {
            Complex a = Path[i], ab = Path[i + 1] - a, ap = place - a;
            double t = Math.Clamp((ap.Real * ab.Real + ap.Imaginary * ab.Imaginary) / (ab.Real * ab.Real + ab.Imaginary * ab.Imaginary), 0, 1);
            double d = (ap - t * ab).Magnitude;
            if (d < best) (best, way) = (d, ab / ab.Magnitude);
        }
        return way * Strength * Storm.Smooth(2 * (1 - (float)(best / HalfWidth)));
    }
}

/// <summary>
/// Storms and winds over the settlements. They follow from the seed and the time alone, so they need no state, and everybody sees the same.
/// Each storm and wind has a slot; when its time is over, another one takes the slot, elsewhere.
/// </summary>
public sealed class Weather(int seed, IReadOnlyList<Settlement> settlements)
{
    private const int StormSlots = 7, StreamSlots = 4;
    private const double StormLife = 420, StreamLife = 660, Change = 45; // seconds; the last one for growing and fading

    private int _tick = -1;
    private double _time;
    private Storm[] _storms = [];
    private readonly (int Round, AirStream? Stream)[] _streams = new (int, AirStream?)[StreamSlots];
    private AirStream[] _blowing = [];

    /// <summary>Replaces the weather, for tests.</summary>
    public (Storm[] Storms, AirStream[] Streams)? Given { get; set; }

    public IReadOnlyList<Storm> Storms => Given?.Storms ?? _storms;
    public IReadOnlyList<AirStream> Streams => Given?.Streams ?? _blowing;

    /// <summary>Moves on to a time.</summary>
    public void Update(int tick)
    {
        if (tick == _tick || settlements.Count < 2) return;
        _tick = tick;
        double time = _time = (double)tick / Engine.World.TicksPerSecond;
        _storms = [.. Enumerable.Range(0, StormSlots).Select(i => StormIn(i, time)).Where(s => s.Strength > 0)];
        _blowing = [.. Enumerable.Range(0, StreamSlots).Select(i => StreamIn(i, time)).Where(s => s.Strength > 0)];
    }

    /// <summary>0 to 1.</summary>
    public float StormAt(Complex place)
    {
        float most = 0;
        foreach (var s in Storms) most = Math.Max(most, s.At(place));
        return most;
    }

    /// <summary>Wind at a place: 1 is the full speed of a stream. Storms turn around their middle.</summary>
    public Complex WindAt(Complex place)
    {
        Complex sum = 0;
        foreach (var s in Streams) sum += s.At(place);
        foreach (var s in Storms)
            if (s.At(place) is > 0 and var k && (place - s.Middle) is { Magnitude: > 1 } o) sum += o / o.Magnitude * Complex.ImaginaryOne * (0.6 * k);
        return sum;
    }

    /// <summary>Gusts inside storms, at full strength: about -1 to 1 to the sides, and mostly downwards. They change within a second or two.</summary>
    public Vector3 Gust => new(Noise(1, 1.3), -0.62f + 0.6f * Noise(2, 1.7), Noise(3, 1.3));

    /// <summary>A number from -1 to 1 that changes smoothly with time.</summary>
    private float Noise(int channel, double period)
    {
        double at = _time / period;
        int i = (int)Math.Floor(at);
        float Value(int k) => new Random(unchecked(seed * 92821 + channel * 15485863 + k * 32452843)).NextSingle() * 2 - 1;
        return float.Lerp(Value(i), Value(i + 1), Storm.Smooth((float)(at - i)));
    }

    private (int Round, double Age, Random Random) Slot(int i, int slots, double life, double time, int kind)
    {
        double shifted = time + life * (i + 0.35) / slots; // not all change at once, and some are there from the start
        int round = (int)Math.Floor(shifted / life);
        return (round, shifted - round * life, new Random(unchecked(seed * 92821 + kind * 31337 + i * 7919 + round * 104729)));
    }

    private static float Strength(double age, double life) => Storm.Smooth((float)(Math.Min(age, life - age) / Change));

    private static Complex Place(Settlement s) => s.Pad.ToComplex() / Settlement.Unit;

    private Storm StormIn(int i, double time)
    {
        var (_, age, random) = Slot(i, StormSlots, StormLife, time, 1);
        // On the way between two settlements, where it matters
        var (a, b) = Pair(random, 1500, 9000);
        double t = 0.25 + 0.5 * random.NextDouble(), turn = random.NextDouble() * Math.Tau;
        var way = Place(b) - Place(a);
        var start = Place(a) + way * t + Complex.FromPolarCoordinates(600 * random.NextDouble(), random.NextDouble() * Math.Tau);
        var drift = Complex.FromPolarCoordinates(2 + 4 * random.NextDouble(), turn);
        return new Storm(start + drift * (age - StormLife / 2), drift, 300 + 400 * random.NextSingle(), Strength(age, StormLife));
    }

    private AirStream StreamIn(int i, double time)
    {
        var (round, age, random) = Slot(i, StreamSlots, StreamLife, time, 2);
        float strength = Strength(age, StreamLife);
        if (_streams[i] is { Stream: { } old } known && known.Round == round && old.Strength == strength) return old;
        var (a, b) = Pair(random, 3500, 12000);
        Complex from = Place(a), to = Place(b), way = to - from;
        var made = new AirStream(from, (from + to) / 2 + way * Complex.ImaginaryOne * (random.NextDouble() - 0.5) * 0.7, to, strength);
        _streams[i] = (round, made);
        return made;
    }

    /// <summary>Two settlements at such a distance, if there are any.</summary>
    private (Settlement A, Settlement B) Pair(Random random, double least, double most)
    {
        for (int i = 0; ; i++)
        {
            var (a, b) = (settlements[random.Next(settlements.Count)], settlements[random.Next(settlements.Count)]);
            if (a != b && (i > 60 || a.Distance(b.View) is var d && d >= least && d <= most)) return (a, b);
        }
    }
}
