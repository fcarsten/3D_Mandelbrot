namespace Mandel.Games;

/// <summary>What a parcel needs on the way, see <see cref="Courier.Harm"/>.</summary>
public enum Cargo : byte { Ordinary, Urgent, Living, Fragile }

/// <summary>A parcel to take from one settlement to another.</summary>
/// <param name="Name">Index into the names of its kind.</param>
/// <param name="Pay">Credits for a punctual delivery in perfect condition.</param>
/// <param name="Time">Seconds from accepting it.</param>
public readonly record struct Job(Cargo Kind, byte Name, byte From, byte To, short Pay, float Time)
{
    /// <summary>At each settlement.</summary>
    public const int Offers = 3;

    private static readonly string[][] Names =
    [
        ["Letters", "Tools", "Flour", "Books", "Rope"],
        ["Medicine", "A pump for the well", "Ice"],
        ["Seedlings", "Bees", "Chicks"],
        ["Glassware", "Eggs", "A grandfather clock"],
    ];
    private const float HomeSpeed = 21; // of calm flight 10 m above the land, in units per second

    public string What => Names[(int)Kind][Name];

    public static double Distance(int from, int to) => Settlement.All[from].Distance(Settlement.All[to].View);

    /// <summary>
    /// One of the offers at a settlement. They follow from the number of the round alone, so that they are the same for everybody. The first
    /// is always an ordinary one, which needs no energy, so that nobody is ever without work.
    /// </summary>
    public static Job Offer(int at, int round, int slot)
    {
        var random = new Random(HashCode(at, round));
        int others = Settlement.All.Count - 1, first = random.Next(others), twist = random.Next(3);
        int to = (at + 1 + (first + slot) % others) % Settlement.All.Count;
        var kind = slot == 0 ? Cargo.Ordinary : (Cargo)(1 + (twist + slot) % 3);
        int name = 0;
        for (int i = 0; i <= slot; i++) name = random.Next(Names[(int)kind].Length);
        double distance = Distance(at, to), way = distance / HomeSpeed;
        double worth = kind switch { Cargo.Urgent => 2, Cargo.Living => 1.5, Cargo.Fragile => 1.3, _ => 1 };
        return new Job(kind, (byte)name, (byte)at, (byte)to, (short)Math.Round((20 + 0.025 * distance) * worth),
            (float)Math.Round(kind == Cargo.Urgent ? 30 + 0.35 * way : 60 + 2 * way));
    }

    private static int HashCode(int at, int round) => unchecked(at * 7919 + round * 104729 + 17); // System.HashCode differs in each run

    public void Write(BinaryWriter w)
    {
        w.Write((byte)Kind);
        w.Write(Name);
        w.Write(From);
        w.Write(To);
        w.Write(Pay);
        w.Write(Time);
    }

    public static Job Read(BinaryReader r)
    {
        var j = new Job((Cargo)r.ReadByte(), r.ReadByte(), r.ReadByte(), r.ReadByte(), r.ReadInt16(), r.ReadSingle());
        return (int)j.Kind < Names.Length && j.Name < Names[(int)j.Kind].Length && j.From < Settlement.All.Count && j.To < Settlement.All.Count
            && j.Pay >= 0 && j.Time is > 0 and < 1e5f ? j : throw new InvalidDataException("Bad job");
    }
}
