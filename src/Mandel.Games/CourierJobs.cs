namespace Mandel.Games;

/// <summary>What a parcel needs on the way, see <see cref="Courier.Harm"/>.</summary>
public enum Cargo : byte { Ordinary, Urgent, Living, Fragile }

/// <summary>A parcel to take from one settlement to another.</summary>
/// <param name="Name">Index into the names of its kind.</param>
/// <param name="Pay">Credits for a punctual delivery in perfect condition.</param>
/// <param name="Time">Seconds from accepting it.</param>
public readonly record struct Job(Cargo Kind, byte Name, byte From, byte To, short Pay, float Time)
{
    private static readonly (string What, int Size)[][] Goods =
    [
        [("Letters", 1), ("Rope", 1), ("Tools", 2), ("Books", 2), ("Flour", 3)],
        [("Medicine", 1), ("Ice", 2), ("A pump for the well", 3), ("Serum", 1), ("A fire engine", 3), ("Tarpaulins", 2)],
        [("Bees", 1), ("Seedlings", 2), ("Chicks", 2), ("A lost hiker", 2), ("A stranded pilot", 2)],
        [("Eggs", 1), ("Glassware", 2), ("A grandfather clock", 3)],
    ];
    private static readonly int[] Usual = [5, 3, 3, 3]; // goods of each kind that boards offer; the others belong to emergencies
    private const int SmallOrdinary = 4; // so many of the ordinary goods have a size of 2 or less
    private const double Farthest = 12000, LongHaul = 40000, Suffering = 6000; // the last one for living cargo, which has to go at home scale
    private const float HomeSpeed = 21; // of calm flight 10 m above the land, in units per second

    /// <summary>How many goods of a kind are on offer.</summary>
    public static int Names(Cargo kind) => Usual[(int)kind];

    // Names for emergencies
    public const byte Serum = 3, FireEngine = 4, Tarpaulins = 5, Hiker = 3, Pilot = 4;

    /// <param name="storm">Whether a storm is the cause.</param>
    public static byte NameForCall(bool person, bool storm, Random random) =>
        person ? storm ? Pilot : random.Next(2) == 0 ? Hiker : Pilot : storm ? Tarpaulins : random.Next(2) == 0 ? Serum : FireEngine;

    public string What => Goods[(int)Kind][Name].What;

    /// <summary>Somebody who was rescued from the wilds near the settlement.</summary>
    public bool Person => From == To;

    /// <summary>Places it takes in the hold, 1 to 3.</summary>
    public int Size => Goods[(int)Kind][Name].Size;

    /// <summary>A job with the usual pay and time for its kind, size and distance.</summary>
    public static Job Between(IReadOnlyList<Settlement> all, Cargo kind, int name, int from, int to)
    {
        double distance = all[from].Distance(all[to].View), way = distance / HomeSpeed;
        double worth = kind switch { Cargo.Urgent => 2, Cargo.Living => 1.5, Cargo.Fragile => 1.3, _ => 1 } * (0.65 + 0.35 * Goods[(int)kind][name].Size);
        return new Job(kind, (byte)name, (byte)from, (byte)to, (short)Math.Round((20 + 0.025 * Math.Min(distance, Farthest) + 0.01 * Math.Max(0, distance - Farthest)) * worth),
            (float)Math.Round(kind == Cargo.Urgent ? Math.Min(300, 30 + 0.35 * way) : Math.Min(1500, 60 + 2 * way)));
    }

    /// <summary>
    /// An offer at a settlement. In slot 0 it is always an ordinary, small one to a near settlement, which needs no energy, so that nobody is
    /// ever without work. Others go anywhere, more often to nearer places; only the one in the last slot may go really far, or need better
    /// wings than the way here.
    /// </summary>
    public static Job Random(IReadOnlyList<Settlement> all, int from, int slot, Random random)
    {
        var others = Enumerable.Range(0, all.Count).Where(i => i != from).OrderBy(i => all[from].Distance(all[i].View))
            .Where((i, k) => k < 3 || all[from].Distance(all[i].View) < (slot == Courier.Offers - 1 ? LongHaul : Farthest)).ToArray();
        if (slot != Courier.Offers - 1 && others.Where(i => Courier.AreaOf(all, i) <= Courier.AreaOf(all, from)).ToArray() is { Length: > 1 } within) others = within;
        int to = slot == 0 ? random.Next(Math.Min(3, others.Length)) : (int)(others.Length * Math.Pow(random.NextDouble(), 1.4));
        var kind = slot == 0 ? Cargo.Ordinary : (Cargo)random.Next(slot < 3 ? 1 : 0, 4);
        if (kind == Cargo.Living && all[from].Distance(all[others[to]].View) > Suffering) kind = Cargo.Fragile;
        return Between(all, kind, random.Next(slot == 0 ? SmallOrdinary : Names(kind)), from, others[to]);
    }

    public void Write(BinaryWriter w)
    {
        w.Write((byte)Kind);
        w.Write(Name);
        w.Write(From);
        w.Write(To);
        w.Write(Pay);
        w.Write(Time);
    }

    /// <param name="settlements">How many there are.</param>
    public static Job Read(BinaryReader r, int settlements)
    {
        var j = new Job((Cargo)r.ReadByte(), r.ReadByte(), r.ReadByte(), r.ReadByte(), r.ReadInt16(), r.ReadSingle());
        return (int)j.Kind < Goods.Length && j.Name < Goods[(int)j.Kind].Length && j.From < settlements && j.To < settlements
            && j.Pay >= 0 && j.Time is > 0 and < 1e5f ? j : throw new InvalidDataException("Bad job");
    }
}

/// <summary>A job on board.</summary>
public sealed class Parcel(Job job)
{
    public Job Job { get; } = job;

    /// <summary>From 1 down to <see cref="Courier.WorstCondition"/>.</summary>
    public float Condition = 1;

    /// <summary>As <see cref="Duty"/>, for an emergency.</summary>
    public const int ForCall = -2;

    /// <summary>Index of the delivery of the contract that this is, or -1 for a job from a board. The former have time until the next morning.</summary>
    public int Duty = -1;

    /// <summary>Seconds left, negative when late. Not used for the contract.</summary>
    public float Left = job.Time;

    /// <summary>What a delivery would bring now.</summary>
    public int Worth => (int)MathF.Round(Job.Pay * Condition * (Duty >= 0 ? 1 : 1 - 0.5f * Math.Clamp(-Left / Job.Time, 0, 1)));
}

/// <summary>One line on the board of a settlement. Jobs wait for some minutes, then others take their place.</summary>
public sealed class Offer
{
    public required Job Job;

    /// <summary>First tick at which it is there, and the one at which it is replaced.</summary>
    public int From, Until;
}
