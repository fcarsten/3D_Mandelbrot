using System.Numerics;
using Mandel.Engine;

namespace Mandel.Games;

public sealed record TankEmpty(int Player) : WorldEvent(Player);
public sealed record TankFull(int Player) : WorldEvent(Player);
public sealed record Visited(int Player, int Settlement) : WorldEvent(Player);
public sealed record Accepted(int Player, Job Job) : WorldEvent(Player);

/// <param name="Pay">What the player got, before paying back debts.</param>
public sealed record Delivered(int Player, Job Job, int Pay, bool Late) : WorldEvent(Player);
public sealed record Rescued(int Player) : WorldEvent(Player);

/// <summary>Where a player is, by scale.</summary>
public enum Zone { Home, Travel, Dive }

/// <summary>Why zooming does not start at home scale.</summary>
public enum Hold { None, Release, Standing, NoEnergy, Settlement }

/// <summary>State of one player in <see cref="Courier"/>.</summary>
public sealed class Carrier
{
    public float Energy = Courier.Tank;

    /// <summary>Settlement where the player landed last.</summary>
    public int Base;

    /// <summary>Whether the player stands on the pad of <see cref="Base"/>, where there are jobs and energy.</summary>
    public bool OnPad;

    /// <summary>Selected offer while standing on a pad.</summary>
    public byte Choice;

    public float Credits = Courier.FirstCredits, Debt;

    /// <summary>The parcel on board, its state from 1 down to <see cref="Courier.WorstCondition"/>, and the seconds left, negative when late.</summary>
    public Job? Job;
    public float Condition = 1, Left;

    /// <summary>Seconds in which pressing Action again calls the rescue.</summary>
    public float Asking;

    /// <summary>False from arriving at home scale until the zoom is released, so that nobody slips from travel into a dive.</summary>
    public bool Ready = true;
}

/// <summary>
/// The player works as a courier between settlements. These exist at one scale, home. Zooming out is fast travel,
/// zooming in a dive; both use energy from the same tank. Flying at home scale is free, so that nobody can be stranded.
/// Standing on a pad, Next and Previous choose a job and Action takes it; elsewhere, Action pressed twice calls the rescue.
/// See docs/COURIER-PROTOTYPE.md.
/// </summary>
public sealed class Courier : GameMode
{
    public const double HomeWidth = 1e-2;
    public const float Tank = 100;
    public const float PadRadius = 15;        // within which a landing counts
    public const float NoDiving = 150;        // around settlements
    public const float NoTravel = 50;         // around settlements, a little more than where home scale is enforced
    public const float HighestFlight = 30;    // above the land. Speed grows with height, which would be free fast travel
    public const float LeastEnergy = 5;       // to start zooming
    private const double Farthest = HomeWidth * 10, Deepest = HomeWidth / 50;
    private const float TravelCost = 1, DiveCost = 0.3f; // per second and doubling of the scale
    private const float BoostCost = 1, Filling = 25;     // per second

    public const float FirstCredits = 20, EnergyPrice = 0.2f, RescuePrice = 40, MostDebt = 100;
    public const float WorstCondition = 0.2f;
    public const float FragileSpeed = 25;     // above which fragile cargo suffers
    private const float TimeToConfirm = 5;

    private readonly SortedDictionary<int, Carrier> _carriers = [];
    private readonly int[] _rounds = new int[Settlement.All.Count]; // decides about the offers of each settlement

    /// <summary>The offers of a settlement.</summary>
    public Job Offer(int settlement, int slot) => Job.Offer(settlement, _rounds[settlement], slot);

    public override string Id => "courier";

    public Carrier? Find(int player) => _carriers.GetValueOrDefault(player);

    public static Zone ZoneOf(in DroneState s) => s.View.Width > HomeWidth ? Zone.Travel : s.View.Width < HomeWidth ? Zone.Dive : Zone.Home;

    /// <summary>Energy per second at a scale.</summary>
    public static float Cost(double width)
    {
        float doublings = (float)Math.Log2(width / HomeWidth);
        return doublings > 0 ? TravelCost * doublings : -DiveCost * doublings;
    }

    /// <summary>The nearest settlement and its distance in units at home scale.</summary>
    public static (int Index, double Distance) Nearest(in DroneState s)
    {
        var (best, distance) = (0, double.MaxValue);
        for (int i = 0; i < Settlement.All.Count; i++)
            if (Settlement.All[i].Distance(s.View) is var d && d < distance) (best, distance) = (i, d);
        return (best, distance);
    }

    public override void Joined(World world, Player player)
    {
        _carriers[player.Id] = new Carrier();
        world.Place(player, Settlement.All[0].OnPad(Settlement.All[1]));
    }

    public override void Left(World world, Player player) => _carriers.Remove(player.Id);

    /// <summary>What keeps a player at home scale.</summary>
    public Hold HoldOf(Player player, bool inwards)
    {
        if (Find(player.Id) is not { } c) return Hold.None;
        return !c.Ready ? Hold.Release
            : player.State.Phase != FlightPhase.Flying ? Hold.Standing
            : c.Energy < LeastEnergy ? Hold.NoEnergy
            : Nearest(player.State).Distance < (inwards ? NoDiving : NoTravel) ? Hold.Settlement : Hold.None;
    }

    public override ZoomRange ZoomRange(World world, Player player)
    {
        var zone = ZoneOf(player.State);
        bool home = zone == Zone.Home;
        return new ZoomRange(
            zone == Zone.Dive || home && HoldOf(player, true) == Hold.None ? Deepest : HomeWidth,
            zone == Zone.Travel || home && HoldOf(player, false) == Hold.None ? Farthest : HomeWidth, Open: HomeWidth);
    }

    public override PilotInput Steer(World world, Player player, PilotInput input)
    {
        if (Find(player.Id) is not { } c) return input;
        var s = player.State;
        if (c.Energy <= 0) // back to home scale
            input = input with { Buttons = input.Buttons & ~Buttons.Boost, Zoom = ZoneOf(s) switch { Zone.Travel => 1, Zone.Dive => -1, _ => input.Zoom } };
        input = NearSettlement(s, input);
        return input with { Climb = Math.Min(input.Climb, Math.Max(-1, (HighestFlight - s.Chosen) / 3)) };
    }

    /// <summary>
    /// Brings everyone who approaches a settlement to home scale, gradually. Zoomed out, a player never sees it closer than its own radius:
    /// the scale shrinks with the distance, and may grow with it again when leaving. Who is too fast for that is slowed down.
    /// </summary>
    private static PilotInput NearSettlement(in DroneState s, PilotInput input)
    {
        const float firm = 8, leaveDive = -0.6f;
        const float pace = 0.65f, drag = 0.9f; // share of the distance per second that zooming can keep up with; how quickly any craft slows down
        var (index, distance) = Nearest(s);
        switch (ZoneOf(s))
        {
            case Zone.Travel:
                float excess = (float)(s.View.Width / HomeWidth * Settlement.Radius / Math.Max(distance, 1)); // 1 at the largest scale allowed here
                float speed = MathF.Sqrt(s.Velocity.X * s.Velocity.X + s.Velocity.Z * s.Velocity.Z), slow = 1;
                var way = s.View.OffsetTo(Settlement.All[index].Pad);
                float fastest = pace * Math.Min((float)way.Magnitude, Settlement.Radius);
                if (speed > fastest && way.Real * s.Velocity.X + way.Imaginary * s.Velocity.Z > 0)
                {
                    float room = (float)way.Magnitude - Settlement.Radius, needed = (speed - fastest) / drag;
                    slow = Math.Clamp(fastest / speed + (room - needed) / 10, 0, 1);
                }
                return input with { Zoom = Math.Clamp(Math.Max(input.Zoom, firm * MathF.Log(excess)), -1, 1), Forward = input.Forward * slow, Right = input.Right * slow };
            case Zone.Dive when distance < NoDiving:
                return input with { Zoom = Math.Min(input.Zoom, leaveDive) };
            default:
                return input;
        }
    }

    public override void Step(World world)
    {
        foreach (var p in world.Players)
        {
            var c = _carriers[p.Id];
            var zone = ZoneOf(p.State);
            if (zone != Zone.Home) c.Ready = false;
            else if (Math.Abs(p.Input.Zoom) < 0.1f && Math.Abs(p.State.ZoomSpeed) < 0.005f) c.Ready = true;
            Burn(world, p, c, zone);
            Carry(p, c);
            var (near, distance) = Nearest(p.State);
            if (zone != Zone.Home || p.State.Phase != FlightPhase.Landed || distance > PadRadius)
            {
                c.OnPad = false;
                CallRescue(world, p, c);
                continue;
            }
            if (!c.OnPad) Arrive(world, p, c, near);
            if (c.Job == null) Choose(world, p, c);
            Fill(world, p, c);
        }
    }

    private static void Burn(World world, Player p, Carrier c, Zone zone)
    {
        if (c.Energy <= 0) return;
        float cost = zone == Zone.Home ? 0 : Cost(p.State.View.Width);
        if (p.Pressed(Buttons.Boost) && Math.Abs(p.Input.Forward) + Math.Abs(p.Input.Right) > 0.1f) cost += BoostCost;
        c.Energy = Math.Max(0, c.Energy - cost * World.TickSeconds);
        if (c.Energy == 0) world.Raise(new TankEmpty(p.Id));
    }

    /// <summary>How fast the cargo of a player loses its condition, per second. Each kind asks for another way of flying.</summary>
    public static float Harm(Cargo kind, in DroneState s) => kind switch
    {
        Cargo.Living when ZoneOf(s) == Zone.Travel => 0.03f * (float)Math.Log2(s.View.Width / HomeWidth),
        Cargo.Fragile => 0.004f * Math.Max(0, new Vector2(s.Velocity.X, s.Velocity.Z).Length() - FragileSpeed),
        _ => 0,
    };

    /// <summary>What a delivery would bring now.</summary>
    public static int Worth(Carrier c)
    {
        if (c.Job is not { } job) return 0;
        float punctual = 1 - 0.5f * Math.Clamp(-c.Left / job.Time, 0, 1);
        return (int)MathF.Round(job.Pay * c.Condition * punctual);
    }

    private static void Carry(Player p, Carrier c)
    {
        if (c.Job is not { } job) return;
        c.Left = Math.Max(c.Left - World.TickSeconds, -job.Time);
        float harm = Harm(job.Kind, p.State) * World.TickSeconds;
        if (job.Kind == Cargo.Fragile) harm += Math.Min(0.3f, 0.01f * p.Impact);
        c.Condition = Math.Max(WorstCondition, c.Condition - harm);
    }

    private static void Arrive(World world, Player p, Carrier c, int settlement)
    {
        (c.OnPad, c.Base, c.Choice, c.Asking) = (true, settlement, 0, 0);
        world.Raise(new Visited(p.Id, settlement));
        if (c.Job is not { } job || job.To != settlement) return;
        int pay = Worth(c);
        float back = Math.Min(c.Debt, pay / 2f);
        c.Debt -= back;
        c.Credits += pay - back;
        c.Job = null;
        world.Raise(new Delivered(p.Id, job, pay, c.Left < 0));
    }

    private void Choose(World world, Player p, Carrier c)
    {
        int step = (p.Pressed(Buttons.Next) ? 1 : 0) - (p.Pressed(Buttons.Previous) ? 1 : 0);
        c.Choice = (byte)((c.Choice + step + Job.Offers) % Job.Offers);
        if (!p.Pressed(Buttons.Action)) return;
        var job = Offer(c.Base, c.Choice);
        (c.Job, c.Condition, c.Left) = (job, 1, job.Time);
        _rounds[c.Base]++;
        world.Raise(new Accepted(p.Id, job));
    }

    private static void Fill(World world, Player p, Carrier c)
    {
        float amount = Math.Min(Math.Min(Tank - c.Energy, Filling * World.TickSeconds), c.Credits / EnergyPrice);
        if (amount <= 0) return;
        c.Credits = Math.Max(0, c.Credits - amount * EnergyPrice);
        c.Energy = Math.Min(Tank, c.Energy + amount);
        if (c.Energy == Tank) world.Raise(new TankFull(p.Id));
    }

    /// <summary>Back to the last settlement with a full tank, but the parcel counts as very late. What the player cannot pay becomes debt.</summary>
    private static void CallRescue(World world, Player p, Carrier c)
    {
        c.Asking = Math.Max(0, c.Asking - World.TickSeconds);
        if (!p.Pressed(Buttons.Action)) return;
        if (c.Asking == 0)
        {
            c.Asking = TimeToConfirm;
            return;
        }
        float paid = Math.Min(c.Credits, RescuePrice);
        c.Credits -= paid;
        c.Debt = Math.Min(MostDebt, c.Debt + RescuePrice - paid);
        (c.Energy, c.Asking, c.Ready) = (Tank, 0, true);
        if (c.Job is { } job) c.Left = -job.Time;
        world.Place(p, Settlement.All[c.Base].OnPad(Settlement.All[c.Job?.To ?? (c.Base + 1) % Settlement.All.Count]));
        world.Raise(new Rescued(p.Id));
    }

    public override void Write(BinaryWriter w)
    {
        foreach (int round in _rounds) w.Write(round);
        w.Write(_carriers.Count);
        foreach (var (id, c) in _carriers)
        {
            w.Write(id);
            w.Write(c.Energy);
            w.Write(c.Base);
            w.Write(c.Ready);
            w.Write(c.OnPad);
            w.Write(c.Choice);
            foreach (float v in (ReadOnlySpan<float>)[c.Credits, c.Debt, c.Condition, c.Left, c.Asking]) w.Write(v);
            w.Write(c.Job != null);
            c.Job?.Write(w);
        }
    }

    public override void Read(BinaryReader r)
    {
        var rounds = new int[_rounds.Length];
        for (int i = 0; i < rounds.Length; i++) rounds[i] = r.ReadInt32();
        int count = r.ReadInt32();
        if (count is < 0 or > 1000) throw new InvalidDataException("Bad count");
        var carriers = new SortedDictionary<int, Carrier>();
        for (int i = 0; i < count; i++)
        {
            int id = r.ReadInt32();
            var c = new Carrier
            {
                Energy = Number(0, Tank), Base = r.ReadInt32(), Ready = r.ReadBoolean(), OnPad = r.ReadBoolean(), Choice = r.ReadByte(),
                Credits = Number(0, 1e9f), Debt = Number(0, MostDebt), Condition = Number(WorstCondition, 1), Left = Number(-1e5f, 1e5f), Asking = Number(0, TimeToConfirm),
                Job = r.ReadBoolean() ? Job.Read(r) : null,
            };
            if (c.Base < 0 || c.Base >= Settlement.All.Count || c.Choice >= Job.Offers) throw new InvalidDataException("Bad settlement or choice");
            carriers[id] = c;
        }
        rounds.CopyTo(_rounds, 0);
        _carriers.Clear();
        foreach (var (id, c) in carriers) _carriers[id] = c;

        float Number(float least, float most) => r.ReadSingle() is var v && v >= least && v <= most ? v : throw new InvalidDataException("Bad number");
    }
}
