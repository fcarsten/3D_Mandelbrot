using Mandel.Engine;

namespace Mandel.Games;

/// <summary>The player has chosen what to do today.</summary>
public sealed record PlanChosen(int Player, Plan Plan) : WorldEvent(Player);

/// <summary>A day is over, and a new one begins.</summary>
public sealed record NewDay(int Player, DayReport Report) : WorldEvent(Player);

/// <summary>The last delivery of the contract is done. The bonus is paid at once.</summary>
public sealed record PlanComplete(int Player, int Bonus) : WorldEvent(Player);

/// <summary>
/// The day and the contract with the franchise. Each player gets lists of their own every morning and chooses one of them, or a day off, at the first
/// settlement where they stand. Who has chosen nothing by the next morning has taken a day off. All days are the same for everybody who is there.
/// </summary>
public sealed partial class Courier
{
    public const int DaySeconds = 24 * 60, Dawn = 7; // a day begins at this hour
    private const int DayTicks = DaySeconds * World.TicksPerSecond;
    public const int DayOffFee = 30, MissingPrice = 40, MissingReputation = 5, PlanReputation = 2;
    public const float FirstReputation = 50, MostReputation = 100;

    private int _slept; // ticks that were skipped by resting

    /// <summary>Days since the start of the game, from 0.</summary>
    public int Day => _now / DayTicks;

    /// <summary>Seconds until the next morning.</summary>
    public float DayLeft => DaySeconds - (float)(_now % DayTicks) / World.TicksPerSecond;

    public override double? Hour => (Dawn + 24.0 * (_now % DayTicks) / DayTicks) % 24;

    private void Morning(Carrier c, int player)
    {
        c.Plan = Plan.None;
        c.Duties.Clear();
        var random = new Random(unchecked(_seed * 92821 + Day * 7919 + player * 104729));
        for (int i = 0; i < Contract.Lists; i++) c.Lists[i] = Contract.Make(_settlements, (Plan)i, c.Base, c.Wings, c.Reputation, random);
        c.Choice = 0;
    }

    /// <summary>Settles the contracts of a day.</summary>
    private void EndDay(World world, Player p, Carrier c)
    {
        int missing = Missing(c), done = c.Duties.Count - missing;
        int charge = c.Plan is Plan.DayOff or Plan.None ? DayOffFee : missing * MissingPrice, lost = missing * MissingReputation;
        Charge(c, charge);
        c.Reputation = Math.Max(0, c.Reputation - lost);
        c.Parcels.RemoveAll(x => x.Duty >= 0); // what was not delivered goes back to the franchise
        c.Report = new DayReport((byte)done, (byte)missing, (short)charge, (short)c.Bonus, (sbyte)-lost);
        (c.Bonus, c.Resting) = (0, false);
        Morning(c, p.Id);
        world.Raise(new NewDay(p.Id, c.Report));
    }

    /// <summary>For who comes back on another day: the contract has ended without costs, and the days away cost nothing either.</summary>
    private void Lapse(Carrier c, int player)
    {
        c.Parcels.RemoveAll(x => x.Duty >= 0);
        EndCall(c);
        (c.Bonus, c.Report) = (0, default);
        Morning(c, player);
    }

    /// <summary>How many deliveries would be missing if the day ended now.</summary>
    public static int Missing(Carrier c) => c.Duties.Count(d => d.State != DutyState.Done);

    private static void Rest(Carrier c)
    {
        if (!c.Resting && Missing(c) > 0 && c.Asking == 0) c.Asking = TimeToConfirm;
        else (c.Resting, c.Asking) = (!c.Resting, 0);
    }

    private void PassDays(World world)
    {
        // Resting needs everybody who is there, as there is only one time.
        if (_now % DayTicks != 0 && world.Players.Count > 0 && world.Players.All(p => _carriers[p.Id].Resting))
        {
            int skipped = DayTicks - _now % DayTicks;
            _slept += skipped;
            _now += skipped;
            foreach (var c in _carriers.Values)
                foreach (var x in c.Parcels.Where(x => x.Duty < 0)) x.Left = Math.Max(x.Left - (float)skipped / World.TicksPerSecond, -x.Job.Time);
            RenewOffers(all: true);
            Weather.Update(_now);
        }
        if (_now % DayTicks != 0) return;
        foreach (var p in world.Players) EndDay(world, p, _carriers[p.Id]);
    }

    /// <summary>What the player cannot pay becomes debt, up to a limit.</summary>
    private static void Charge(Carrier c, float amount)
    {
        float paid = Math.Min(c.Credits, amount);
        c.Credits -= paid;
        c.Debt = Math.Min(MostDebt, c.Debt + amount - paid);
    }

    private static void Earn(Carrier c, float amount)
    {
        float back = Math.Min(c.Debt, amount / 2);
        c.Debt -= back;
        c.Credits += amount - back;
    }

    private static void ChoosePlan(World world, Player p, Carrier c, Plan plan)
    {
        c.Plan = plan;
        c.Duties.Clear();
        if (plan != Plan.DayOff) c.Duties.AddRange(c.Lists[(int)plan]);
        world.Raise(new PlanChosen(p.Id, plan));
    }

    private static void TakeDuty(World world, Player p, Carrier c, int index)
    {
        var duty = c.Duties[index];
        if (c.Load + duty.Job.Size > HoldSize)
        {
            world.Raise(new NoRoom(p.Id));
            return;
        }
        duty.State = DutyState.Aboard;
        c.Parcels.Add(new Parcel(duty.Job) { Duty = index });
        world.Raise(new Accepted(p.Id, duty.Job));
    }

    private static void DutyDone(World world, Player p, Carrier c, int index)
    {
        c.Duties[index].State = DutyState.Done;
        c.Reputation = Math.Min(MostReputation, c.Reputation + 1);
        if (c.Duties.Any(d => d.State != DutyState.Done)) return;
        c.Bonus = (int)MathF.Round(c.Duties.Sum(d => d.Job.Pay) * Contract.Kinds[(int)c.Plan].Bonus);
        Earn(c, c.Bonus);
        c.Reputation = Math.Min(MostReputation, c.Reputation + PlanReputation * (1 + (int)c.Plan));
        world.Raise(new PlanComplete(p.Id, c.Bonus));
    }

    // Lines of the board besides the offers, as values of Carrier.Choice
    public const int WingsLine = Offers, RestLine = Offers + 1, DutyLines = Offers + 2, PlanLines = DutyLines + Contract.MostDuties, CallLine = PlanLines + Contract.Lists + 1;
    private const int LineCount = CallLine + 1;

    /// <summary>The lines on the board where a player stands, in the order in which they are shown. In the morning these are the lists to choose from.</summary>
    public List<byte> Lines(Carrier c)
    {
        var lines = new List<byte>();
        if (c.Call is { } call && (call.State == CallState.Ringing || call is { State: CallState.Accepted, Person: false } && call.Job.From == c.Base)) lines.Add(CallLine);
        if (c.Plan == Plan.None)
        {
            for (int i = 0; i <= Contract.Lists; i++) lines.Add((byte)(PlanLines + i));
            return lines;
        }
        for (int i = 0; i < c.Duties.Count; i++) if (c.Duties[i].State == DutyState.Waiting && c.Duties[i].Job.From == c.Base) lines.Add((byte)(DutyLines + i));
        for (int i = 0; i < Offers; i++) if (Offer(c.Base, i) != null) lines.Add((byte)i);
        if (c.Wings + 1 < Reach.Length) lines.Add(WingsLine);
        lines.Add(RestLine);
        return lines;
    }

    private static void WriteDays(BinaryWriter w, Carrier c)
    {
        w.Write((byte)c.Plan);
        w.Write(c.Reputation);
        w.Write(c.Resting);
        w.Write(c.Bonus);
        w.Write(c.Report.Done);
        w.Write(c.Report.Missing);
        w.Write(c.Report.Charge);
        w.Write(c.Report.Bonus);
        w.Write(c.Report.Reputation);
        // Once one is chosen, the others do not matter.
        foreach (var list in c.Plan == Plan.None ? c.Lists : [[.. c.Duties]])
        {
            w.Write((byte)list.Length);
            foreach (var d in list)
            {
                d.Job.Write(w);
                w.Write((byte)d.State);
            }
        }
    }

    private static void ReadDays(BinaryReader r, Carrier c, int places)
    {
        c.Plan = (Plan)r.ReadByte();
        c.Reputation = r.ReadSingle();
        c.Resting = r.ReadBoolean();
        c.Bonus = r.ReadInt32();
        c.Report = new DayReport(r.ReadByte(), r.ReadByte(), r.ReadInt16(), r.ReadInt16(), r.ReadSByte());
        if (c.Plan > Plan.None || c.Reputation is not (>= 0 and <= MostReputation) || c.Bonus is < 0 or > 1_000_000) throw new InvalidDataException("Bad contract");
        for (int i = 0; i < (c.Plan == Plan.None ? Contract.Lists : 1); i++)
        {
            int count = r.ReadByte();
            if (count > Contract.MostDuties) throw new InvalidDataException("Bad list");
            var list = new Duty[count];
            for (int k = 0; k < count; k++)
            {
                list[k] = new Duty(Job.Read(r, places)) { State = (DutyState)r.ReadByte() };
                if (list[k].State > DutyState.Done) throw new InvalidDataException("Bad delivery");
            }
            if (c.Plan == Plan.None) c.Lists[i] = list;
            else c.Duties.AddRange(list);
        }
    }
}
