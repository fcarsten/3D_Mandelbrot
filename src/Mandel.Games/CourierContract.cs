namespace Mandel.Games;

/// <summary>What the franchise asks for on a day. The player chooses one in the morning.</summary>
public enum Plan : byte { Light, Normal, Demanding, DayOff, None }

public enum DutyState : byte { Waiting, Aboard, Done }

/// <summary>A delivery of the contract. Its parcel waits at a settlement until it is fetched.</summary>
public sealed class Duty(Job job)
{
    public Job Job { get; } = job;
    public DutyState State;
}

/// <summary>How a day ended.</summary>
/// <param name="Charge">Credits for what is missing, or for a day off.</param>
/// <param name="Bonus">Credits for a complete list.</param>
/// <param name="Reputation">How much it changed in the end, without what each delivery brought.</param>
public readonly record struct DayReport(byte Done, byte Missing, short Charge, short Bonus, sbyte Reputation);

/// <summary>Makes the lists for a morning. Each can be completed in its part of the day, by someone who takes their time.</summary>
public static class Contract
{
    public const int Lists = 3, MostDuties = 6;

    /// <summary>For each list: deliveries, share of the day that they should fill, factor of the pay, and share of the pay added for a complete list.</summary>
    public static readonly (int Deliveries, float Share, float Pay, float Bonus)[] Kinds = [(2, 0.25f, 0.7f, 0), (4, 0.5f, 1, 0.1f), (6, 0.75f, 1.2f, 0.3f)];

    private const int MostAtOnePlace = 3;
    private const float HomeSpeed = 21, Stop = 25;   // calm flight; seconds for landing, loading and taking off
    private const float Unhurried = 2.2f;            // how much longer a player takes than the plan
    private const double Suffering = 2500;           // farthest way for living cargo

    /// <param name="at">Settlement where the player wakes up.</param>
    /// <param name="reputation">0 to 100; decides about the pay.</param>
    public static Duty[] Make(IReadOnlyList<Settlement> all, Plan plan, int at, int wings, float reputation, Random random)
    {
        var (count, share, factor, _) = Kinds[(int)plan];
        float goal = share * Courier.DaySeconds;
        int[] known = [.. Enumerable.Range(0, all.Count).Where(i => Courier.AreaOf(all, i) <= wings || i == at).OrderBy(i => all[at].Distance(all[i].View))];
        Job[]? best = null;
        float off = float.MaxValue;
        for (int attempt = 0; attempt < 60 && off > 0.1f * goal; attempt++)
        {
            // Few places to fetch from, so that a route can be planned
            int[] sources = [at, .. Enumerable.Range(0, (count - 1) / 2).Select(_ => known[random.Next(known.Length)])];
            var jobs = new Job[count];
            for (int i = 0; i < count; i++)
            {
                int from = sources[i % sources.Length], to;
                if (jobs.Take(i).Count(j => j.From == from) >= MostAtOnePlace) from = known.First(k => jobs.Take(i).Count(j => j.From == k) < MostAtOnePlace);
                do to = known[random.Next(known.Length)]; while (to == from);
                // No urgent ones, as all have the whole day
                var kind = random.NextSingle() < 0.3f * (int)plan ? random.Next(2) == 0 ? Cargo.Living : Cargo.Fragile : Cargo.Ordinary;
                if (kind == Cargo.Living && all[from].Distance(all[to].View) > Suffering) kind = Cargo.Fragile;
                jobs[i] = Job.Between(all, kind, random.Next(Job.Names(kind)), from, to);
            }
            float needed = Seconds(all, jobs, at, wings) * Unhurried;
            // Too long is worse than too short.
            float wrong = needed > goal ? 3 * (needed - goal) : goal - needed;
            if (wrong < off) (best, off) = (jobs, wrong);
        }
        float pay = factor * (0.75f + 0.005f * reputation);
        return [.. best!.Select(j => new Duty(j with { Pay = (short)MathF.Round(j.Pay * pay) }))];
    }

    /// <summary>Seconds for a list by a simple route: always to the nearest place where there is something to do.</summary>
    public static float Seconds(IReadOnlyList<Settlement> all, IReadOnlyList<Job> jobs, int at, int wings)
    {
        var state = new DutyState[jobs.Count];
        float sum = 0;
        while (true)
        {
            int load = 0;
            for (int i = 0; i < jobs.Count; i++)
            {
                if (state[i] == DutyState.Aboard && jobs[i].To == at) state[i] = DutyState.Done;
                if (state[i] == DutyState.Aboard) load += jobs[i].Size;
            }
            for (int i = 0; i < jobs.Count; i++)
                if (state[i] == DutyState.Waiting && jobs[i].From == at && load + jobs[i].Size <= Courier.HoldSize) (state[i], load) = (DutyState.Aboard, load + jobs[i].Size);
            int next = -1;
            double way = double.MaxValue;
            bool living = false;
            for (int i = 0; i < jobs.Count; i++)
            {
                living |= state[i] == DutyState.Aboard && jobs[i].Kind == Cargo.Living;
                int to = state[i] == DutyState.Aboard ? jobs[i].To : state[i] == DutyState.Waiting && load + jobs[i].Size <= Courier.HoldSize ? jobs[i].From : -1;
                if (to >= 0 && all[at].Distance(all[to].View) is var d && d < way) (next, way) = (to, d);
            }
            if (next < 0) return sum;
            double travel = living ? 0 : Math.Min(way, 0.8 * Courier.Range(Courier.Tank, wings));
            sum += Stop + (float)(travel / (HomeSpeed * Courier.Reach[wings].Zoom) + (way - travel) / HomeSpeed);
            at = next;
        }
    }
}
