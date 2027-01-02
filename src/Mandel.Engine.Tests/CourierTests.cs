using System.Numerics;
using Mandel.Core;
using Mandel.Engine;
using Mandel.Games;
using Xunit;

public class CourierTests
{
    private static readonly Rules Rules = Rules.Default with { Shape = TerrainShape.Default with { Crags = 1 } }; // as in the program

    private sealed class Session
    {
        public readonly World World;
        public readonly Player Me;
        private readonly ComputedGround _ground;
        public readonly List<WorldEvent> Events = [];
        public Courier Game => (Courier)World.Game;
        public Carrier Carrier => ((Courier)World.Game).Find(1)!;
        public Zone Zone => Courier.ZoneOf(Me.State);

        public Session(int seed = 1)
        {
            World = new World(new Courier(seed, settlements: 3)) { Rules = Rules };
            Game.Weather.Given = ([], []); // calm, unless a test wants something else
            _ground = new ComputedGround(Settlement.First[0].View, () => World.Rules);
            Me = World.Add(1, "Player", _ground);
            Carrier.Wings = 1;
            Carrier.Plan = Plan.DayOff; // jobs from the boards only, unless a test wants a contract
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
        Assert.InRange(least, travel ? 15 : 90, travel ? 80 : 90); // flying at home scale is free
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

    /// <summary>Flies towards a settlement without touching the zoom, or with a light touch towards more distance.</summary>
    [Theory]
    [InlineData(0, 0, Buttons.None)]
    [InlineData(0, -0.3f, Buttons.None)]
    [InlineData(1, 0, Buttons.Boost)]
    public void ApproachingASettlementLeadsToHomeScaleGradually(byte style, float zoom, Buttons buttons)
    {
        var s = new Session();
        var to = Settlement.First[1];
        s.Jump(0, 900);
        s.Run(3.5, zoom: -1);
        Assert.InRange(s.Me.State.View.Width / Courier.HomeWidth, 4, 12);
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
    public void AboveTheDomeOnePassesOverASettlement()
    {
        var s = new Session();
        s.Jump(0, 900);
        s.Run(3.5, zoom: -1, climb: 1);
        Assert.True(s.Me.State.Chosen > Courier.DomeHeight + 2);
        double nearest = 1e9, least = 1e9;
        for (int i = 0; i < 10 * World.TicksPerSecond; i++)
        {
            s.Step(new PilotInput(1, 0, 0, 0, 0, 0));
            double way = Settlement.First[0].Distance(s.Me.State.View);
            nearest = Math.Min(nearest, way);
            least = Math.Min(least, s.Me.State.View.Width / Courier.HomeWidth);
        }
        Assert.InRange(nearest, 0, 60);
        Assert.InRange(least, 4, 12);
        Assert.Equal(FlightPhase.Flying, s.Me.State.Phase);
        Assert.InRange(Settlement.First[0].Distance(s.Me.State.View), 500, 5000);
    }

    /// <summary>Above the dome a player can zoom out at once; going down into it leads to home scale before the ground.</summary>
    [Fact]
    public void TheDomeIsLeftAndEnteredFromAbove()
    {
        var s = new Session();
        s.Jump(20, 0);
        s.Run(1, zoom: -1);
        Assert.Equal(Zone.Home, s.Zone);
        for (int i = 0; i < 300 && s.Me.State.Chosen < Courier.DomeHeight + 4; i++) s.Step(climb: 1);
        s.Run(3, zoom: -1);
        Assert.InRange(s.Me.State.View.Width / Courier.HomeWidth, 4, 12);
        float lowest = 99;
        for (int i = 0; i < 20 * World.TicksPerSecond && s.Me.State.Phase == FlightPhase.Flying; i++)
        {
            s.Step(climb: -1);
            if (s.Zone == Zone.Travel) lowest = Math.Min(lowest, s.Me.State.Chosen);
        }
        Assert.Equal((Zone.Home, FlightPhase.Landing), (s.Zone, s.Me.State.Phase));
        Assert.InRange(lowest, 5, Courier.DomeHeight);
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
            s.Step(zoom: -0.45f, forward: 1);
            double ratio = s.Me.State.View.Width / Courier.HomeWidth;
            Assert.True(ratio <= Math.Max(1, Settlement.First[0].Distance(s.Me.State.View) / Courier.DomeRadius(s.Me.State.Chosen)) * 1.02);
        }
        Assert.InRange(s.Me.State.View.Width / Courier.HomeWidth, 4, 12);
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
        Assert.Equal(Courier.HomeWidth * 12, s.Me.State.View.Width, 1e-9);
        Assert.InRange(s.Carrier.Energy, 88, 95);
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
            Assert.All(jobs, j => Assert.InRange(j.Job.Pay, 40, 2000));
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
        for (int i = 0; i < 40; i++) s.Step(buttons: i % 2 == 0 && s.Carrier.Choice != Courier.RestLine ? Buttons.Action : Buttons.Next);
        int count = s.Carrier.Parcels.Count;
        Assert.InRange(count, 2, 4);
        Assert.InRange(s.Carrier.Load, 2, Courier.HoldSize);
        Assert.Equal(count, s.Events.OfType<Accepted>().Count());
        Assert.Equal(Courier.Offers - count, Enumerable.Range(0, Courier.Offers).Count(i => s.Game.Offer(0, i) != null));
        for (int i = 0; i < 400 * World.TicksPerSecond && s.Events.OfType<Delivered>().Count() < count; i++) s.Step(CourierBot.Work(s.World, s.Me, 0, true, 0));
        Assert.Empty(s.Carrier.Parcels);
    }

    [Fact]
    public void EachKindOfWingsReachesFurtherAndATankLastsEquallyLong()
    {
        for (byte wings = 0; wings < Courier.Reach.Length; wings++)
        {
            var s = new Session();
            s.Carrier.Wings = wings;
            s.Jump(-4000, 0);
            s.Run(7, zoom: -1);
            Assert.Equal(Courier.Reach[wings].Zoom, s.Me.State.View.Width / Courier.HomeWidth, 0.001);
            float before = s.Carrier.Energy;
            s.Run(5);
            Assert.Equal(10, before - s.Carrier.Energy, 0.1f);
        }
    }

    [Fact]
    public void WingsAreBoughtOnTheBoard()
    {
        var s = new Session();
        s.Carrier.Wings = 0;
        s.Run(0.5);
        for (int i = 0; i < 20 && s.Carrier.Choice != Courier.Offers; i++) s.Step(buttons: i % 2 == 0 ? Buttons.Next : Buttons.None);
        Assert.Equal(Courier.Offers, s.Carrier.Choice);
        s.Step(buttons: Buttons.Action);
        Assert.Equal(0, s.Carrier.Wings);
        Assert.Single(s.Events.OfType<NoMoney>());
        s.Step();
        s.Carrier.Credits = Courier.Reach[1].Price + 5;
        s.Step(buttons: Buttons.Action);
        Assert.Equal(1, s.Carrier.Wings);
        Assert.InRange(s.Carrier.Credits, 0, 5);
        Assert.Single(s.Events.OfType<NewWings>());
    }

    /// <summary>Every area has work, and the first one enough to buy the next wings.</summary>
    [Fact]
    public void AreasOpenWithBetterWings()
    {
        var world = new World(new Courier()) { Rules = Rules };
        var me = world.Add(1, "Player", new ComputedGround(Settlement.First[0].View, () => Rules));
        var game = (Courier)world.Game;
        int[] areas = [.. Enumerable.Range(0, game.Settlements.Count).Select(game.AreaOf)];
        Assert.Equal(16, areas.Length);
        for (int a = 0; a < 3; a++) Assert.InRange(areas.Count(x => x == a), 4, 8);
        var random = new Random(1);
        for (int at = 0; at < areas.Length; at++)
        {
            var jobs = Enumerable.Range(0, 400).Select(i => Job.Random(game.Settlements, at, i % Courier.Offers, random)).ToArray();
            Assert.InRange(jobs.Count(j => game.AreaOf(j.To) <= areas[at]), 300, 400);
            Assert.All(jobs.Where(j => j.Kind == Cargo.Living), j => Assert.InRange(game.Settlements[at].Distance(game.Settlements[j.To].View), 0, 6000));
        }
        Assert.Contains(Enumerable.Range(0, 400), i => game.AreaOf(Job.Random(game.Settlements, 0, 3, random).To) > 0); // something to look forward to
    }

    private static Complex Home => Courier.PlaceOf(Settlement.First[0].Pad);

    [Fact]
    public void StormsDrainTheTankWhenZoomedOutAndNotAtHomeScale()
    {
        float Used(bool storm, float zoom)
        {
            var s = new Session();
            if (storm) s.Game.Weather.Given = ([new Storm(Home + new Complex(0, 900), 0, 3000, 1, 2)], []);
            s.Jump(0, 900);
            s.Run(6, zoom);
            return Courier.Tank - s.Carrier.Energy;
        }
        float calm = Used(false, -1);
        Assert.InRange(calm, 8, 20);
        Assert.InRange(Used(true, -1) / calm, 1.4, 2.4);
        Assert.Equal(0, Used(true, 0));
    }

    /// <summary>Flies towards the middle of a storm, and through it if possible.</summary>
    /// <param name="react">What to do from the first warning inside the storm on, given the input for flying on.</param>
    private static (int Crashes, double Hull) Through(byte wings, int level, Func<PilotInput, PilotInput> react)
    {
        const int flights = 12;
        var results = new (bool Crashed, float Hull)[flights];
        Parallel.For(0, flights, n =>
        {
            var s = new Session(seed: n + 1);
            s.Carrier.Wings = wings;
            s.Jump(-4000, (n - 6) * 100);
            s.Run(5, zoom: -1);
            s.Carrier.Energy = Courier.Tank;
            s.Game.Weather.Given = ([new Storm(Courier.PlaceOf(s.Me.State.View.Point) + new Complex(0, -700), 0, 500, 1, level)], []);
            double inside = 0;
            for (int i = 0; i < 40 * World.TicksPerSecond && !s.Carrier.Broken; i++)
            {
                if (inside > 0 || s.Game.StormAt(s.Me.State) > 0.1) inside += World.TickSeconds;
                if (inside > 3 && s.Game.StormAt(s.Me.State) < 0.02) break;
                var on = new PilotInput(1, 0, 0, -1, 0, 0);
                s.Step(inside > 1 ? react(on) : on);
            }
            results[n] = (s.Carrier.Broken, s.Carrier.Hull);
            Assert.Equal(s.Carrier.Broken, s.Events.OfType<Crashed>().Any());
        });
        return (results.Count(r => r.Crashed), results.Average(r => r.Hull));
    }

    [Fact]
    public void DangerGrowsWithTheLevelAndFallsWithBetterWings()
    {
        PilotInput On(PilotInput i) => i;
        PilotInput Climb(PilotInput i) => i with { Climb = 1 };
        PilotInput In(PilotInput i) => i with { Zoom = 1 };
        Assert.True(Through(0, 1, On) is { Crashes: 0, Hull: > 0.3 and < 0.9 });
        Assert.Equal(12, Through(0, 2, On).Crashes);
        Assert.Equal(0, Through(0, 2, Climb).Crashes);
        Assert.Equal(0, Through(0, 2, In).Crashes); // passes below
        Assert.InRange(Through(0, 3, In).Crashes, 10, 12); // no longer possible
        Assert.Equal(12, Through(0, 4, Climb).Crashes); // even at full power
        Assert.Equal(0, Through(0, 4, i => i with { Heading = MathF.PI, Climb = 1 }).Crashes); // who turns back at once, gets away
        Assert.True(Through(1, 4, On) is { Crashes: <= 2, Hull: > 0.2 and < 0.9 });
        Assert.InRange(Through(1, 5, On).Crashes, 3, 9);
        Assert.True(Through(2, 5, On) is { Crashes: 0, Hull: > 0.9 });
    }

    /// <summary>Every storm ends at some height, which the better wings reach.</summary>
    [Theory]
    [InlineData(0, 1, 1)]
    [InlineData(1, 3, 1)]
    [InlineData(2, 5, 1)]
    [InlineData(0, 2, 0)]
    [InlineData(1, 4, 0)]
    public void StormsCanBeFlownOver(byte wings, int level, int above)
    {
        var s = new Session();
        s.Carrier.Wings = wings;
        s.Jump(-4000, 0);
        s.Run(8, zoom: -1, climb: 1);
        var storm = new Storm(Courier.PlaceOf(s.Me.State.View.Point), 0, 3000, 1, level);
        s.Game.Weather.Given = ([storm], []);
        Assert.Equal(above == 1, s.Game.StormAt(s.Me.State) == 0);
        Assert.Equal(above == 1, Courier.ClearsTop(storm, wings));
    }

    /// <summary>A strong storm passes over. Who landed after the warning is safe, who hovers is not, and weak ones do nothing at home scale.</summary>
    [Theory]
    [InlineData(5, true)]
    [InlineData(4, false)]
    [InlineData(2, false)]
    public void StandingOnTheGroundProtects(int level, bool lands)
    {
        var s = new Session();
        s.Carrier.Wings = 0;
        s.World.Place(s.Me, Settlement.First[0].OnPad(Settlement.First[1]) with { View = Settlement.First[0].View.Move(6, 90) });
        s.Run(0.5);
        Assert.Equal(FlightPhase.Landed, s.Me.State.Phase); // the place is fit for landing
        for (int i = 0; i < 120 && s.Me.State.Chosen < 8; i++) s.Step(climb: 1);
        var start = Courier.PlaceOf(s.Me.State.View.Point) - 560;
        bool warned = false;
        for (int i = 0; i < 110 * World.TicksPerSecond; i++)
        {
            var storm = new Storm(start + 10.0 * i / World.TicksPerSecond, 10, 400, 1, level);
            s.Game.Weather.Given = ([storm], []);
            warned |= s.Game.StormAhead(s.Me.State, 15) != null;
            s.Step(climb: warned && lands ? -1 : 0);
        }
        Assert.Equal(level >= Storm.FirstToTheGround, warned);
        Assert.Equal(level >= Storm.FirstToTheGround && !lands, s.Carrier.Broken);
        if (!s.Carrier.Broken) Assert.Equal(1, s.Carrier.Hull);
    }

    [Fact]
    public void DomesKeepStormsOut()
    {
        var s = new Session();
        s.Jump(10, 0);
        s.Game.Weather.Given = ([new Storm(Home, 0, 500, 1, 5)], []);
        Assert.Equal(0, s.Game.StormAt(s.Me.State));
        s.Jump(100, 0);
        Assert.True(s.Game.StormAt(s.Me.State) > 1);
    }

    [Fact]
    public void AfterACrashOnlyTheRescueHelps()
    {
        var s = new Session();
        s.Carrier.Wings = 0;
        s.Carrier.Credits = 100;
        s.Carrier.Parcels.Add(new Parcel(Job.Between(s.Game.Settlements, Cargo.Fragile, 0, 0, 1)));
        s.Jump(-4000, 0);
        s.Run(5, zoom: -1);
        s.Game.Weather.Given = ([new Storm(Courier.PlaceOf(s.Me.State.View.Point), 0, 3000, 1, 4)], []);
        for (int i = 0; i < 20 * World.TicksPerSecond && !s.Carrier.Broken; i++) s.Step();
        Assert.Single(s.Events.OfType<Crashed>());
        Assert.InRange(s.Carrier.Parcels[0].Condition, Courier.WorstCondition, 0.4f);
        s.Run(6);
        Assert.Equal(Zone.Home, s.Zone);
        var lies = s.Me.State.View;
        s.Run(2, zoom: -1, climb: 1, forward: 1);
        Assert.InRange(lies.OffsetTo(s.Me.State.View.Point).Magnitude, 0, 1);
        s.Step(buttons: Buttons.Action);
        s.Run(0.5);
        Assert.True(s.Carrier is { OnPad: true, Broken: false, Hull: 1 });
        Assert.Equal(100 - Courier.RescuePrice - Courier.RepairPrice, s.Carrier.Credits, 0.01f);
    }

    [Theory]
    [InlineData(1, 1.4, 1.8)]
    [InlineData(-1, 0.2, 0.6)]
    public void WindsCarryAlongOrHoldBack(int direction, double least, double most)
    {
        double Way(bool wind)
        {
            var s = new Session();
            s.Jump(-4000, 0); // away from all settlements
            var (at, away) = (Home - 4000, new Complex(0, -5000 * direction)); // heading 0 is towards smaller z
            if (wind) s.Game.Weather.Given = ([], [new AirStream(at - away, at, at + away, 1)]);
            s.Run(4, zoom: -1);
            s.Run(1.5f, forward: 1);
            var before = s.Me.State.View;
            s.Run(1, forward: 1);
            return before.OffsetTo(s.Me.State.View.Point).Magnitude;
        }
        Assert.InRange(Way(true) / Way(false), least, most);
    }

    [Fact]
    public void WindsAndWeakStormsAreNotFeltAtHomeScale()
    {
        var s = new Session();
        s.Game.Weather.Given = ([new Storm(Home, 0, 3000, 1, 2)], [new AirStream(Home - 5000, Home, Home + 5000, 1)]);
        s.Jump(0, 300);
        var before = s.Me.State.View;
        s.Run(3);
        Assert.InRange(before.OffsetTo(s.Me.State.View.Point).Magnitude, 0, 0.1);
    }

    [Fact]
    public void GoingAroundAStormSavesEnergy()
    {
        float Least(bool seen)
        {
            var s = new Session();
            s.World.Place(s.Me, Settlement.First[1].Approach(Rules));
            var middle = (Courier.PlaceOf(Settlement.First[1].Pad) + Courier.PlaceOf(Settlement.First[2].Pad)) / 2;
            Storm[] storm = [new Storm(middle + 200, 0, 900, 1, 4)];
            float least = 100;
            for (int i = 0; i < 120 * World.TicksPerSecond && !s.Events.OfType<Visited>().Any(v => v.Settlement == 2); i++)
            {
                s.Game.Weather.Given = (seen ? storm : [], []);
                var input = CourierBot.Play(s.World, s.Me, 2, true);
                s.Game.Weather.Given = (storm, []);
                s.Step(input);
                least = Math.Min(least, s.Carrier.Energy);
            }
            Assert.Contains(s.Events, e => e is Visited { Settlement: 2 });
            return least;
        }
        Assert.InRange(Least(true) - Least(false), 4, 60);
    }

    /// <summary>Same everywhere, without leaps, and often enough in the way to matter.</summary>
    [Fact]
    public void WeatherFollowsFromSeedAndTime()
    {
        var all = new SettlementFinder(Rules, 1).World(16);
        var (one, other) = (new Weather(1, all), new Weather(1, all));
        other.Update(99999);
        int ways = 0, blocked = 0;
        for (int second = 0; second < Weather.Mild; second += 5)
        {
            one.Update(second * World.TicksPerSecond);
            if (second < Weather.Calm) Assert.Empty(one.Storms);
            Assert.All(one.Storms, s => Assert.False(s.ToTheGround));
        }
        float[] most = new float[Storm.Levels];
        for (int minute = 16; minute < 76; minute++)
        {
            one.Update(minute * 3600);
            other.Update(minute * 3600);
            Assert.Equal(one.Storms, other.Storms);
            Assert.InRange(one.Storms.Count, 3, 8);
            foreach (var x in one.Storms) most[x.Level - 1] = Math.Max(most[x.Level - 1], x.Strength);
            Assert.Equal(one.Streams.Select(s => s.Path[7]), other.Streams.Select(s => s.Path[7]));
            var here = Courier.PlaceOf(all[minute % 16].Pad);
            var before = one.Storms.ToArray();
            float At(Complex place) => one.Storms.Select(s => s.At(place)).DefaultIfEmpty().Max();
            float strength = At(here);
            one.Update(minute * 3600 + 1);
            Assert.InRange(Math.Abs(At(here) - strength), 0, 0.02);
            foreach (var a in all)
                foreach (var b in all.Where(b => b != a && a.Distance(b.View) < 6000))
                {
                    ways++;
                    Complex from = Courier.PlaceOf(a.Pad), to = Courier.PlaceOf(b.Pad);
                    if (Enumerable.Range(0, 21).Any(i => At(from + (to - from) * i / 20) > 0.5f)) blocked++;
                }
        }
        Assert.InRange((double)blocked / ways, 0.1, 0.45);
        Assert.All(most, m => Assert.Equal(1, m)); // all levels occur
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
