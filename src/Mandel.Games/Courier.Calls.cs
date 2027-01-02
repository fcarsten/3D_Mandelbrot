using System.Numerics;
using Mandel.Core;
using Mandel.Engine;

namespace Mandel.Games;

public enum CallState : byte { Ringing, Accepted, Aboard }

/// <summary>An emergency that a settlement reports by radio: something has to be brought there from another one, or a person from the wilds.</summary>
public sealed class Call(Job job, Viewpoint place, float left)
{
    /// <summary>Goes to the settlement that calls. For a person, it also starts there.</summary>
    public Job Job { get; } = job;

    /// <summary>Where to fetch it: a pad, or a place in the wilds.</summary>
    public Viewpoint Place { get; } = place;

    public CallState State;

    /// <summary>Seconds left to answer, and after that to help.</summary>
    public float Left = left;

    /// <summary>Whether it is about a person in the wilds.</summary>
    public bool Person => Job.Person;
}

public sealed record Calling(int Player, Job Job) : WorldEvent(Player);
public sealed record CallAccepted(int Player, Job Job) : WorldEvent(Player);

/// <param name="Said">False if the player did not answer.</param>
public sealed record CallRefused(int Player, Job Job, bool Said) : WorldEvent(Player);
public sealed record Boarded(int Player, Job Job) : WorldEvent(Player);
public sealed record Helped(int Player, Job Job, int Pay) : WorldEvent(Player);
public sealed record CallFailed(int Player, Job Job) : WorldEvent(Player);

/// <summary>
/// Emergencies, and the reputation of a player at each settlement. Everybody gets calls of their own, one at a time. In the air, Next accepts and Previous
/// refuses; on a pad, the call is a line of the board.
/// </summary>
public sealed partial class Courier
{
    public const float FirstStanding = 50, MostStanding = 100;
    public const float TimeToAnswer = 30, BoardingRadius = 25;
    private const int HelpStanding = 15, FailStanding = -15, RefuseStanding = -1, DeliveryStanding = 2, LateStanding = -1;
    public const float FirstQuiet = 150;
    private const float LeastQuiet = 240, MostQuiet = 420, NoCallsBefore = 300; // seconds; the last one before the end of the day
    private const float LongestHelp = 150, Unhurried = 2.2f, StopTime = 25; // seconds of flying; how much longer players take; for each landing
    private const float LeaveShare = 0.3f; // of its pay, for a parcel that is left behind

    /// <summary>Reputation at a settlement, 0 to 100.</summary>
    public static float StandingOf(Carrier c, int settlement) => settlement < c.Standing.Count ? c.Standing[settlement] : FirstStanding;

    /// <summary>How much better than usual a settlement pays.</summary>
    private static float PayFactor(Carrier c, int settlement) => 0.75f + 0.005f * StandingOf(c, settlement);

    /// <summary>Price of a unit of energy where a player is.</summary>
    public static float EnergyPriceOf(Carrier c) => EnergyPrice * (1.5f - 0.01f * StandingOf(c, c.Base));

    /// <summary>A job at a settlement, with the pay that this player gets.</summary>
    public Job? Offer(Carrier c, int settlement, int slot) =>
        Offer(settlement, slot) is { } job ? job with { Pay = (short)MathF.Round(job.Pay * PayFactor(c, settlement)) } : null;

    private static void Like(Carrier c, int settlement, int by)
    {
        while (c.Standing.Count <= settlement) c.Standing.Add((byte)FirstStanding);
        c.Standing[settlement] = (byte)Math.Clamp(c.Standing[settlement] + by, 0, (int)MostStanding);
    }

    /// <summary>Whether a player stands next to the person they came for.</summary>
    public static bool AtPerson(in DroneState s, Carrier c) => c.Call is { State: CallState.Accepted, Person: true } call && !c.Broken
        && ZoneOf(s) == Zone.Home && s.Phase == FlightPhase.Landed && s.View.OffsetTo(call.Place.Point).Magnitude < BoardingRadius;

    private void Radio(World world, Player p, Carrier c)
    {
        if (c.Call is not { } call)
        {
            if (c.Plan == Plan.None || c.Broken || c.Resting || DayLeft < NoCallsBefore || StormAt(p.State) > 0) return;
            c.Quiet -= World.TickSeconds;
            if (c.Quiet > 0) return;
            c.Call = NewCall(p.State, c, world.Rules);
            c.Quiet = c.Call == null ? 20 : LeastQuiet + (MostQuiet - LeastQuiet) * _random.NextSingle();
            if (c.Call != null) world.Raise(new Calling(p.Id, c.Call.Job));
            return;
        }
        call.Left -= World.TickSeconds;
        if (call.State != CallState.Ringing)
        {
            if (call.Left <= 0) Fail(world, p, c);
        }
        else if (!c.OnPad && p.Pressed(Buttons.Next)) Accept(world, p, call);
        else if (!c.OnPad && p.Pressed(Buttons.Previous) || call.Left <= 0)
        {
            Like(c, call.Job.To, RefuseStanding);
            c.Call = null;
            world.Raise(new CallRefused(p.Id, call.Job, call.Left > 0));
        }
    }

    private static void Accept(World world, Player p, Call call)
    {
        (call.State, call.Left) = (CallState.Accepted, call.Job.Time);
        world.Raise(new CallAccepted(p.Id, call.Job));
    }

    /// <summary>The time is over, or the rescue had to come. What is on board becomes an ordinary parcel that is late.</summary>
    private static void Fail(World world, Player p, Carrier c)
    {
        var job = c.Call!.Job;
        EndCall(c);
        Like(c, job.To, FailStanding);
        world.Raise(new CallFailed(p.Id, job));
    }

    private static void EndCall(Carrier c)
    {
        c.Call = null;
        foreach (var x in c.Parcels) if (x.Duty == Parcel.ForCall) (x.Duty, x.Left) = (-1, Math.Min(x.Left, 0));
    }

    /// <summary>Loads what the call is about. If there is no room, pressing Action twice leaves other parcels behind.</summary>
    private static void Board(World world, Player p, Carrier c)
    {
        var call = c.Call!;
        var leaving = ToLeave(c, call.Job.Size);
        if (leaving == null)
        {
            if (p.Pressed(Buttons.Action)) world.Raise(new NoRoom(p.Id));
            return;
        }
        if (leaving.Count > 0)
        {
            if (!p.Pressed(Buttons.Action)) return;
            if (c.Asking == 0)
            {
                c.Asking = TimeToConfirm;
                return;
            }
            foreach (var x in leaving)
            {
                c.Parcels.Remove(x);
                if (x.Duty >= 0) c.Duties[x.Duty].State = DutyState.Waiting; // the franchise brings it back to where it was
                else Charge(c, LeaveCost(x));
            }
        }
        (call.State, c.Asking) = (CallState.Aboard, 0);
        c.Parcels.Add(new Parcel(call.Job) { Duty = Parcel.ForCall, Left = call.Left });
        world.Raise(new Boarded(p.Id, call.Job));
    }

    /// <summary>What it costs to leave a parcel behind. One of the contract can be fetched again.</summary>
    public static int LeaveCost(Parcel x) => x.Duty >= 0 ? 0 : (int)MathF.Round(LeaveShare * x.Job.Pay);

    /// <summary>Those parcels that make room for something of this size with the least loss. Null if there are none, as nobody is left in the wilds.</summary>
    public static List<Parcel>? ToLeave(Carrier c, int size)
    {
        List<Parcel>? best = null;
        float least = float.MaxValue;
        for (int set = 0; set < 1 << c.Parcels.Count; set++)
        {
            List<Parcel> leaving = [.. c.Parcels.Where((_, i) => (set >> i & 1) != 0)];
            if (c.Load - leaving.Sum(x => x.Job.Size) + size > HoldSize || leaving.Any(x => x.Job.Person)) continue;
            float loss = leaving.Sum(x => x.Duty >= 0 ? 0.5f * MissingPrice : x.Worth + LeaveCost(x));
            if (loss < least) (best, least) = (leaving, loss);
        }
        return best;
    }

    private void Help(World world, Player p, Carrier c, Job job, int pay)
    {
        c.Call = null;
        Like(c, job.To, HelpStanding);
        world.Raise(new Helped(p.Id, job, pay));
    }

    /// <summary>An emergency that the player can manage with their energy, if necessary after filling the tank where they fetch something. Null if there is none.</summary>
    private Call? NewCall(in DroneState s, Carrier c, Rules rules)
    {
        var view = s.View;
        float range = 0.8f * Range(c.OnPad ? Tank : c.Energy, c.Wings), full = 0.8f * Range(Tank, c.Wings);
        double Seconds(double way, float travel) => (Math.Min(way, travel) / Reach[c.Wings].Zoom + Math.Max(0, way - travel)) / 21;
        int[] known = [.. Enumerable.Range(0, _settlements.Count).Where(i => AreaOf(i) <= c.Wings && StormOver(PlaceOf(_settlements[i].Pad)) is not { ToTheGround: true })];
        bool person = _random.NextSingle() < 0.45f;
        List<(int From, int To, double Time)> all = [];
        foreach (int to in known)
            foreach (int from in person ? [to] : known)
            {
                double first = _settlements[from].Distance(view), then = person ? 1000 : _settlements[from].Distance(_settlements[to].View);
                double time = Seconds(first, range) + Seconds(then, person ? 0 : full) + 2 * StopTime;
                if ((person || from != to) && time - 2 * StopTime < LongestHelp) all.Add((from, to, time));
            }
        if (all.Count == 0) return null;
        // Where a storm has just passed, help is needed most.
        var hit = all.Where(x => JustHit(PlaceOf(_settlements[x.To].Pad))).ToArray();
        bool storm = hit.Length > 0 && _random.NextSingle() < 0.75f;
        var chosen = storm ? hit[_random.Next(hit.Length)] : all[_random.Next(all.Count)];
        var place = _settlements[chosen.From].View;
        if (person)
        {
            if (Wilds(chosen.To, rules) is not { } found) return null;
            place = found;
        }
        double way = _settlements[chosen.From].Distance(view);
        double rest = place.OffsetTo(_settlements[chosen.To].Pad).Magnitude;
        float distance = (float)(way + (person ? 0 : rest)), pay = (person ? 80 + 0.04f * (float)rest : 70) + 0.02f * Math.Min(distance, 10000) + 0.005f * Math.Max(0, distance - 10000);
        var job = new Job(person ? Cargo.Living : Cargo.Urgent, Job.NameForCall(person, storm, _random), (byte)chosen.From, (byte)chosen.To, (short)MathF.Round(pay), MathF.Round(Unhurried * (float)chosen.Time));
        return new Call(job, place, TimeToAnswer);
    }

    /// <summary>Whether a storm that reaches the ground has left a place within the last two minutes.</summary>
    private bool JustHit(Complex place) =>
        Weather.Storms.Any(s => s.ToTheGround && s.At(place) < 0.05f && Enumerable.Range(1, 8).Any(i => s.At(place + s.Drift * (15 * i)) > 0.3f));

    /// <summary>A dry and level place some way from a settlement.</summary>
    public Viewpoint? Wilds(int settlement, Rules rules)
    {
        var view = _settlements[settlement].View;
        var ground = new ComputedGround(view, () => rules);
        for (int i = 0; i < 200; i++)
        {
            double way = 500 + 700 * _random.NextDouble(), angle = Math.Tau * _random.NextDouble(), x = way * Math.Cos(angle), z = way * Math.Sin(angle);
            float height = ground.Height(view, (float)x, (float)z);
            if (height < rules.Water + 0.8f || height > 30) continue;
            bool level = true;
            for (int k = 0; k < 16 && level; k++)
            {
                float r = k % 2 == 0 ? 2.5f : 6, h = ground.Height(view, (float)x + r * MathF.Cos(k * MathF.Tau / 16), (float)z + r * MathF.Sin(k * MathF.Tau / 16));
                level = h > rules.Water + 0.5f && Math.Abs(h - height) < 0.35f * r;
            }
            var place = view.Move(x, z);
            if (level && Flight.CanLand(place, Craft.All[FixedCraft ?? 0], ground, rules) && _settlements.All(s => s.Distance(place) > 300)) return place;
        }
        return null;
    }

    private static void WriteCalls(BinaryWriter w, Carrier c)
    {
        w.Write((byte)c.Standing.Count);
        foreach (byte b in c.Standing) w.Write(b);
        w.Write(c.Quiet);
        w.Write(c.Call != null);
        if (c.Call is not { } call) return;
        call.Job.Write(w);
        call.Place.Write(w);
        w.Write((byte)call.State);
        w.Write(call.Left);
    }

    private static void ReadCalls(BinaryReader r, Carrier c, int places)
    {
        for (int i = r.ReadByte(); i > 0; i--) c.Standing.Add(r.ReadByte());
        c.Quiet = r.ReadSingle();
        if (c.Standing.Any(b => b > MostStanding) || c.Quiet is not (>= -1 and <= MostQuiet)) throw new InvalidDataException("Bad reputation");
        if (r.ReadBoolean())
        {
            c.Call = new Call(Job.Read(r, places), Viewpoint.Read(r), 0) { State = (CallState)r.ReadByte(), Left = r.ReadSingle() };
            if (c.Call.State > CallState.Aboard || c.Call.Left is not (>= -1 and <= 1e5f) || c.Call.Job.Size > HoldSize) throw new InvalidDataException("Bad call");
        }
        if (c.Parcels.Count(x => x.Duty == Parcel.ForCall) != (c.Call is { State: CallState.Aboard } ? 1 : 0)) throw new InvalidDataException("Bad call");
    }
}
