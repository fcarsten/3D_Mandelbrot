using Mandel.Core;
using Mandel.Engine;
using Mandel.Games;
using Xunit;

/// <summary>Days, the contract and saved games of Courier.</summary>
public class CourierDayTests
{
    private static readonly Rules Rules = Rules.Default with { Shape = TerrainShape.Default with { Crags = 1 } };
    private static readonly IReadOnlyList<Settlement> All = new SettlementFinder(Rules, 1).World(16);

    private sealed class Session
    {
        public readonly World World = new(new Courier(1, settlements: 6)) { Rules = Rules };
        public readonly Player Me;
        public readonly List<WorldEvent> Events = [];
        private readonly ComputedGround _ground;
        public Courier Game => (Courier)World.Game;
        public Carrier Carrier => Game.Find(1)!;

        public static readonly Guid Key = Guid.NewGuid();

        public Session(Guid? key = null)
        {
            Game.Weather.Given = ([], []);
            _ground = new ComputedGround(Settlement.First[0].View, () => World.Rules);
            Me = World.Add(1, "Player", _ground, key ?? Key);
            for (int i = 0; i < 30; i++) Step();
        }

        public void Step(PilotInput input)
        {
            _ground.Follow(Me.State.View);
            World.Step(new Dictionary<int, PilotInput> { [1] = input });
            Events.AddRange(World.TakeEvents());
        }

        public void Step(Buttons b = Buttons.None, float climb = 0) => Step(new PilotInput(0, 0, climb, 0, Me.State.Heading, 0, Buttons: b));

        /// <summary>Selects a line of the board and presses Action.</summary>
        public void Take(int line)
        {
            for (int i = 0; i < 40 && Carrier.Choice != line; i++) Step(i % 2 == 0 ? Buttons.Next : Buttons.None);
            Assert.Equal(line, Carrier.Choice);
            Step(Buttons.Action);
            Step();
        }

        public void Choose(Plan plan) => Take(Courier.PlanLines + (int)plan);
    }

    [Fact]
    public void ListsCanBeCompletedWithinTheDay()
    {
        for (byte wings = 0; wings < 3; wings++)
            for (int i = 0; i < 90; i++)
            {
                var plan = (Plan)(i % 3);
                int at = Enumerable.Range(0, All.Count).Where(k => Courier.AreaOf(All, k) <= wings).ElementAt(i % 6);
                var list = Contract.Make(All, plan, at, wings, 50, new Random(i));
                Assert.Equal(Contract.Kinds[(int)plan].Deliveries, list.Length);
                Assert.All(list, d => Assert.True(d.Job.From != d.Job.To && Courier.AreaOf(All, d.Job.To) <= wings && d.Job.Kind != Cargo.Urgent));
                Assert.InRange(list.GroupBy(d => d.Job.From).Max(g => g.Count()), 1, 3);
                Assert.InRange(2.2f * Contract.Seconds(All, [.. list.Select(d => d.Job)], at, wings), 60, Courier.DaySeconds * 0.85f);
            }
        int Pay(float reputation) => Contract.Make(All, Plan.Normal, 0, 0, reputation, new Random(3)).Sum(d => d.Job.Pay);
        Assert.True(Pay(100) > Pay(50) && Pay(50) > Pay(0));
    }

    [Theory]
    [InlineData(Plan.Light)]
    [InlineData(Plan.Demanding)]
    public void BotCompletesADay(Plan plan)
    {
        var s = new Session();
        s.Carrier.Credits = 50;
        int pay = s.Carrier.Lists[(int)plan].Sum(d => d.Job.Pay);
        int ticks = 0;
        while (s.Game.Day == 0 && ticks++ < Courier.DaySeconds * World.TicksPerSecond / 2) s.Step(CourierBot.Day(s.World, s.Me, plan));
        Assert.Equal(1, s.Game.Day); // the bot rested
        Assert.Equal(Contract.Kinds[(int)plan].Deliveries, s.Events.OfType<Delivered>().Count());
        var bonus = s.Events.OfType<PlanComplete>().Single().Bonus;
        Assert.Equal(pay * Contract.Kinds[(int)plan].Bonus, bonus, 1f);
        Assert.Equal(new DayReport((byte)Contract.Kinds[(int)plan].Deliveries, 0, 0, (short)bonus, 0), s.Events.OfType<NewDay>().Single().Report);
        Assert.True(s.Carrier.Reputation > Courier.FirstReputation);
        Assert.Equal((Plan.None, 7.0), (s.Carrier.Plan, Math.Round(s.Game.Hour!.Value, 1)));
    }

    [Fact]
    public void NothingElseIsOnTheBoardBeforeAPlanIsChosen()
    {
        var s = new Session();
        Assert.Equal([.. Enumerable.Range(Courier.PlanLines, 4).Select(i => (byte)i)], s.Game.Lines(s.Carrier));
        s.Choose(Plan.Normal);
        Assert.Equal(Plan.Normal, s.Events.OfType<PlanChosen>().Single().Plan);
        Assert.Equal(4, s.Carrier.Duties.Count);
        var lines = s.Game.Lines(s.Carrier);
        Assert.Contains((byte)0, lines);
        Assert.Contains((byte)Courier.RestLine, lines);
        Assert.DoesNotContain(lines, l => l >= Courier.PlanLines);
        int here = s.Carrier.Duties.Count(d => d.Job.From == 0);
        Assert.Equal(here, lines.Count(l => l >= Courier.DutyLines));
        s.Take(lines[0]);
        Assert.Equal(0, Assert.Single(s.Carrier.Parcels).Duty);
        Assert.Equal(DutyState.Aboard, s.Carrier.Duties[0].State);
    }

    /// <summary>Resting with open deliveries asks first, and costs money and reputation. Debt stays within its limit.</summary>
    [Fact]
    public void MissingDeliveriesCostMoneyAndReputation()
    {
        var s = new Session();
        s.Choose(Plan.Demanding);
        s.Carrier.Credits = 100;
        s.Take(s.Game.Lines(s.Carrier)[0]); // this one never arrives
        float before = s.Carrier.Credits;
        s.Take(Courier.RestLine);
        Assert.Equal(0, s.Game.Day);
        s.Step(Buttons.Action);
        s.Step();
        Assert.Equal(1, s.Game.Day);
        Assert.Equal(new DayReport(0, 6, 6 * Courier.MissingPrice, 0, -6 * Courier.MissingReputation), s.Carrier.Report);
        Assert.Equal(Courier.FirstReputation - 30, s.Carrier.Reputation);
        Assert.Equal(0, s.Carrier.Credits);
        Assert.Equal(Math.Min(Courier.MostDebt, 240 - before), s.Carrier.Debt, 1f);
        Assert.Empty(s.Carrier.Parcels);
        Assert.Empty(s.Carrier.Duties);
    }

    [Fact]
    public void DaysOffCostAFeeAndMayFollowEachOther()
    {
        var s = new Session();
        s.Carrier.Credits = 100;
        for (int day = 0; day < 2; day++)
        {
            s.Choose(Plan.DayOff);
            s.Take(Courier.RestLine);
            Assert.Equal(day + 1, s.Game.Day);
        }
        Assert.Equal(100 - 2 * Courier.DayOffFee, s.Carrier.Credits);
        Assert.Equal(Courier.FirstReputation, s.Carrier.Reputation);
    }

    /// <summary>The day also ends by itself, in the air, and for those who never chose. Other parcels stay on board, and go on ageing at night.</summary>
    [Fact]
    public void ADayEndsWithoutResting()
    {
        var s = new Session();
        s.Carrier.Parcels.Add(new Parcel(Job.Between(s.Game.Settlements, Cargo.Ordinary, 0, 0, 1)));
        s.Step(climb: 1);
        int ticks = 0;
        while (s.Game.Day == 0 && ticks++ < (Courier.DaySeconds + 1) * World.TicksPerSecond) s.Step(climb: ticks < 60 ? 1 : 0);
        Assert.Equal(Courier.DayOffFee, s.Events.OfType<NewDay>().Single().Report.Charge);
        Assert.Single(s.Carrier.Parcels);
        Assert.True(s.Carrier.Parcels[0].Left < 0);
    }

    [Fact]
    public void RestingNeedsEverybody()
    {
        var s = new Session();
        s.World.Add(2, "Other", null);
        s.Choose(Plan.DayOff);
        s.Take(Courier.RestLine);
        Assert.True(s.Carrier.Resting);
        Assert.Equal(0, s.Game.Day);
        s.Game.Find(2)!.Resting = true; // the other one is not on a pad, so this does not last
        for (int i = 0; i < 5; i++) s.Step(climb: 1);
        Assert.False(s.Carrier.Resting);
    }

    private static byte[] Save(Session s)
    {
        var m = new MemoryStream();
        SavedGame.Write(m, s.World, s.Me);
        return m.ToArray();
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void ASavedGameGoesOnAtTheLastPad(bool flying)
    {
        var s = new Session();
        s.Choose(Plan.Normal);
        s.Take(s.Game.Lines(s.Carrier)[0]);
        s.Carrier.Credits = 321;
        if (flying) for (int i = 0; i < 200; i++) s.Step(new PilotInput(1, 0, 0.5f, 0, 0, 0));
        var saved = SavedGame.Read(Save(s));
        Assert.Equal((SaveState.Good, "Day 1, Seahorse Landing, 321 credits"), (saved.State, saved.Summary));
        Assert.InRange((DateTime.UtcNow - saved.Saved).TotalSeconds, 0, 60);

        var next = new Session();
        saved.Load(next.World);
        for (int i = 0; i < 30; i++) next.Step();
        Assert.True(next.Carrier is { OnPad: true, Base: 0, Plan: Plan.Normal, Credits: <= 321 and > 300 });
        Assert.Equal(s.Carrier.Duties.Select(d => (d.Job, d.State)), next.Carrier.Duties.Select(d => (d.Job, d.State)));
        Assert.Single(next.Carrier.Parcels);
        Assert.InRange(next.World.Tick, s.World.Tick, s.World.Tick + 30);
    }

    /// <summary>A game of two goes on with either of them alone, who then need not wait for the other, and the other finds their things when they come back.</summary>
    [Fact]
    public void ASavedGameOfTwoGoesOnWithOne()
    {
        var other = Guid.NewGuid();
        var s = new Session();
        s.World.Add(2, "Other", null, other);
        (s.Carrier.Credits, s.Game.Find(2)!.Credits, s.Game.Find(2)!.Wings) = (300, 500, 1);
        var saved = SavedGame.Read(Save(s));

        // The other one plays alone, with number 1 now.
        var alone = new Session(other);
        saved.Load(alone.World);
        Assert.Single(alone.World.Players);
        Assert.Equal((500f, (byte)1), (alone.Carrier.Credits, alone.Carrier.Wings));
        for (int i = 0; i < 30; i++) alone.Step();
        alone.Choose(Plan.DayOff);
        alone.Take(Courier.RestLine);
        Assert.Equal(1, alone.Game.Day);

        // Saved again, the first one is still in it, also for someone who was never there and gets the place of who saved.
        var again = SavedGame.Read(Save(alone));
        foreach (var (key, credits, wings) in new[] { (Session.Key, 300f, (byte)0), (other, 500f - Courier.DayOffFee, (byte)1), (Guid.NewGuid(), 500f - Courier.DayOffFee, (byte)1) })
        {
            var next = new Session(key);
            again.Load(next.World);
            Assert.Equal((credits, wings), (next.Carrier.Credits, next.Carrier.Wings));
            Assert.True(next.Game.Remembers(key == Session.Key ? other : Session.Key));
        }
    }

    /// <summary>Who leaves and comes back goes on with what they had. On another day the contract has ended, without costs.</summary>
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void WhoComesBackGoesOn(bool nextDay)
    {
        var key = Guid.NewGuid();
        var s = new Session();
        s.World.Add(2, "Other", null, key);
        Assert.Throws<ArgumentException>(() => s.World.Add(3, "Twice", null, key));
        var c = s.Game.Find(2)!;
        (c.Plan, c.Credits, c.Base) = (Plan.Light, 500, 3);
        c.Duties.AddRange(c.Lists[0]);
        c.Parcels.Add(new Parcel(c.Duties[0].Job) { Duty = 0 });
        c.Parcels.Add(new Parcel(Job.Between(s.Game.Settlements, Cargo.Ordinary, 0, 0, 1)));
        s.World.Remove(2);
        Assert.Null(s.Game.Find(2));
        if (nextDay)
        {
            s.Choose(Plan.DayOff);
            s.Take(Courier.RestLine);
            Assert.Equal(1, s.Game.Day);
        }
        var back = s.World.Add(7, "Other", null, key);
        c = s.Game.Find(7)!;
        Assert.Equal((500f, Courier.FirstReputation, 3), (c.Credits, c.Reputation, s.Game.Nearest(back.State).Index));
        Assert.Equal(nextDay ? (Plan.None, 1, 0) : (Plan.Light, 2, 2), (c.Plan, c.Parcels.Count, c.Duties.Count));
        s.Step();
        s.World.Add(8, "New", null, Guid.NewGuid());
        Assert.Equal(Courier.FirstCredits, s.Game.Find(8)!.Credits);
    }

    /// <summary>Between two messages of the host, time and weather go on at the other computers, also after a night.</summary>
    [Fact]
    public void TimeGoesOnBetweenMessages()
    {
        var host = new Session();
        host.Game.Weather.Given = null;
        host.Choose(Plan.DayOff);
        host.Take(Courier.RestLine);
        var guest = new World(new Courier(1, 6), isHost: false);
        var m = new MemoryStream();
        host.World.Write(new BinaryWriter(m));
        guest.Read(new BinaryReader(new MemoryStream(m.ToArray())));
        var game = (Courier)guest.Game;
        for (int i = 0; i < 60; i++)
        {
            host.Step();
            guest.Step(new Dictionary<int, PilotInput>());
        }
        Assert.NotEmpty(host.Game.Weather.Storms);
        Assert.Equal(host.Game.Weather.Storms, game.Weather.Storms);
        Assert.Equal((host.Game.Hour, host.Game.Weather.Gust), (game.Hour, game.Weather.Gust));
    }

    [Fact]
    public void DamagedAndForeignFilesAreRecognised()
    {
        var good = Save(new Session());
        var random = new Random(4);
        for (int i = 0; i < 300; i++)
        {
            var bad = (byte[])good.Clone();
            bad[random.Next(bad.Length)] ^= (byte)random.Next(1, 256);
            Assert.Equal(SaveState.Damaged, SavedGame.Read(bad).State);
            Assert.Equal(SaveState.Damaged, SavedGame.Read(good[..random.Next(good.Length)]).State);
        }
        var old = good[..^32];
        old[4]--; // the version
        Assert.Equal(SaveState.OtherVersion, SavedGame.Read([.. old, .. System.Security.Cryptography.SHA256.HashData(old)]).State);
    }

    /// <summary>The state with open lists, as in the morning, comes back unchanged, and random damage never leads to another exception.</summary>
    [Fact]
    public void StateInTheMorningIsIdentical()
    {
        static byte[] Write(World w)
        {
            var m = new MemoryStream();
            w.Write(new BinaryWriter(m));
            return m.ToArray();
        }
        var good = Write(new Session().World);
        var copy = new World(new Courier(1, 6));
        copy.Read(new BinaryReader(new MemoryStream(good)));
        Assert.Equal(good, Write(copy));
        var random = new Random(5);
        for (int i = 0; i < 1000; i++)
        {
            var bad = (byte[])good.Clone();
            bad[random.Next(bad.Length)] = (byte)random.Next(256);
            try { new World(new Courier(1, 6)).Read(new BinaryReader(new MemoryStream(bad))); }
            catch (Exception e) when (e is IOException or InvalidDataException) { }
        }
    }
}
