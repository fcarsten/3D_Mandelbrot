using Mandel.Core;
using Mandel.Engine;
using Mandel.Games;
using Xunit;

/// <summary>Emergencies by radio, and the reputation at settlements.</summary>
public class CourierCallTests
{
    private static readonly Rules Rules = Rules.Default with { Shape = TerrainShape.Default with { Crags = 1 } };

    private sealed class Session
    {
        public readonly World World;
        public readonly Player Me;
        public readonly List<WorldEvent> Events = [];
        private readonly ComputedGround _ground;
        public Courier Game => (Courier)World.Game;
        public Carrier Carrier => Game.Find(1)!;

        public Session(int seed = 1)
        {
            World = new World(new Courier(seed, settlements: 6)) { Rules = Rules };
            Game.Weather.Given = ([], []);
            _ground = new ComputedGround(Settlement.First[0].View, () => World.Rules);
            Me = World.Add(1, "Player", _ground);
            Carrier.Plan = Plan.DayOff;
            for (int i = 0; i < 30; i++) Step();
        }

        public void Step(PilotInput input)
        {
            _ground.Follow(Me.State.View);
            World.Step(new Dictionary<int, PilotInput> { [1] = input });
            Events.AddRange(World.TakeEvents());
        }

        public void Step(Buttons b = Buttons.None, float climb = 0) => Step(new PilotInput(0, 0, climb, 0, Me.State.Heading, 0, Buttons: b));

        public void Until(Func<bool> done, double seconds, Func<PilotInput> input)
        {
            for (int i = 0; !done() && i < seconds * World.TicksPerSecond; i++) Step(input());
            Assert.True(done());
        }

        /// <summary>Waits for a call, about a person or not.</summary>
        public Call Ring(bool person)
        {
            for (int i = 0; i < 400; i++)
            {
                Carrier.Quiet = 0;
                Step();
                if (Carrier.Call is { } call && call.Person == person) return call;
                Carrier.Call = null;
            }
            Assert.Fail("No call");
            return null!;
        }

        public void TakeOff()
        {
            for (int i = 0; i < 90; i++) Step(climb: 1);
            Assert.False(Carrier.OnPad);
        }

        public float Standing(int settlement) => Courier.StandingOf(Carrier, settlement);
    }

    /// <summary>A bot manages each call within two thirds of the time, with a full hold.</summary>
    [Theory]
    [InlineData(1, false)]
    [InlineData(2, false)]
    [InlineData(1, true)]
    [InlineData(2, true)]
    [InlineData(3, true)]
    public void BotHelps(int seed, bool person)
    {
        var s = new Session(seed);
        for (int i = 0; i < 4; i++) s.Carrier.Parcels.Add(new Parcel(Job.Between(s.Game.Settlements, Cargo.Ordinary, 0, 0, 1)) { Condition = 0.5f + 0.1f * i });
        s.TakeOff();
        var call = s.Ring(person);
        var job = call.Job;
        s.Until(() => s.Events.OfType<Helped>().Any(), job.Time * 0.67, () => CourierBot.Help(s.World, s.Me));
        Assert.Empty(s.Events.OfType<CallFailed>());
        Assert.Equal(job, s.Events.OfType<Boarded>().Single().Job);
        Assert.InRange(s.Events.OfType<Helped>().Single().Pay, job.Pay * 0.95, job.Pay);
        Assert.Null(s.Carrier.Call);
        Assert.InRange(s.Standing(job.To), 65, 70);
        // The worst ones were left behind.
        Assert.DoesNotContain(s.Carrier.Parcels, x => x.Condition < 0.49f + 0.1f * job.Size);
    }

    [Fact]
    public void RefusingCostsLittleAndFailingMuch()
    {
        var s = new Session();
        s.TakeOff();
        int to = s.Ring(false).Job.To;
        s.Step(Buttons.Previous);
        Assert.Equal((null, 49f, true), (s.Carrier.Call, s.Standing(to), s.Events.OfType<CallRefused>().Single().Said));
        Assert.True(s.Carrier.Quiet > 200);

        to = s.Ring(false).Job.To;
        float before = s.Standing(to);
        s.Until(() => s.Carrier.Call == null, 31, () => default);
        Assert.Equal((before - 1, false), (s.Standing(to), s.Events.OfType<CallRefused>().Last().Said));

        to = s.Ring(true).Job.To;
        before = s.Standing(to);
        s.Step(Buttons.Next);
        Assert.Equal(CallState.Accepted, s.Carrier.Call!.State);
        s.Carrier.Call.Left = 0.5f;
        s.Until(() => s.Carrier.Call == null, 1, () => default);
        Assert.Equal(before - 15, s.Standing(to));
        Assert.Single(s.Events.OfType<CallFailed>());
    }

    /// <summary>On a pad the call is a line of the board. Who is rescued on the way loses it, and the parcel becomes an ordinary one.</summary>
    [Fact]
    public void ACallOnThePadAndARescue()
    {
        var s = new Session();
        Call call;
        do call = s.Ring(false); while (call.Job.From != s.Carrier.Base);
        Assert.Equal(Courier.CallLine, s.Game.Lines(s.Carrier)[0]);
        for (int i = 0; i < 40 && call.State != CallState.Aboard; i++) s.Step(CourierBot.Help(s.World, s.Me));
        Assert.Equal(Parcel.ForCall, Assert.Single(s.Carrier.Parcels).Duty);
        Assert.DoesNotContain((byte)Courier.CallLine, s.Game.Lines(s.Carrier));
        s.TakeOff();
        s.Step(Buttons.Action);
        s.Step();
        s.Step(Buttons.Action);
        Assert.Single(s.Events.OfType<CallFailed>());
        Assert.Equal((null, -1), (s.Carrier.Call, s.Carrier.Parcels[0].Duty));
        Assert.True(s.Carrier.Parcels[0].Left < 0);
    }

    /// <summary>A parcel of the contract goes back to where it was; a person is never left behind.</summary>
    [Fact]
    public void LeavingParcels()
    {
        var s = new Session();
        Parcel Of(Cargo kind, int name, int duty = -1) => new(Job.Between(s.Game.Settlements, kind, name, 0, 1)) { Duty = duty };
        var c = s.Carrier;
        c.Parcels.AddRange([Of(Cargo.Urgent, 2), Of(Cargo.Ordinary, 0, 0)]);
        Assert.Equal(0, Assert.Single(Courier.ToLeave(c, 1)!).Duty);
        Assert.Equal(Cargo.Urgent, Assert.Single(Courier.ToLeave(c, 3)!).Job.Kind);
        Assert.Equal(2, Courier.ToLeave(c, 4)!.Count);
        c.Parcels.Clear();
        c.Parcels.Add(new Parcel(new Job(Cargo.Living, Job.Hiker, 1, 1, 50, 100)));
        Assert.Empty(Courier.ToLeave(c, 2)!);
        Assert.Null(Courier.ToLeave(c, 3));
    }

    [Fact]
    public void ReputationDecidesAboutPayAndEnergy()
    {
        var s = new Session();
        int usual = s.Game.Offer(0, 0)!.Value.Pay;
        Assert.Equal(usual, s.Game.Offer(s.Carrier, 0, 0)!.Value.Pay);
        Assert.Equal(Courier.EnergyPrice, Courier.EnergyPriceOf(s.Carrier), 1e-4f);
        s.Carrier.Standing.Add(100);
        Assert.Equal(usual * 1.25f, s.Game.Offer(s.Carrier, 0, 0)!.Value.Pay, 1f);
        Assert.Equal(Courier.EnergyPrice / 2, Courier.EnergyPriceOf(s.Carrier), 1e-4f);
    }

    /// <summary>Calls come by themselves, some minutes apart, and about a place that a storm has just left.</summary>
    [Fact]
    public void CallsComeByThemselves()
    {
        var s = new Session();
        var times = new List<int>();
        var hit = Courier.PlaceOf(s.Game.Settlements[1].Pad);
        int after = 0, tarps = 0;
        // The storm is 1.5 times its radius past the place.
        s.Game.Weather.Given = ([new Storm(hit + 750, 10, 500, 1, 4)], []);
        for (int i = 0; i < 17 * 60 * World.TicksPerSecond; i++)
        {
            s.Step();
            if (s.Events.OfType<Calling>().LastOrDefault() is not { } e) continue;
            s.Events.Clear();
            times.Add(s.World.Tick / World.TicksPerSecond);
            after++;
            if (e.Job.To == 1) tarps++;
        }
        Assert.InRange(times.Count, 2, 4);
        Assert.InRange(times[0], 149, 152);
        Assert.All(times.Zip(times.Skip(1)), t => Assert.InRange(t.Second - t.First, 240, 460));
        Assert.True(tarps * 2 >= after, $"{tarps} of {after}");
    }

    [Theory]
    [InlineData(CallState.Ringing)]
    [InlineData(CallState.Accepted)]
    [InlineData(CallState.Aboard)]
    public void StateIsWrittenCompletely(CallState state)
    {
        static byte[] Write(World w)
        {
            var m = new MemoryStream();
            w.Write(new BinaryWriter(m));
            return m.ToArray();
        }
        var s = new Session();
        s.Ring(true).State = state;
        s.Carrier.Standing.AddRange([40, 60, 70]);
        if (state == CallState.Aboard) s.Carrier.Parcels.Add(new Parcel(s.Carrier.Call!.Job) { Duty = Parcel.ForCall });
        var good = Write(s.World);
        var copy = new World(new Courier(1, 6));
        copy.Read(new BinaryReader(new MemoryStream(good)));
        Assert.Equal(good, Write(copy));
        var random = new Random(5);
        for (int i = 0; i < 500; i++)
        {
            var bad = (byte[])good.Clone();
            bad[random.Next(bad.Length)] = (byte)random.Next(256);
            try { new World(new Courier(1, 6)).Read(new BinaryReader(new MemoryStream(bad))); }
            catch (Exception e) when (e is IOException or InvalidDataException) { }
        }
    }
}
