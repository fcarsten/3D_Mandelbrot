using Mandel.Core;
using Mandel.Engine;
using Mandel.Games;
using Xunit;

public class DescentTests
{
    private sealed class Session
    {
        public readonly World World = new(new Descent());
        public readonly Player Me;
        private readonly ComputedGround _ground;
        public readonly List<WorldEvent> Events = [];
        public Descent Game => (Descent)World.Game;
        public Diver Diver => Game.Find(1)!;
        public DescentLayer Layer => Game.Layers[Diver.Layer];

        public Session()
        {
            _ground = new ComputedGround(new Viewpoint(Places.All[1].Center, Places.All[1].Width), () => World.Rules);
            Me = World.Add(1, "Player", _ground);
            WaitForLayer();
        }

        public void WaitForLayer()
        {
            for (int i = 0; i < 1000 && !Layer.Ready; i++)
            {
                Step(Hover);
                Thread.Sleep(5);
            }
            Assert.True(Layer.Ready);
        }

        public PilotInput Hover => new(0, 0, 0, 0, 0, 0);

        public void Step(PilotInput input)
        {
            _ground.Follow(Me.State.View);
            World.Step(new Dictionary<int, PilotInput> { [1] = input });
            Events.AddRange(World.TakeEvents());
        }

        public byte[] Save()
        {
            var m = new MemoryStream();
            World.Write(new BinaryWriter(m));
            return m.ToArray();
        }
    }

    [Theory]
    [InlineData(0)]
    [InlineData(1)]
    public void BotDescendsThreeLayers(byte style)
    {
        var s = new Session();
        int ticks = 0;
        while (s.Diver.Deepest < 3 && ticks++ < 300 * World.TicksPerSecond)
        {
            if (!s.Layer.Ready) s.WaitForLayer();
            s.Step(DescentBot.Play(s.World, s.Me, style));
        }
        Assert.True(s.Diver.Deepest >= 3, $"depth {s.Diver.Deepest}, energy {s.Diver.Energy}");
        Assert.DoesNotContain(s.Events, e => e is Exhausted);
        Assert.Equal(s.Layer.Entry.Width, s.Me.State.View.Width);
        Assert.InRange(ticks / World.TicksPerSecond, 40, 280);
    }

    /// <summary>Follows the gates to the bottom: every layer must offer enough to go on.</summary>
    [Fact]
    public void EveryLayerHasGatesAndEnergy()
    {
        var entry = StartPoint.Facing(Places.All[1], Rules.Default).View;
        int depth = 0;
        while (true)
        {
            var (orbs, gates) = DescentLayer.Build(entry, Rules.Default);
            var again = DescentLayer.Build(entry, Rules.Default);
            Assert.Equal(orbs, again.Orbs);
            Assert.Equal(gates.Select(g => g.Center), again.Gates.Select(g => g.Center));
            Assert.InRange(orbs.Length, 25, 60);
            Assert.All(orbs, o => Assert.InRange(o.Y, 2, 12));
            if (entry.Width / 100 < Viewpoint.MinWidth) break;
            Assert.InRange(gates.Length, 2, 3);
            Assert.All(gates, g => Assert.InRange(entry.OffsetTo(g.Center).Magnitude, 50, Descent.Radius));
            entry = new Viewpoint(gates[depth++ % gates.Length].Center, gates[(depth - 1) % gates.Length].Width);
        }
        Assert.InRange(depth, 12, 16);
        Assert.True(Descent.DiveCost(depth) < Descent.MaxEnergy);
    }

    [Fact]
    public void ScaleIsFixedAwayFromGates()
    {
        var s = new Session();
        double width = s.Me.State.View.Width;
        for (int i = 0; i < 60; i++) s.Step(s.Hover with { Zoom = i < 30 ? 1 : -1 });
        Assert.Equal(width, s.Me.State.View.Width);
    }

    [Fact]
    public void SonarCostsEnergy()
    {
        var s = new Session();
        float before = s.Diver.Energy;
        s.Step(s.Hover with { Buttons = Buttons.Special });
        s.Step(s.Hover with { Buttons = Buttons.Special }); // still showing, so free
        Assert.Equal(before - Descent.PingCost, s.Diver.Energy, 0.1f);
        Assert.Single(s.Events.OfType<Pinged>());
    }

    [Fact]
    public void WithoutEnergyOneLayerUp()
    {
        var s = new Session();
        while (s.Diver.Deepest < 1) s.Step(DescentBot.Play(s.World, s.Me, 0));
        s.WaitForLayer();
        s.Diver.Energy = 0.001f;
        s.Step(s.Hover);
        Assert.Single(s.Events.OfType<Exhausted>());
        Assert.Equal((0, Descent.StartEnergy, 1), (s.Diver.Layer, s.Diver.Energy, s.Diver.Deepest));
        Assert.Equal(s.Game.Layers[0].Entry, s.Me.State.View);
    }

    /// <summary>Saved in the middle of a dive, while the next layer is still being prepared.</summary>
    [Fact]
    public void SavedGameContinues()
    {
        var s = new Session();
        while (s.Diver.Gate < 0) s.Step(DescentBot.Play(s.World, s.Me, 0));
        var saved = s.Save();
        var copy = new Session();
        copy.World.Read(new BinaryReader(new MemoryStream(saved)));
        Assert.Equal(saved.Length, copy.Save().Length);
        copy.Me.State = s.Me.State; // a drone flown here keeps its own state
        for (int i = 0; i < 20 * World.TicksPerSecond && copy.Diver.Deepest < 1; i++) copy.Step(copy.Hover);
        Assert.Equal(1, copy.Diver.Deepest);
        copy.WaitForLayer();
        Assert.NotEmpty(copy.Layer.GateList);
    }

    [Fact]
    public void RejectsDamagedData()
    {
        var good = new Session().Save();
        var random = new Random(3);
        for (int i = 0; i < 1500; i++)
        {
            var bad = (byte[])good.Clone();
            for (int j = 0; j < 3; j++) bad[random.Next(bad.Length)] = (byte)random.Next(256);
            try { new World(new Descent()).Read(new BinaryReader(new MemoryStream(bad, 0, random.Next(1, bad.Length + 1)))); }
            catch (Exception e) when (e is IOException or InvalidDataException) { }
        }
    }
}
