using Mandel.Core;
using Mandel.Engine;
using Mandel.Games;
using Xunit;

public class CourierTests
{
    private static readonly Rules Rules = Rules.Default with { Shape = TerrainShape.Default with { Crags = 1 } }; // as in the program

    private sealed class Session
    {
        public readonly World World = new(new Courier(settlements: 3)) { Rules = Rules };
        public readonly Player Me;
        private readonly ComputedGround _ground;
        public readonly List<WorldEvent> Events = [];
        public Courier Game => (Courier)World.Game;
        public Carrier Carrier => ((Courier)World.Game).Find(1)!;
        public Zone Zone => Courier.ZoneOf(Me.State);

        public Session()
        {
            _ground = new ComputedGround(Settlement.First[0].View, () => World.Rules);
            Me = World.Add(1, "Player", _ground);
            Step();
        }

        public void Step(float zoom = 0, float climb = 0, float forward = 0, Buttons buttons = Buttons.None) =>
            Step(new PilotInput(forward, 0, climb, zoom, Me.State.Heading, 0, 0, buttons));

        public void Step(PilotInput input)
        {
            _ground.Follow(Me.State.View);
            World.Step(new Dictionary<int, PilotInput> { [1] = input });
            Events.AddRange(World.TakeEvents());
        }

        /// <summary>Goes to a place at home scale, in units from the first settlement.</summary>
        public void Jump(double x, double z)
        {
            World.Place(Me, new StartPoint(Settlement.First[0].View.Move(x, z), 10, 0, 0));
            for (int i = 0; i < 30; i++) Step();
        }

        /// <summary>A place at the coast, away from settlements.</summary>
        public void JumpToCoast()
        {
            var view = Settlement.First[0].View;
            for (int i = 0; i < 200; i++)
            {
                double x = (160 + i) * Math.Cos(i * 2.4), z = (160 + i) * Math.Sin(i * 2.4);
                var at = view.Move(x, z) with { Width = view.Width / 4 };
                if (!new ReferenceTracker(at).CoastInReach(at)) continue;
                Jump(x, z);
                return;
            }
            Assert.Fail("No coast found");
        }

        public void Run(double seconds, float zoom = 0, float climb = 0, float forward = 0, Buttons buttons = Buttons.None)
        {
            for (int i = 0; i < seconds * World.TicksPerSecond; i++) Step(zoom, climb, forward, buttons);
        }
    }

    public static TheoryData<int> Settlements => [.. Enumerable.Range(0, Settlement.First.Count)];

    [Theory]
    [MemberData(nameof(Settlements))]
    public void PadsAreDryAndLevelWithRoomForHouses(int index)
    {
        var s = Settlement.First[index];
        var ground = new ComputedGround(s.View, () => Rules);
        float middle = ground.Height(s.View, 0, 0);
        for (int i = 0; i < 12; i++)
        {
            float a = MathF.Tau * i / 12, h = ground.Height(s.View, 5 * MathF.Cos(a), 5 * MathF.Sin(a));
            Assert.InRange(h, Rules.Water + 0.5f, 100);
            Assert.InRange(Math.Abs(h - middle) / 5, 0, 0.35f);
        }
        var houses = s.Houses(Rules);
        Assert.Equal(houses, s.Houses(Rules));
        Assert.InRange(houses.Length, 7, 10);
        Assert.All(houses, h => Assert.InRange(MathF.Sqrt(h.X * h.X + h.Z * h.Z), 12, Settlement.Radius));
    }

    [Theory]
    [InlineData(0, 1, true)]
    [InlineData(1, 2, true)]
    [InlineData(0, 1, false)]
    public void BotFliesFromPadToPad(int from, int to, bool travel)
    {
        var s = new Session();
        s.World.Place(s.Me, Settlement.First[from].Approach(Rules));
        s.Carrier.Energy = 90;
        int ticks = 0;
        float least = 100;
        while (!s.Events.OfType<Visited>().Any(v => v.Settlement == to) && ticks++ < 150 * World.TicksPerSecond)
        {
            s.Step(CourierBot.Play(s.World, s.Me, to, travel));
            least = Math.Min(least, s.Carrier.Energy);
        }
        Assert.Contains(s.Events, e => e is Visited v && v.Settlement == to);
        Assert.Equal(to, s.Carrier.Base);
        Assert.InRange(least, travel ? 15 : 90, travel ? 75 : 90); // flying at home scale is free
        s.Carrier.Credits = 50;
        s.Run(5);
        Assert.Equal(Courier.Tank, s.Carrier.Energy);
        Assert.Single(s.Events.OfType<TankFull>());
    }

    [Fact]
    public void ZoomStopsAtHomeScaleUntilReleased()
    {
        var s = new Session();
        s.JumpToCoast();
        s.Run(2, zoom: -1);
        Assert.Equal(Zone.Travel, s.Zone);
        s.Run(6, zoom: 1);
        Assert.Equal(Courier.HomeWidth, s.Me.State.View.Width);
        Assert.Equal(Hold.Release, ((Courier)s.World.Game).HoldOf(s.Me, true));
        s.Run(0.2);
        s.Run(2, zoom: 1);
        Assert.Equal(Zone.Dive, s.Zone);
        s.Run(6, zoom: -1);
        Assert.Equal(Courier.HomeWidth, s.Me.State.View.Width);
    }

    [Fact]
    public void StartsStandingOnThePadFacingTheNextSettlement()
    {
        var s = new Session();
        s.Run(0.5);
        Assert.Equal(FlightPhase.Landed, s.Me.State.Phase);
        Assert.Contains(s.Events, e => e is Visited { Settlement: 0 });
        var standing = s.Me.State;
        s.Run(1);
        Assert.Equal(standing.Y, s.Me.State.Y, 0.02f); // no settling to be seen
        double before = Settlement.First[1].Distance(standing.View);
        s.Run(1, climb: 1);
        s.Run(5, forward: 1);
        Assert.Equal(FlightPhase.Flying, s.Me.State.Phase);
        Assert.InRange(before - Settlement.First[1].Distance(s.Me.State.View), 60, 200);
    }

    /// <summary>Flies towards a settlement without touching the zoom, even asking for more distance.</summary>
    [Theory]
    [InlineData(0, 0, Buttons.None)]
    [InlineData(0, -1, Buttons.None)]
    [InlineData(1, 0, Buttons.Boost)]
    public void ApproachingASettlementLeadsToHomeScaleGradually(byte style, float zoom, Buttons buttons)
    {
        var s = new Session();
        var to = Settlement.First[1];
        s.Jump(0, 900);
        s.Run(3.5, zoom: -1);
        Assert.InRange(s.Me.State.View.Width / Courier.HomeWidth, 4, 10);
        double fastest = 0;
        for (int i = 0; i < 40 * World.TicksPerSecond && to.Distance(s.Me.State.View) > 8; i++)
        {
            var o = s.Me.State.View.OffsetTo(to.Pad);
            double before = s.Me.State.View.Width;
            s.Step(new PilotInput(1, 0, 0, zoom, MathF.Atan2(-(float)o.Real, -(float)o.Imaginary), 0, style, buttons));
            fastest = Math.Max(fastest, Math.Log(before / s.Me.State.View.Width) * World.TicksPerSecond);
        }
        Assert.InRange(to.Distance(s.Me.State.View), 0, 8);
        Assert.Equal(Zone.Home, s.Zone);
        Assert.InRange(fastest, 0.2, 1);
    }

    [Fact]
    public void LeavingASettlementAllowsMoreScaleWithDistance()
    {
        var s = new Session();
        s.Jump(0, 0);
        s.Run(1, zoom: -1);
        Assert.Equal(Zone.Home, s.Zone);
        for (int i = 0; i < 12 * World.TicksPerSecond; i++)
        {
            s.Step(zoom: -1, forward: 1);
            double ratio = s.Me.State.View.Width / Courier.HomeWidth;
            Assert.True(ratio <= Math.Max(1, Settlement.First[0].Distance(s.Me.State.View) / Settlement.Radius) * 1.02);
        }
        Assert.InRange(s.Me.State.View.Width / Courier.HomeWidth, 8, 10);
    }

    [Fact]
    public void FlyingToASettlementEndsADive()
    {
        var s = new Session();
        World w = s.World;
        w.Place(s.Me, new StartPoint(Settlement.First[0].View.Move(0, 140) with { Width = Courier.HomeWidth / 3 }, 10, 0, 0));
        s.Run(6);
        Assert.Equal(Zone.Home, s.Zone);
    }

    /// <summary>Releasing at the moment of arrival must not let the remaining speed carry on.</summary>
    [Fact]
    public void DoesNotCoastPastHomeScale()
    {
        for (int late = 0; late < 4; late++)
        {
            var s = new Session();
            s.JumpToCoast();
            s.Run(1.5, zoom: -1);
            for (int i = 0; i < 600 && s.Zone != Zone.Home; i++) s.Step(zoom: 1);
            for (int i = 0; i < late; i++) s.Step(zoom: 1);
            s.Run(1);
            Assert.Equal(Zone.Home, s.Zone);
        }
    }

    [Fact]
    public void ReturnIsPossibleFarFromAnyCoast()
    {
        var view = Settlement.First[0].View;
        var far = Enumerable.Range(1, 200).Select(i => (X: 20.0 * i, Z: 300.0)).First(p =>
            !new ReferenceTracker(view.Move(p.X, p.Z).Zoom(1.2)).CoastInReach(view.Move(p.X, p.Z).Zoom(1.2)));
        var s = new Session();
        s.Jump(far.X, far.Z);
        s.Run(1, zoom: 1);
        Assert.Equal(Zone.Home, s.Zone); // nothing to dive for
        s.Run(2, zoom: -1);
        Assert.Equal(Zone.Travel, s.Zone);
        s.Run(6, zoom: 1);
        Assert.Equal(Zone.Home, s.Zone);
    }

    [Theory]
    [InlineData(-1)]
    [InlineData(1)]
    public void EmptyTankBringsBackToHomeScale(float zoom)
    {
        var s = new Session();
        s.JumpToCoast();
        s.Run(8, zoom);
        Assert.NotEqual(Zone.Home, s.Zone);
        s.Carrier.Energy = 0.01f;
        s.Run(8, zoom);
        Assert.Equal(Zone.Home, s.Zone);
        Assert.Single(s.Events.OfType<TankEmpty>());
        s.Run(0.5);
        s.Run(2, zoom);
        Assert.Equal(Zone.Home, s.Zone); // not enough energy to start again
        var before = s.Me.State.View;
        s.Run(2, forward: 1, buttons: Buttons.Boost);
        Assert.InRange(before.OffsetTo(s.Me.State.View.Point).Magnitude, 20, 60); // can still fly, without boost
    }

    [Fact]
    public void LimitsOfTheZones()
    {
        var s = new Session();
        s.Jump(20, 0);
        s.Run(2, zoom: 1);
        Assert.Equal(Zone.Home, s.Zone); // no dives at a settlement
        Assert.Equal(Hold.Settlement, ((Courier)s.World.Game).HoldOf(s.Me, true));
        s.Jump(0, 900);
        s.Run(6, zoom: -1);
        Assert.Equal(Courier.HomeWidth * 10, s.Me.State.View.Width, 1e-9);
        Assert.InRange(s.Carrier.Energy, 80, 90);
        s.Run(5, climb: 1);
        Assert.InRange(s.Me.State.Chosen, 20, Courier.HighestFlight + 1);
    }

    [Fact]
    public void WorldFromASeedIsVariedAndUsable()
    {
        var clock = System.Diagnostics.Stopwatch.StartNew();
        var all = new SettlementFinder(Rules, 1).World(10);
        Assert.InRange(clock.Elapsed.TotalSeconds, 0, 5);
        Assert.Equal(all, new SettlementFinder(Rules, 1).World(10));
        Assert.NotEqual(all, new SettlementFinder(Rules, 2).World(10));
        Assert.Equal(10, all.Count);
        Assert.Equal(10, all.Select(s => s.Name).Distinct().Count());
        var ways = (from a in all from b in all where a != b select a.Distance(b.View)).ToArray();
        Assert.InRange(ways.Min(), 1300, 2000);
        Assert.InRange(ways.Max(), 9000, 25000);
        foreach (var s in all)
        {
            var ground = new ComputedGround(s.View, () => Rules);
            for (int i = 0; i < 12; i++)
            {
                float a = MathF.Tau * i / 12, h = ground.Height(s.View, 5 * MathF.Cos(a), 5 * MathF.Sin(a));
                Assert.InRange(h, Rules.Water + 0.5f, 100);
                Assert.InRange(Math.Abs(h - ground.Height(s.View, 0, 0)) / 5, 0, 0.35f);
            }
            Assert.InRange(s.Houses(Rules).Length, 5, 12);
        }
    }

    /// <summary>The game can add settlements later, too.</summary>
    [Fact]
    public void AnotherSettlementCanBeFoundedDuringTheGame()
    {
        var finder = new SettlementFinder(Rules, 5);
        var all = finder.World(10);
        var more = finder.Find(all, 3000, 9000);
        Assert.NotNull(more);
        Assert.All(all, s => Assert.InRange(s.Distance(more.View), 1300, 1e5));
    }

    [Fact]
    public void OffersAreVariedAndTheFirstIsAlwaysSmallAndOrdinary()
    {
        var all = new SettlementFinder(Rules, 1).World(10);
        var random = new Random(1);
        for (int at = 0; at < all.Count; at++)
        {
            var jobs = Enumerable.Range(0, 200).Select(i => (Slot: i % Courier.Offers, Job: Job.Random(all, at, i % Courier.Offers, random))).ToArray();
            Assert.All(jobs, j => Assert.NotEqual(at, j.Job.To));
            Assert.All(jobs, j => Assert.InRange(j.Job.Pay, 40, 1200));
            Assert.All(jobs, j => Assert.InRange(j.Job.Size, 1, 3));
            Assert.All(jobs.Where(j => j.Slot == 0), j => Assert.True(j.Job is { Kind: Cargo.Ordinary, Size: <= 2 }));
            Assert.Equal(4, jobs.Select(j => j.Job.Kind).Distinct().Count());
            Assert.InRange(jobs.Select(j => j.Job.To).Distinct().Count(), 3, all.Count - 1);
        }
    }

    /// <summary>Delivers one parcel of a kind by bot, over 1.4 km.</summary>
    [Theory]
    [InlineData(Cargo.Ordinary, false, 1, 1)]
    [InlineData(Cargo.Urgent, true, 1, 1)]
    [InlineData(Cargo.Urgent, false, 0.5, 0.9)] // too late without fast travel
    [InlineData(Cargo.Living, false, 1, 1)]
    [InlineData(Cargo.Living, true, 0.2, 0.7)]
    [InlineData(Cargo.Fragile, true, 0.99, 1)]
    public void BotDelivers(Cargo kind, bool travel, double least, double most)
    {
        var s = new Session();
        s.Run(0.5);
        s.Carrier.Parcels.Add(new Parcel(Job.Between(s.Game.Settlements, kind, 0, 0, 1)));
        for (int i = 0; i < 300 * World.TicksPerSecond && !s.Events.OfType<Delivered>().Any(); i++) s.Step(CourierBot.Work(s.World, s.Me, 0, travel));
        var done = Assert.Single(s.Events.OfType<Delivered>());
        Assert.Equal(kind, done.Job.Kind);
        Assert.InRange((double)done.Pay / done.Job.Pay, least - 0.02, most);
        Assert.Equal(Courier.FirstCredits + done.Pay, s.Carrier.Credits, 1f);
        Assert.Empty(s.Carrier.Parcels);
    }

    [Fact]
    public void SeveralParcelsAreTakenUpToTheSizeOfTheHoldAndAllDelivered()
    {
        var s = new Session();
        s.Run(0.5);
        for (int i = 0; i < 40; i++) s.Step(buttons: i % 2 == 0 ? Buttons.Action : Buttons.Next);
        int count = s.Carrier.Parcels.Count;
        Assert.InRange(count, 2, 4);
        Assert.InRange(s.Carrier.Load, 2, Courier.HoldSize);
        Assert.Equal(count, s.Events.OfType<Accepted>().Count());
        Assert.Equal(Courier.Offers - count, Enumerable.Range(0, Courier.Offers).Count(i => s.Game.Offer(0, i) != null));
        for (int i = 0; i < 400 * World.TicksPerSecond && s.Events.OfType<Delivered>().Count() < count; i++) s.Step(CourierBot.Work(s.World, s.Me, 0, true, 0));
        Assert.Empty(s.Carrier.Parcels);
    }

    [Fact]
    public void AFullHoldTakesNothingMore()
    {
        var s = new Session();
        s.Run(0.5);
        for (int i = 0; i < Courier.HoldSize; i++) s.Carrier.Parcels.Add(new Parcel(Job.Between(s.Game.Settlements, Cargo.Ordinary, 0, 0, 1)));
        s.Step(buttons: Buttons.Action);
        Assert.Equal(Courier.HoldSize, s.Carrier.Parcels.Count);
        Assert.Single(s.Events.OfType<NoRoom>());
    }

    [Fact]
    public void OffersAreReplacedAfterSomeMinutesButNotWhileBeingRead()
    {
        var s = new Session();
        s.Run(0.5);
        Job?[] Board(int at) => [.. Enumerable.Range(0, Courier.Offers).Select(i => s.Game.Offer(at, i))];
        var (here, there) = (Board(0), Board(1));
        for (int i = 0; i < 500 * World.TicksPerSecond; i++) s.Step();
        Assert.Equal(here, Board(0));
        Assert.NotEqual(there, Board(1));
        s.Step(buttons: Buttons.Action);
        Assert.Contains(null, Board(0));
        s.Run(1, climb: 1);
        for (int i = 0; i < 160 * World.TicksPerSecond; i++) s.Step();
        Assert.DoesNotContain(null, Board(0));
    }

    [Fact]
    public void FragileCargoSuffersFromSpeedAndBumps()
    {
        var s = new Session();
        s.Jump(0, 300);
        s.Carrier.Parcels.Add(new Parcel(Job.Between(s.Game.Settlements, Cargo.Fragile, 0, 0, 1)));
        s.Run(3, forward: 1);
        Assert.Equal(1, s.Carrier.Parcels[0].Condition);
        s.Run(3, forward: 1, buttons: Buttons.Boost);
        Assert.InRange(s.Carrier.Parcels[0].Condition, 0.6f, 0.9f);
    }

    /// <summary>With nothing at all, a player can be rescued, work, and get out of debt.</summary>
    [Fact]
    public void RescueLeadsToDebtThatWorkPaysBack()
    {
        var s = new Session();
        s.Jump(0, 500);
        (s.Carrier.Credits, s.Carrier.Energy) = (10, 0);
        s.Step(buttons: Buttons.Action);
        Assert.InRange(s.Carrier.Asking, 1, 5);
        s.Run(6);
        s.Step(buttons: Buttons.Action); // too late to confirm, asks again
        Assert.Empty(s.Events.OfType<Rescued>());
        s.Run(1);
        s.Step(buttons: Buttons.Action);
        Assert.Single(s.Events.OfType<Rescued>());
        s.Run(0.5);
        Assert.True(s.Carrier.OnPad);
        Assert.Equal((0f, 30f, Courier.Tank), (s.Carrier.Credits, s.Carrier.Debt, s.Carrier.Energy));
        s.Carrier.Energy = 0;
        for (int i = 0; i < 300 * World.TicksPerSecond && !s.Events.OfType<Delivered>().Any(); i++) s.Step(CourierBot.Work(s.World, s.Me, 0, false));
        int pay = s.Events.OfType<Delivered>().Single().Pay;
        Assert.Equal(30 - Math.Min(30, pay / 2f), s.Carrier.Debt, 0.01f);
        Assert.InRange(s.Carrier.Credits, 20, pay);
    }

    [Fact]
    public void RescueMakesTheParcelLate()
    {
        var s = new Session();
        s.Run(0.5);
        s.Step(buttons: Buttons.Action);
        var job = s.Carrier.Parcels[0].Job;
        s.Run(5, forward: 1);
        s.Step(buttons: Buttons.Action);
        s.Step(buttons: Buttons.Action);
        s.Run(0.5);
        Assert.True(s.Carrier.OnPad);
        Assert.Equal(job.Pay / 2f, s.Carrier.Parcels[0].Worth, 1f);
    }

    [Fact]
    public void SavedStateIsIdenticalAndDamagedDataRejected()
    {
        static byte[] Save(World w)
        {
            var m = new MemoryStream();
            w.Write(new BinaryWriter(m));
            return m.ToArray();
        }
        var s = new Session();
        s.Step(buttons: Buttons.Next);
        s.Step(buttons: Buttons.Action);
        Assert.Single(s.Carrier.Parcels);
        s.Run(2, zoom: -1, forward: 1);
        var good = Save(s.World);
        var copy = new World(new Courier(settlements: 3));
        copy.Read(new BinaryReader(new MemoryStream(good)));
        Assert.Equal(good, Save(copy));
        var random = new Random(3);
        for (int i = 0; i < 1500; i++)
        {
            var bad = (byte[])good.Clone();
            bad[random.Next(bad.Length)] = (byte)random.Next(256);
            var world = new World(new Courier(settlements: 3));
            try { world.Read(new BinaryReader(new MemoryStream(bad, 0, random.Next(1, bad.Length + 1)))); }
            catch (Exception e) when (e is IOException or InvalidDataException) { }
        }
    }
}
