using System.Numerics;
using Mandel.Core;
using Mandel.Engine;

namespace Mandel.Games;

public sealed record TankEmpty(int Player) : WorldEvent(Player);
public sealed record TankFull(int Player) : WorldEvent(Player);
public sealed record Visited(int Player, int Settlement) : WorldEvent(Player);
public sealed record Accepted(int Player, Job Job) : WorldEvent(Player);

/// <param name="Pay">What the player got, before paying back debts.</param>
public sealed record Delivered(int Player, Job Job, int Pay, bool Late) : WorldEvent(Player);
/// <summary>The chosen parcel does not fit into the hold.</summary>
public sealed record NoRoom(int Player) : WorldEvent(Player);
/// <summary>A storm has pressed the player into the ground.</summary>
public sealed record Crashed(int Player) : WorldEvent(Player);
public sealed record Rescued(int Player) : WorldEvent(Player);
/// <summary>The chosen job leads to an area that the wings cannot reach yet.</summary>
public sealed record TooFar(int Player) : WorldEvent(Player);
public sealed record NoMoney(int Player) : WorldEvent(Player);
public sealed record NewWings(int Player, int Level) : WorldEvent(Player);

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

    /// <summary>Decides how far the player can zoom out, and which areas they can work in. See <see cref="Courier.Reach"/>.</summary>
    public byte Wings;

    /// <summary>From 1 down to 0, where the craft breaks. Suffers from hitting the ground in a storm, and is repaired on every pad.</summary>
    public float Hull = 1;

    /// <summary>After a crash: the craft lies where it fell, until the rescue comes.</summary>
    public bool Broken;

    public readonly List<Parcel> Parcels = [];

    /// <summary>Chosen for today; None until then.</summary>
    public Plan Plan = Plan.None;

    /// <summary>Deliveries of the chosen list.</summary>
    public readonly List<Duty> Duties = [];

    /// <summary>To choose from, as long as nothing is chosen.</summary>
    public readonly Duty[][] Lists = [[], [], []];

    /// <summary>With the franchise, 0 to 100. Decides how well it pays.</summary>
    public float Reputation = Courier.FirstReputation;

    /// <summary>With each settlement, see <see cref="Courier.StandingOf"/>.</summary>
    public readonly List<byte> Standing = [];

    /// <summary>The emergency that the player is asked to help with, or helps with.</summary>
    public Call? Call;

    /// <summary>Seconds until the radio may call.</summary>
    public float Quiet = Courier.FirstQuiet;

    /// <summary>Waits for the next morning.</summary>
    public bool Resting;

    /// <summary>Paid today for a complete list.</summary>
    public int Bonus;

    /// <summary>Of the day before.</summary>
    public DayReport Report;

    /// <summary>Places taken in the hold, of <see cref="Courier.HoldSize"/>.</summary>
    public int Load => Parcels.Sum(p => p.Job.Size);

    /// <summary>Seconds in which pressing Action again calls the rescue, or on a pad, rests although deliveries are missing, or leaves parcels behind for an emergency.</summary>
    public float Asking;

    /// <summary>False from arriving at home scale until the zoom is released, so that nobody slips from travel into a dive.</summary>
    public bool Ready = true;
}

/// <summary>
/// The player works as a courier between settlements. These exist at one scale, home. Zooming out is fast travel,
/// zooming in a dive; both use energy from the same tank. Flying at home scale is free, so that nobody can be stranded.
/// Standing on a pad, Next and Previous choose a job and Action takes it; elsewhere, Action pressed twice calls the rescue, after a crash once.
/// See docs/COURIER-PROTOTYPE.md.
/// </summary>
/// <param name="seed">Decides where settlements are, and which jobs they offer.</param>
/// <param name="settlements">How many there are at the start.</param>
public sealed partial class Courier(int seed = 1, int settlements = 16) : GameMode
{
    public const double HomeWidth = 1e-3;
    public const float Tank = 100;
    public const float PadRadius = 15;        // within which a landing counts
    public const float NoDiving = 150;        // around settlements
    public const float DomeHeight = 18;       // in units of the player's own scale, as is its radius when zoomed out, Settlement.Radius
    public const float HighestFlight = 30;    // above the land. Speed grows with height, which would be free fast travel
    public const float LeastEnergy = 5;       // to start zooming
    private const double Deepest = HomeWidth / 50;
    private const float TravelCost = 2;       // per second at the largest scale that the wings allow, so a full tank lasts for 50 s with any
    private const float DiveCost = 0.3f;      // per second and doubling of the scale

    /// <summary>For each kind of wings: how many times a player can zoom out, size of the area in which they get jobs, in units around the first settlement,
    /// price, and how much of a storm they feel.</summary>
    public static readonly (double Zoom, double Area, int Price, float Storm)[] Reach = [(4, 6500, 0, 1), (12, 17000, 600, 0.6f), (40, 1e9, 2000, 0.45f)];
    private const float BoostCost = 1, Filling = 25;     // per second

    public const float FirstCredits = 20, EnergyPrice = 0.2f, RescuePrice = 40, RepairPrice = 30, MostDebt = 100;
    public const float WorstCondition = 0.2f;
    public const float FragileSpeed = 25;     // above which fragile cargo suffers
    public const int HoldSize = 4;               // places for parcels
    public const int Offers = 4;              // at each settlement
    public const float WindSpeed = 13;       // of a full stream, in units per second of the player's scale. Calm flight is about 21
    private const float StormCost = 3;        // share on top of the usual cost, with the first wings
    private const float GustSpeed = 30, DownSpeed = 70; // in a storm, with the first wings
    private const float ContactHeight = 0.4f; // above the least height of the craft
    private const float HullLoss = 0.6f;      // per second of contact in the middle of a storm of level 4, with the first wings
    private const float StormHarm = 0.03f;    // to fragile cargo, per second
    private const float TimeToConfirm = 5;
    private const int MostSettlements = 250, MostCarriers = 1000;

    private readonly SortedDictionary<int, Carrier> _carriers = [];
    private readonly SortedDictionary<Guid, (Carrier Carrier, int Day)> _absent = []; // those who have left, and on which day
    private readonly List<Settlement> _settlements = [];
    private readonly List<Offer[]> _offers = []; // of each settlement
    private Random _random = new(seed);
    private int _seed = seed;
    private Weather? _weather;
    private Rules _rules = Rules.Default; // of the world, as of the latest tick
    private int _now; // ticks since the start of the game, with those skipped by resting

    public IReadOnlyList<Settlement> Settlements => _settlements;

    /// <summary>Storms and winds, as of the latest tick.</summary>
    public Weather Weather => _weather ??= new Weather(_seed, _settlements);

    /// <summary>A place in units at home scale, as used by <see cref="Weather"/>.</summary>
    public static Complex PlaceOf(BigComplex point) => point.ToComplex() / Settlement.Unit;

    /// <summary>How much the weather is felt at a scale: not at home, fully from 5 times out.</summary>
    public static float Exposure(double width) => Math.Clamp((float)Math.Log(width / HomeWidth, 5), 0, 1);

    /// <summary>How hard a storm shakes someone who flies with the scale and height of a player at a place: 0 to <see cref="Storm.Force"/>. Weak storms
    /// hang above those at home scale, and every storm ends at some height.</summary>
    private static float Felt(in Storm storm, Complex place, in DroneState s)
    {
        float height = s.Chosen * (float)(s.View.Width / HomeWidth);
        float depth = Storm.Smooth(4 * (1 - height / storm.Top)) * (storm.ToTheGround ? 1 : Exposure(s.View.Width));
        return depth > 0 ? storm.At(place) * storm.Force * depth : 0;
    }

    /// <summary>The storm that shakes a player most, and how hard. Nobody feels one who stands on the ground, or is in the dome of a settlement.</summary>
    public (Storm Storm, float Force)? StormOf(in DroneState s)
    {
        if (s.Phase != FlightPhase.Flying) return null;
        var here = PlaceOf(s.View.Point);
        (Storm, float)? worst = null;
        float most = 0;
        foreach (var storm in Weather.Storms) if (Felt(storm, here, s) is var f && f > most) (most, worst) = (f, (storm, f));
        return worst != null && InDome(s) ? null : worst;
    }

    /// <summary>Whether a player is at home scale in the dome of a settlement, which keeps storms out.</summary>
    public bool InDome(in DroneState s) => ZoneOf(s) == Zone.Home && s.Chosen < DomeHeight && Nearest(s).Distance < DomeRadius(s.Chosen);

    public float StormAt(in DroneState s) => StormOf(s)?.Force ?? 0;

    /// <summary>The strongest storm over a place, whether it is felt there or not.</summary>
    public Storm? StormOver(Complex place)
    {
        Storm? worst = null;
        foreach (var s in Weather.Storms) if (s.At(place) > 0.1f && s.Level > (worst?.Level ?? 0)) worst = s;
        return worst;
    }

    /// <summary>Whether these wings carry a player over the top of a storm.</summary>
    public static bool ClearsTop(in Storm storm, int wings) => HighestFlight * Reach[wings].Zoom >= storm.Top;

    /// <summary>Radius at a height of the dome around each settlement, in units of the player's own scale; 0 above it.</summary>
    public static float DomeRadius(float height) => Settlement.Radius * MathF.Sqrt(Math.Max(0, 1 - height * height / (DomeHeight * DomeHeight)));

    /// <summary>Height above the pad of a settlement, or above the land below the player if that is less.</summary>
    private float HeightOver(Player p, int settlement)
    {
        var s = p.State;
        var o = s.View.OffsetTo(_settlements[settlement].Pad);
        if (p.Ground is not { } ground || o.Magnitude > 2 * Settlement.Radius || !ground.Covers(s.View) || float.IsNaN(s.Y)) return s.Chosen;
        return Math.Clamp(s.Y - _rules.Surface(ground.Height(s.View, (float)o.Real, (float)o.Imaginary)), 0, s.Chosen);
    }

    /// <summary>How much of a storm a player feels, 0 to 1. Better wings take away a part.</summary>
    public float Shaken(in DroneState s, Carrier c) => StormAt(s) * Reach[c.Wings].Storm;

    /// <summary>The storm that a player who flies on like this, or stays, will be in first, and in how many seconds. Null if there is none within this time.</summary>
    public (Storm Storm, float Time)? StormAhead(in DroneState s, float within)
    {
        Complex here = PlaceOf(s.View.Point), way = new Complex(s.Velocity.X, s.Velocity.Z) * (s.View.Width / HomeWidth);
        for (float t = 0; t <= within; t += 0.25f)
            foreach (var storm in Weather.Storms)
                if (Felt(storm, here + (way - storm.Drift) * t, s) > 0.1f * storm.Force) return (storm, t);
        return null;
    }

    /// <summary>Steady wind in units per second of the player's own scale: x, and z.</summary>
    public Vector2 WindAt(in DroneState s)
    {
        if (s.Phase != FlightPhase.Flying) return Vector2.Zero;
        var here = PlaceOf(s.View.Point);
        var w = ZoneOf(s) == Zone.Travel ? Weather.WindAt(here) * WindSpeed * Exposure(s.View.Width) : 0;
        // Storms turn around their middle.
        if (StormOf(s) is { } felt && here - felt.Storm.Middle is { Magnitude: > 1 } o) w += o / o.Magnitude * Complex.ImaginaryOne * (0.6 * WindSpeed * felt.Force);
        return new Vector2((float)w.Real, (float)w.Imaginary);
    }

    public override Vector3 Wind(World world, Player player)
    {
        if (Find(player.Id) is not { Broken: false } c) return Vector3.Zero;
        var wind = WindAt(player.State);
        float shaken = Shaken(player.State, c);
        var gust = Weather.Gust * new Vector3(GustSpeed * shaken, DownSpeed * shaken * shaken, GustSpeed * shaken); // gentle at the rim
        // Near the ground the air is slower, so that landing is possible in weak storms, and with luck in others.
        float low = shaken > 0 ? Math.Clamp((player.State.Chosen - player.State.Craft.Clearance) / 6, 0.2f, 1) : 1;
        return new Vector3(wind.X, 0, wind.Y) * low + gust * new Vector3(low, 1, low);
    }

    /// <summary>The least wings with which a player gets jobs to or from a settlement.</summary>
    public int AreaOf(int settlement) => AreaOf(_settlements, settlement);

    public static int AreaOf(IReadOnlyList<Settlement> all, int settlement)
    {
        double way = all[settlement].Distance(all[0].View);
        return Array.FindIndex(Reach, r => way < r.Area);
    }

    /// <summary>A job waiting at a settlement, or null if that line of the board has none now.</summary>
    public Job? Offer(int settlement, int slot) =>
        slot < Offers && _offers[settlement][slot] is var o && o.From <= _now ? o.Job : null;

    public override string Id => "courier";

    public Carrier? Find(int player) => _carriers.GetValueOrDefault(player);

    public static Zone ZoneOf(in DroneState s) => s.View.Width > HomeWidth ? Zone.Travel : s.View.Width < HomeWidth ? Zone.Dive : Zone.Home;

    /// <summary>Energy per second at a scale.</summary>
    public static float Cost(double width, int wings)
    {
        float doublings = (float)Math.Log2(width / HomeWidth);
        return doublings > 0 ? TravelCost * doublings / (float)Math.Log2(Reach[wings].Zoom) : -DiveCost * doublings;
    }

    /// <summary>The nearest settlement and its distance in units at home scale.</summary>
    public (int Index, double Distance) Nearest(in DroneState s)
    {
        var (best, distance) = (0, double.MaxValue);
        for (int i = 0; i < _settlements.Count; i++)
            if (_settlements[i].Distance(s.View) is var d && d < distance) (best, distance) = (i, d);
        return (best, distance);
    }

    public override void Joined(World world, Player player)
    {
        if (_settlements.Count == 0) foreach (var s in new SettlementFinder(world.Rules, _seed).World(settlements)) _settlements.Add(s);
        while (_offers.Count < _settlements.Count)
        {
            int at = _offers.Count;
            _offers.Add([.. Enumerable.Range(0, Offers).Select(slot => NewOffer(at, slot, 0))]);
        }
        bool back = _absent.Remove(player.Key, out var old);
        var c = _carriers[player.Id] = back ? old.Carrier : new Carrier();
        if (!back) Morning(c, player.Id);
        else if (old.Day != Day) Lapse(c, player.Id);
        (c.OnPad, c.Ready, c.Resting, c.Asking) = (false, true, false, 0);
        PlaceAtBase(world, player, c);
    }

    /// <summary>On the pad where the player was last.</summary>
    private void PlaceAtBase(World world, Player player, Carrier c) =>
        world.Place(player, _settlements[c.Base].OnPad(_settlements[c.Parcels.Count > 0 ? c.Parcels[0].Job.To : (c.Base + 1) % _settlements.Count]));

    /// <summary>Time stands still for who has left, except for the day, see <see cref="Lapse"/>.</summary>
    public override void Left(World world, Player player)
    {
        if (_carriers.Remove(player.Id, out var c) && player.Key != default) _absent[player.Key] = (c, Day);
    }

    public override bool Remembers(Guid key) => _absent.ContainsKey(key);

    private Offer NewOffer(int at, int slot, int from) =>
        new() { Job = Job.Random(_settlements, at, slot, _random), From = from, Until = from + _random.Next(180, 480) * World.TicksPerSecond };

    /// <summary>Replaces old offers, but not before the eyes of someone who reads them.</summary>
    /// <param name="all">Also those that someone reads.</param>
    private void RenewOffers(bool all = false)
    {
        for (int i = 0; i < _offers.Count; i++)
        {
            var board = _offers[i];
            if (!board.Any(o => o.Until <= _now) || !all && _carriers.Values.Any(c => c.OnPad && c.Base == i)) continue;
            for (int k = 0; k < board.Length; k++) if (board[k].Until <= _now) board[k] = NewOffer(i, k, _now);
        }
    }

    public override string Summary(Player player) =>
        Find(player.Id) is { } c ? $"Day {Day + 1}, {_settlements[c.Base].Name}, {c.Credits:0} credits" : "";

    /// <summary>What keeps a player at home scale.</summary>
    public Hold HoldOf(Player player, bool inwards)
    {
        if (Find(player.Id) is not { } c) return Hold.None;
        return !c.Ready ? Hold.Release
            : player.State.Phase != FlightPhase.Flying ? Hold.Standing
            : c.Energy < LeastEnergy ? Hold.NoEnergy
            : Nearest(player.State) is var (index, distance) && distance < (inwards ? NoDiving : DomeRadius(HeightOver(player, index)) * 1.1f) ? Hold.Settlement : Hold.None;
    }

    public override ZoomRange ZoomRange(World world, Player player)
    {
        var zone = ZoneOf(player.State);
        bool home = zone == Zone.Home;
        return new ZoomRange(
            zone == Zone.Dive || home && HoldOf(player, true) == Hold.None ? Deepest : HomeWidth,
            zone == Zone.Travel || home && HoldOf(player, false) == Hold.None ? HomeWidth * Reach[Find(player.Id)?.Wings ?? 0].Zoom : HomeWidth, Open: HomeWidth);
    }

    public override PilotInput Steer(World world, Player player, PilotInput input)
    {
        if (Find(player.Id) is not { } c) return input;
        var s = player.State;
        if (c.Broken) return new PilotInput(0, 0, -1, ZoneOf(s) == Zone.Travel ? 1 : 0, input.Heading, input.Pitch, input.Style);
        if (Shaken(s, c) is > 0.1f and var shaken) // holding on is all one can do
            input = input with { Buttons = input.Buttons & ~Buttons.Boost, Zoom = input.Zoom * (1 - 0.6f * shaken) };
        if (c.Energy <= 0) // back to home scale
            input = input with { Buttons = input.Buttons & ~Buttons.Boost, Zoom = ZoneOf(s) switch { Zone.Travel => 1, Zone.Dive => -1, _ => input.Zoom } };
        input = NearSettlement(player, input);
        return input with { Climb = Math.Min(input.Climb, Math.Max(-1, (HighestFlight - s.Chosen) / 3)) };
    }

    /// <summary>
    /// Brings everyone who approaches a settlement to home scale, gradually. Zoomed out, a player never sees it closer than its own radius:
    /// the scale shrinks with the distance, and may grow with it again when leaving. Who is too fast for that is slowed down.
    /// This happens inside a dome, which has the same size for a player at any scale from home outwards. Who flies above it passes over the settlement.
    /// </summary>
    private PilotInput NearSettlement(Player player, PilotInput input)
    {
        var s = player.State;
        const float firm = 8, leaveDive = -0.6f;
        const float pace = 0.65f, drag = 0.9f; // share of the distance per second that zooming can keep up with; how quickly any craft slows down
        var (index, distance) = Nearest(s);
        switch (ZoneOf(s))
        {
            case Zone.Travel:
                float radius = DomeRadius(HeightOver(player, index));
                if (radius <= 0) return input;
                float excess = (float)(s.View.Width / HomeWidth * radius / Math.Max(distance, 1)); // 1 at the largest scale allowed here
                float speed = MathF.Sqrt(s.Velocity.X * s.Velocity.X + s.Velocity.Z * s.Velocity.Z), slow = 1;
                var way = s.View.OffsetTo(_settlements[index].Pad);
                float fastest = pace * Math.Min((float)way.Magnitude, Settlement.Radius);
                if (speed > fastest && way.Real * s.Velocity.X + way.Imaginary * s.Velocity.Z > 0)
                {
                    float room = (float)way.Magnitude - Settlement.Radius, needed = (speed - fastest) / drag;
                    slow = Math.Clamp(fastest / speed + (room - needed) / 10, 0, 1);
                }
                // Who comes from above waits at that height until the scale has followed.
                return input with { Zoom = Math.Clamp(Math.Max(input.Zoom, firm * MathF.Log(excess)), -1, 1), Forward = input.Forward * slow, Right = input.Right * slow,
                    Climb = Math.Max(input.Climb, Math.Clamp(5 * (excess - 1) - 1, -1, 0)) };
            case Zone.Dive when distance < NoDiving:
                return input with { Zoom = Math.Min(input.Zoom, leaveDive) };
            default:
                return input;
        }
    }

    public override void Advance(World world)
    {
        _now = world.Tick + _slept;
        _rules = world.Rules;
        Weather.Update(_now);
    }

    public override void Step(World world)
    {
        PassDays(world);
        RenewOffers();
        foreach (var p in world.Players)
        {
            var c = _carriers[p.Id];
            var zone = ZoneOf(p.State);
            if (zone != Zone.Home) c.Ready = false;
            else if (Math.Abs(p.Input.Zoom) < 0.1f && Math.Abs(p.State.ZoomSpeed) < 0.005f) c.Ready = true;
            Burn(world, p, c, zone);
            Carry(p, c);
            Crash(world, p, c);
            Radio(world, p, c);
            if (!c.OnPad || p.State.Phase != FlightPhase.Landed) c.Resting = false;
            if (c.Broken)
            {
                CallRescue(world, p, c);
                continue;
            }
            var (near, distance) = Nearest(p.State);
            if (zone != Zone.Home || p.State.Phase != FlightPhase.Landed || distance > PadRadius)
            {
                if (c.OnPad) (c.OnPad, c.Asking) = (false, 0);
                if (AtPerson(p.State, c))
                {
                    c.Asking = Math.Max(0, c.Asking - World.TickSeconds);
                    Board(world, p, c);
                    continue;
                }
                CallRescue(world, p, c);
                continue;
            }
            if (!c.OnPad) Arrive(world, p, c, near);
            Choose(world, p, c);
            Fill(world, p, c);
        }
    }

    /// <summary>Whoever is pressed to the ground by a storm for too long crashes.</summary>
    private void Crash(World world, Player p, Carrier c)
    {
        if (p.State.Phase != FlightPhase.Flying || Shaken(p.State, c) is var shaken && shaken < 0.05f || p.State.Chosen > p.State.Craft.Clearance + ContactHeight) return;
        float before = c.Hull;
        c.Hull = Math.Max(0, c.Hull - HullLoss * shaken * shaken * World.TickSeconds);
        if (before == 1 || (int)(before * 5) != (int)(c.Hull * 5)) world.Raise(new Bumped(p.Id, 12)); // felt as a series of hits
        if (c.Hull > 0) return;
        (c.Broken, c.Asking, c.OnPad) = (true, 0, false);
        foreach (var parcel in c.Parcels)
            parcel.Condition = Math.Max(WorstCondition, parcel.Condition - (parcel.Job.Kind == Cargo.Fragile ? 0.6f : 0.2f));
        world.Raise(new Crashed(p.Id));
        world.Raise(new Bumped(p.Id, 30));
    }

    private void Burn(World world, Player p, Carrier c, Zone zone)
    {
        if (c.Energy <= 0) return;
        float cost = CostOf(p.State, c);
        if (p.Pressed(Buttons.Boost) && Math.Abs(p.Input.Forward) + Math.Abs(p.Input.Right) > 0.1f) cost += BoostCost;
        c.Energy = Math.Max(0, c.Energy - cost * World.TickSeconds);
        if (c.Energy == 0) world.Raise(new TankEmpty(p.Id));
    }

    /// <summary>Energy per second at the scale of a player, with the storm they are in.</summary>
    public float CostOf(in DroneState s, Carrier c) => Cost(s.View.Width, c.Wings) * (1 + StormCost * Shaken(s, c));

    /// <summary>How fast the cargo of a player loses its condition, per second. Each kind asks for another way of flying.</summary>
    public float Harm(Cargo kind, in DroneState s) => kind switch
    {
        Cargo.Living when ZoneOf(s) == Zone.Travel => 0.03f * (float)Math.Log2(s.View.Width / HomeWidth),
        Cargo.Fragile => 0.004f * Math.Max(0, (new Vector2(s.Velocity.X, s.Velocity.Z) - WindAt(s)).Length() - FragileSpeed) + StormHarm * StormAt(s),
        _ => 0,
    };

    /// <summary>How far a player can travel with this much energy at their largest scale, in units at home scale.</summary>
    public static float Range(float energy, int wings) => energy / TravelCost * 21 * (float)Reach[wings].Zoom;

    private void Carry(Player p, Carrier c)
    {
        foreach (var parcel in c.Parcels)
        {
            if (parcel.Duty < 0) parcel.Left = Math.Max(parcel.Left - World.TickSeconds, -parcel.Job.Time);
            float harm = Harm(parcel.Job.Kind, p.State) * World.TickSeconds;
            if (parcel.Job.Kind == Cargo.Fragile) harm += Math.Min(0.3f, 0.01f * p.Impact);
            parcel.Condition = Math.Max(WorstCondition, parcel.Condition - harm);
        }
    }

    private void Arrive(World world, Player p, Carrier c, int settlement)
    {
        (c.OnPad, c.Base, c.Asking, c.Hull) = (true, settlement, 0, 1);
        world.Raise(new Visited(p.Id, settlement));
        foreach (var parcel in c.Parcels.Where(x => x.Job.To == settlement).ToArray())
        {
            int pay = parcel.Worth;
            Earn(c, pay);
            c.Parcels.Remove(parcel);
            if (parcel.Duty == Parcel.ForCall)
            {
                Help(world, p, c, parcel.Job, pay);
                continue;
            }
            bool late = parcel.Duty < 0 && parcel.Left < 0;
            Like(c, settlement, late ? LateStanding : DeliveryStanding);
            world.Raise(new Delivered(p.Id, parcel.Job, pay, late));
            if (parcel.Duty >= 0) DutyDone(world, p, c, parcel.Duty);
        }
        c.Choice = Lines(c)[0];
    }

    private void Choose(World world, Player p, Carrier c)
    {
        c.Asking = Math.Max(0, c.Asking - World.TickSeconds);
        int step = (p.Pressed(Buttons.Next) ? 1 : 0) - (p.Pressed(Buttons.Previous) ? 1 : 0);
        var lines = Lines(c);
        int at = lines.IndexOf(c.Choice);
        if (at < 0) c.Choice = lines[at = 0]; // no longer there
        if (step != 0) (c.Choice, c.Asking) = (lines[(at + step + lines.Count) % lines.Count], 0);
        if (!p.Pressed(Buttons.Action)) return;
        switch (c.Choice)
        {
            case WingsLine: BuyWings(world, p, c); return;
            case RestLine: Rest(c); return;
            case CallLine:
                if (c.Call!.State == CallState.Ringing) Accept(world, p, c.Call);
                else Board(world, p, c);
                Follow(c, at);
                return;
            case >= PlanLines:
                ChoosePlan(world, p, c, (Plan)(c.Choice - PlanLines));
                c.Choice = Lines(c)[0];
                return;
            case >= DutyLines:
                TakeDuty(world, p, c, c.Choice - DutyLines);
                Follow(c, at);
                return;
        }
        if (Offer(c, c.Base, c.Choice) is not { } job) return;
        if (AreaOf(job.To) > c.Wings)
        {
            world.Raise(new TooFar(p.Id));
            return;
        }
        if (c.Load + job.Size > HoldSize)
        {
            world.Raise(new NoRoom(p.Id));
            return;
        }
        c.Parcels.Add(new Parcel(job));
        _offers[c.Base][c.Choice] = NewOffer(c.Base, c.Choice, _now + _random.Next(60, 150) * World.TicksPerSecond);
        Follow(c, at);
        world.Raise(new Accepted(p.Id, job));
    }

    /// <summary>After a line has gone, selects the one that took its place.</summary>
    private void Follow(Carrier c, int at)
    {
        var lines = Lines(c);
        if (!lines.Contains(c.Choice)) c.Choice = lines[Math.Min(at, lines.Count - 1)];
    }

    private static void BuyWings(World world, Player p, Carrier c)
    {
        int price = Reach[c.Wings + 1].Price;
        if (c.Credits < price)
        {
            world.Raise(new NoMoney(p.Id));
            return;
        }
        c.Credits -= price;
        c.Wings++;
        world.Raise(new NewWings(p.Id, c.Wings));
    }

    private static void Fill(World world, Player p, Carrier c)
    {
        float price = EnergyPriceOf(c), amount = Math.Min(Math.Min(Tank - c.Energy, Filling * World.TickSeconds), c.Credits / price);
        if (amount <= 0) return;
        c.Credits = Math.Max(0, c.Credits - amount * price);
        c.Energy = Math.Min(Tank, c.Energy + amount);
        if (c.Energy == Tank) world.Raise(new TankFull(p.Id));
    }

    /// <summary>Back to the last settlement with a full tank, but all parcels count as very late. What the player cannot pay becomes debt.</summary>
    private void CallRescue(World world, Player p, Carrier c)
    {
        c.Asking = Math.Max(0, c.Asking - World.TickSeconds);
        if (!p.Pressed(Buttons.Action)) return;
        if (c.Asking == 0 && !c.Broken)
        {
            c.Asking = TimeToConfirm;
            return;
        }
        if (c.Call is { State: CallState.Aboard }) Fail(world, p, c);
        Charge(c, RescuePrice + (c.Broken ? RepairPrice : 0));
        (c.Energy, c.Asking, c.Ready, c.Broken, c.Hull) = (Tank, 0, true, false, 1);
        foreach (var parcel in c.Parcels) parcel.Left = -parcel.Job.Time;
        PlaceAtBase(world, p, c);
        world.Raise(new Rescued(p.Id));
    }

    public override void Write(BinaryWriter w)
    {
        w.Write(_now);
        w.Write(_slept);
        w.Write(_seed);
        w.Write((byte)_settlements.Count);
        for (int i = 0; i < _settlements.Count; i++)
        {
            _settlements[i].Write(w);
            foreach (var o in _offers[i])
            {
                o.Job.Write(w);
                w.Write(o.From);
                w.Write(o.Until);
            }
        }
        w.Write(_carriers.Count);
        foreach (var (id, c) in _carriers)
        {
            w.Write(id);
            WriteCarrier(w, c);
        }
    }

    public override void WriteAbsent(BinaryWriter w)
    {
        w.Write(_absent.Count);
        foreach (var (key, (c, day)) in _absent)
        {
            w.Write(key.ToByteArray());
            w.Write(day);
            WriteCarrier(w, c);
        }
    }

    public override void ReadAbsent(BinaryReader r)
    {
        _absent.Clear();
        int count = r.ReadInt32();
        if (count is < 0 or > MostCarriers) throw new InvalidDataException("Bad count");
        for (int i = 0; i < count; i++)
        {
            var key = new Guid(r.ReadBytes(16));
            int day = r.ReadInt32();
            _absent[key] = (ReadCarrier(r, _settlements.Count), day);
        }
    }

    private static void WriteCarrier(BinaryWriter w, Carrier c)
    {
        w.Write(c.Energy);
        w.Write((byte)c.Base);
        w.Write(c.Ready);
        w.Write(c.OnPad);
        w.Write(c.Choice);
        foreach (float v in (ReadOnlySpan<float>)[c.Credits, c.Debt, c.Asking]) w.Write(v);
        w.Write(c.Wings);
        w.Write(c.Broken);
        w.Write(c.Hull);
        w.Write((byte)c.Parcels.Count);
        foreach (var parcel in c.Parcels)
        {
            parcel.Job.Write(w);
            w.Write(parcel.Condition);
            w.Write(parcel.Left);
            w.Write((sbyte)parcel.Duty);
        }
        WriteDays(w, c);
        WriteCalls(w, c);
    }

    private static Carrier ReadCarrier(BinaryReader r, int places)
    {
        var c = new Carrier
        {
            Energy = Number(0, Tank), Base = r.ReadByte(), Ready = r.ReadBoolean(), OnPad = r.ReadBoolean(), Choice = r.ReadByte(),
            Credits = Number(0, 1e9f), Debt = Number(0, MostDebt), Asking = Number(0, TimeToConfirm), Wings = r.ReadByte(), Broken = r.ReadBoolean(), Hull = Number(0, 1),
        };
        if (c.Base >= places || c.Choice >= LineCount || c.Wings >= Reach.Length) throw new InvalidDataException("Bad settlement or choice");
        for (int k = r.ReadByte(); k > 0; k--)
            c.Parcels.Add(new Parcel(Job.Read(r, places)) { Condition = Number(WorstCondition, 1), Left = Number(-1e5f, 1e5f), Duty = r.ReadSByte() });
        ReadDays(r, c, places);
        ReadCalls(r, c, places);
        if (c.Parcels.Any(x => x.Duty < Parcel.ForCall || x.Duty >= c.Duties.Count)) throw new InvalidDataException("Bad parcel");
        return c;

        float Number(float least, float most) => r.ReadSingle() is var v && v >= least && v <= most ? v : throw new InvalidDataException("Bad number");
    }

    public override void Read(BinaryReader r)
    {
        int now = r.ReadInt32(), slept = r.ReadInt32(), weather = r.ReadInt32(), places = r.ReadByte();
        if (now < 0 || slept < 0) throw new InvalidDataException("Bad time");
        if (places is < 2 or > MostSettlements) throw new InvalidDataException("Bad number of settlements");
        var settlements = new List<Settlement>();
        var offers = new List<Offer[]>();
        for (int i = 0; i < places; i++)
        {
            settlements.Add(Settlement.Read(r));
            offers.Add([.. Enumerable.Range(0, Offers).Select(_ => new Offer { Job = Job.Read(r, places), From = r.ReadInt32(), Until = r.ReadInt32() })]);
        }
        int count = r.ReadInt32();
        if (count is < 0 or > MostCarriers) throw new InvalidDataException("Bad count");
        var carriers = new SortedDictionary<int, Carrier>();
        for (int i = 0; i < count; i++)
        {
            int id = r.ReadInt32();
            carriers[id] = ReadCarrier(r, places);
        }
        // Keeps known settlements, as the display recognises them by reference.
        (_now, _slept) = (now, slept);
        if (weather != _seed || places != _settlements.Count) (_seed, _weather) = (weather, null);
        for (int i = 0; i < places; i++)
            if (i >= _settlements.Count) _settlements.Add(settlements[i]);
            else if (_settlements[i] != settlements[i]) _settlements[i] = settlements[i];
        _settlements.RemoveRange(places, _settlements.Count - places);
        _offers.Clear();
        _offers.AddRange(offers);
        _carriers.Clear();
        foreach (var (id, c) in carriers) _carriers[id] = c;
        _random = new Random(unchecked(_seed * 92821 + _now)); // not the same offers as at the start of the game
    }
}
