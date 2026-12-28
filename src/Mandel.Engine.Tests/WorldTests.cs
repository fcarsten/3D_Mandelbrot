using Mandel.Core;
using Mandel.Engine;
using Mandel.Games;
using Xunit;

public class WorldTests
{
    private static byte[] Bytes(Action<BinaryWriter> write)
    {
        var m = new MemoryStream();
        write(new BinaryWriter(m));
        return m.ToArray();
    }

    private static BinaryReader Reader(byte[] b) => new(new MemoryStream(b));

    /// <summary>One computer: a world and the player flown there.</summary>
    private sealed class Computer
    {
        public readonly World World;
        public readonly Player Me;
        private readonly ComputedGround _ground;

        public Computer(int id, bool host)
        {
            World = new World(new Explore(), host);
            _ground = new ComputedGround(new Viewpoint(Places.All[0].Center, Places.All[0].Width), () => World.Rules);
            Me = World.Add(id, $"Player {id}", _ground);
        }

        public void Step(PilotInput input, params (int Id, PilotInput Input)[] others)
        {
            _ground.Follow(Me.State.View);
            var all = others.ToDictionary(o => o.Id, o => o.Input);
            all[Me.Id] = input;
            World.Step(all);
        }
    }

    /// <summary>Steers like a pilot who follows the advice on the display.</summary>
    private static PilotInput Follow(World world, Player p, byte style)
    {
        var g = ((Explore)world.Game).Guide(p)!.Value;
        float heading = MathF.Atan2(-(float)g.Offset.Real, -(float)g.Offset.Imaginary);
        float forward = (float)Math.Min(1, g.Offset.Magnitude / 12);
        return new PilotInput(forward, 0, 0, g.Advice == Advice.ZoomIn ? 1 : g.Advice == Advice.ZoomOut ? -1 : 0, heading, 0, style);
    }

    [Theory]
    [InlineData(0)]
    [InlineData(1)]
    public void FliesToADestination(byte style)
    {
        var c = new Computer(1, true);
        bool arrived = false;
        for (int i = 0; i < 60 * World.TicksPerSecond && !arrived; i++)
        {
            c.Step(Follow(c.World, c.Me, style));
            arrived = c.World.TakeEvents().OfType<Arrived>().Any();
        }
        Assert.True(arrived);
        Assert.InRange(c.Me.State.View.Width, Places.All[1].Width * 0.3, Places.All[1].Width * 1.5);
    }

    [Fact]
    public void SavedWorldIsIdentical()
    {
        var c = new Computer(1, true);
        for (int i = 0; i < 200; i++) c.Step(Follow(c.World, c.Me, 1) with { Buttons = i == 5 ? Buttons.Next : 0 });
        var saved = Bytes(c.World.Write);
        var copy = new World(new Explore());
        copy.Read(Reader(saved));
        Assert.Equal(saved, Bytes(copy.Write));
        Assert.Equal(c.Me.State.View, copy.Find(1)!.State.View); // exact, whatever the depth
    }

    /// <summary>
    /// Two computers exchange nothing but bytes, late by some ticks. Each flies its own drone at its own
    /// scale; the host runs the rules, here a jump that the guest asked for.
    /// </summary>
    [Fact]
    public void TwoComputersAgree()
    {
        const int delay = 6;
        var host = new Computer(1, true);
        var guest = new Computer(2, false);
        host.World.Add(2, "Player 2", null);
        var toHost = new Queue<(PilotInput Input, byte[] Drone)>();
        var toGuest = new Queue<byte[]>();
        int jumps = 0;
        void Tick(PilotInput hostInput, PilotInput guestInput)
        {
            guest.Step(guestInput);
            toHost.Enqueue((guestInput, Bytes(w => World.WriteDrone(w, guest.Me))));
            if (toHost.Count > delay)
            {
                var (input, drone) = toHost.Dequeue();
                host.World.ReadDrone(Reader(drone), host.World.Find(2)!);
                host.Step(hostInput, (2, PilotInput.Read(Reader(Bytes(input.Write)))));
            }
            else host.Step(hostInput);
            toGuest.Enqueue(Bytes(host.World.Write));
            if (toGuest.Count > delay) guest.World.Read(Reader(toGuest.Dequeue()));
            jumps = guest.Me.State.Jumps;
        }

        var hover = new PilotInput(0, 0, 0, 0, 0, 0);
        for (int i = 0; i < 60; i++) Tick(hover with { Zoom = 1, Forward = 0.5f }, hover with { Forward = 1 });
        int before = jumps;
        Tick(hover, hover with { Buttons = Buttons.Action }); // to the seahorse valley
        for (int i = 0; i < 120; i++) Tick(hover, hover);

        Assert.Equal(before + 1, jumps);
        Assert.Equal(Places.All[1].Width, guest.Me.State.View.Width);
        // Seen a few ticks late, so not quite equal while a drone still coasts to a halt
        static double Apart(Player a, Player b) => a.State.View.OffsetTo(b.State.View.Point).Magnitude;
        Assert.InRange(Apart(guest.Me, host.World.Find(2)!), 0, 0.1);
        Assert.InRange(Apart(host.Me, guest.World.Find(1)!), 0, 0.1);
        Assert.NotEqual(host.Me.State.View.Width, guest.Me.State.View.Width);

        host.World.Remove(1);
        for (int i = 0; i < 10; i++) Tick(hover, hover);
        Assert.Null(guest.World.Find(1));
    }

    [Fact]
    public void RejectsDamagedData()
    {
        var c = new Computer(1, true);
        c.Step(new PilotInput(float.NaN, 9, 0, 0, float.PositiveInfinity, 0, 200));
        Assert.True(float.IsFinite(c.Me.State.Velocity.Length()));
        var good = Bytes(c.World.Write);
        var random = new Random(5);
        for (int i = 0; i < 2000; i++)
        {
            var bad = (byte[])good.Clone();
            bad[random.Next(bad.Length)] = (byte)random.Next(256);
            var world = new World(new Explore());
            try { world.Read(Reader(bad[..random.Next(1, bad.Length + 1)])); }
            catch (Exception e) when (e is IOException or InvalidDataException) { }
            Assert.All(world.Players, p => Assert.True(float.IsFinite(p.State.Y)));
        }
    }

    [Fact]
    public void ClockLosesNoTime()
    {
        var clock = new TickClock();
        int ticks = 0;
        for (int i = 0; i < 1440; i++)
        {
            ticks += clock.Advance(1 / 144.0);
            Assert.InRange(clock.Fraction, 0, 1);
        }
        Assert.InRange(ticks, 599, 600);
        Assert.InRange(clock.Advance(30), 1, 6); // a pause is not caught up
    }

    [Fact]
    public void DisplayBlendsBetweenTicksButNotAcrossJumps()
    {
        var a = new DroneState { View = new Viewpoint(Places.All[8].Center, 1e-20), Heading = 3.1f };
        var b = a with { View = a.View.Move(2, 0).Zoom(0.25), Y = 4, Heading = -3.1f };
        var mid = DroneState.Between(a, b, 0.5f);
        Assert.Equal(1, a.View.OffsetTo(mid.View.Point).Real, 1e-6);
        Assert.Equal(0.5e-20, mid.View.Width, 1e-26);
        Assert.Equal(2, mid.Y);
        Assert.InRange(Math.Abs(mid.Heading), 3.1, 3.2); // the short way round
        b.Jumps++;
        Assert.Equal(b.View, DroneState.Between(a, b, 0.5f).View);
    }
}
