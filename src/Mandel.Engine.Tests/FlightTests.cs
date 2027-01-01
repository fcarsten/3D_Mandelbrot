using System.Numerics;
using Mandel.Core;
using Mandel.Engine;
using Xunit;

/// <summary>Ground with a simple shape, tied to the plane so that it scales with the zoom.</summary>
file sealed class TestGround(Func<double, double, double> height, Viewpoint origin) : IGround
{
    public bool Known = true, Coast = true;
    public bool Covers(Viewpoint view) => Known;
    public bool CoastInReach(Viewpoint view) => Coast;
    public float Land(Viewpoint view, float x, float z) => Height(view, x, z);

    public float Height(Viewpoint view, float x, float z)
    {
        double scale = view.Unit / origin.Unit;
        var o = origin.OffsetTo(view.Point);
        return (float)(height(o.Real + x * scale, o.Imaginary + z * scale) / scale);
    }
}

public class FlightTests
{
    private static readonly Viewpoint Home = new(Places.All[1].Center, 1e-2);
    private static readonly Rules Plain = Rules.Default with { Water = 0, Flatten = 0 };
    private const byte Calm = 0, Sport = 1;

    private static DroneState Start(float height = 10) => new() { View = Home, Chosen = height, Land = float.NaN };

    private static DroneState Fly(DroneState s, PilotInput input, IGround ground, double seconds, Action<DroneState, float>? check = null)
    {
        for (int i = 0; i < seconds * World.TicksPerSecond; i++)
        {
            s = Flight.Step(s, input, ground, Plain, ZoomRange.Free, out float impact);
            Assert.True(float.IsFinite(s.Y) && float.IsFinite(s.Velocity.LengthSquared()));
            check?.Invoke(s, impact);
        }
        return s;
    }

    private static PilotInput Input(float forward = 0, float climb = 0, float zoom = 0, byte style = Calm) => new(forward, 0, climb, zoom, 0, 0, style);

    private static double Moved(DroneState s) => Home.OffsetTo(s.View.Point).Magnitude;

    [Theory]
    [InlineData(Calm)]
    [InlineData(Sport)]
    public void ReachesTopSpeedAndStops(byte style)
    {
        var ground = new TestGround((_, _) => 0, Home);
        var s = Fly(Start(), Input(forward: 1, style: style), ground, 6);
        float expected = FlightStyle.All[style].Speed * (1 + 10 / 30f);
        Assert.InRange(-s.Velocity.Z, expected * 0.97f, expected * 1.01f); // heading 0 looks towards -z
        Assert.Equal(10, s.Y, 1e-3f);
        s = Fly(s, Input(style: style), ground, 6);
        Assert.InRange(s.Velocity.Length(), 0, 0.2f);
    }

    [Theory]
    [InlineData(Calm, Craft.Small)]
    [InlineData(Sport, Craft.Small)]
    [InlineData(Calm, Craft.Large)]
    [InlineData(Sport, Craft.Large)]
    public void LandsStandsAndTakesOff(byte style, byte craft)
    {
        float stand = Craft.All[craft].Stand;
        // A gentle slope with small bumps
        var ground = new TestGround((x, z) => 20 + 0.3 * x + 0.05 * Math.Sin(z * 4), Home);
        float above = 10, step = 0;
        void Smooth(DroneState s, float _)
        {
            float now = s.Y - ground.Height(s.View, 0, 0);
            Assert.True(now - above < Math.Max(step, 0) + 0.1f, $"leaps from {above} to {now}");
            step = now - above;
            Assert.True(now > stand * 0.7f);
            above = now;
        }
        var s = Fly(Start(), Input(climb: -1, style: style) with { CraftId = craft }, ground, 8, Smooth);
        Assert.Equal(FlightPhase.Landed, s.Phase);
        Assert.InRange(above, stand - 0.01f, stand + 0.1f);
        Assert.Equal(0.3f, s.Slope.X, 0.02f);
        Assert.Equal(0, s.Velocity.Length());

        // Looking around does not turn the body, and nothing moves it.
        var stood = s;
        s = Fly(s, new PilotInput(0, 0, -1, 0, 1.5f, 0, style, CraftId: craft), ground, 2, Smooth);
        Assert.Equal(stood.View, s.View);
        Assert.Equal(0, s.Heading + s.Twist, 1e-3f);

        var climbing = Fly(s, new PilotInput(0, 0, 1, 0, 1.5f, 0, style, CraftId: craft), ground, 2, Smooth);
        Assert.Equal(FlightPhase.Flying, climbing.Phase);
        Assert.True(above > 2);
        Assert.Equal(0, climbing.Sunk);
        Assert.InRange(climbing.Twist, -0.1f, 0.1f); // the body has turned to where the pilot looks

        (above, step) = (s.Y - ground.Height(s.View, 0, 0), 0);
        var away = Fly(s, new PilotInput(1, 0, 0, 0, 1.5f, 0, style, CraftId: craft), ground, 2, Smooth);
        Assert.Equal(FlightPhase.Flying, away.Phase);
        Assert.True(Moved(away) > 5);
    }

    [Theory]
    [InlineData(Calm)]
    [InlineData(Sport)]
    public void DoesNotLandOnWaterOrSteepGround(byte style)
    {
        void Flying(DroneState s, float _) => Assert.Equal(FlightPhase.Flying, s.Phase);
        var s = Fly(Start(), Input(climb: -1, style: style), new TestGround((_, _) => -3, Home), 8, Flying);
        Assert.Equal(LandingStop.Water, s.LandingStop);
        Assert.Equal(LandingStop.None, Fly(s, Input(style: style), new TestGround((_, _) => -3, Home), 0.1).LandingStop);
        s = Fly(Start(), Input(climb: -1, style: style), new TestGround((x, _) => 500 + 1.5 * x, Home), 8, Flying);
        if (style == Calm) Assert.Equal(LandingStop.TooSteep, s.LandingStop); // sport slides down the slope
    }

    [Theory]
    [InlineData(Calm, true)]
    [InlineData(Calm, false)]
    [InlineData(Sport, true)]
    [InlineData(Sport, false)]
    public void ChangesTheCraftWithoutLeaping(byte style, bool landed)
    {
        var ground = new TestGround((x, _) => 5 + 0.1 * x, Home);
        var input = Input(style: style);
        var s = landed ? Fly(Start(), Input(climb: -1, style: style), ground, 8) : Fly(Start(Craft.All[0].Clearance), input, ground, 2);
        foreach (byte craft in (byte[])[Craft.Large, Craft.Small])
        {
            float y = s.Y;
            s = Fly(s, input with { CraftId = craft }, ground, 3, (d, _) =>
            {
                Assert.InRange(d.Y - y, -0.17f, 0.17f);
                y = d.Y;
            });
            Assert.Equal(craft, s.CraftId);
            Assert.Equal(landed ? FlightPhase.Landed : FlightPhase.Flying, s.Phase);
            float above = s.Y - ground.Height(s.View, 0, 0);
            if (landed) Assert.Equal(Craft.All[craft].Stand, above, 0.02f);
            else Assert.True(above >= Craft.All[craft].Clearance - 0.01f);
        }
    }

    [Fact]
    public void GamesDecideAboutTheCraft()
    {
        foreach (var (game, expected) in new (GameMode, byte)[] { (new Mandel.Games.Explore(), Craft.Large), (new Mandel.Games.Roam(), Craft.Small), (new Mandel.Games.Descent(), Craft.Small) })
        {
            var world = new World(game) { Rules = Plain };
            var p = world.Add(1, "A", new TestGround((_, _) => 0, Home));
            world.Step(new Dictionary<int, PilotInput> { [1] = Input() with { CraftId = Craft.Large } });
            Assert.Equal(expected, p.State.CraftId);
            using var m = new MemoryStream();
            p.State.Write(new BinaryWriter(m));
            m.Position = 0;
            Assert.Equal(p.State, DroneState.Read(new BinaryReader(m)));
        }
    }

    [Fact]
    public void DoesNotLandWhileMovingOrWithoutWantingTo()
    {
        void Flying(DroneState s, float _) => Assert.Equal(FlightPhase.Flying, s.Phase);
        var ground = new TestGround((_, _) => 5, Home);
        var s = Fly(Start(), Input(forward: 1, climb: -1), ground, 5, Flying);
        Fly(Start(Craft.All[0].Clearance), Input(), ground, 5, Flying);
        s = Fly(Start(), Input(climb: -1, style: FlightStyle.Ground), ground, 5, Flying);
    }

    [Fact]
    public void StandsWhileTheLandChangesWithTheZoom()
    {
        var ground = new TestGround((x, z) => 3 + 0.2 * x, Home);
        var s = Fly(Start(), Input(climb: -1), ground, 8);
        s = Fly(s, Input(zoom: 1), ground, 2, (d, _) =>
            Assert.InRange(d.Y - ground.Height(d.View, 0, 0), Craft.All[0].Stand * 0.5f, Craft.All[0].Clearance));
        Assert.Equal(FlightPhase.Landed, s.Phase);
        // Now the land sinks into the sea.
        s = Fly(s, Input(), new TestGround((_, _) => -1, Home), 1);
        Assert.Equal(FlightPhase.Flying, s.Phase);
        Assert.True(s.Y > Craft.All[0].Clearance * 0.9f);
    }

    [Fact]
    public void GroundStyleStaysOnTheGround()
    {
        // Hills of 8 units with slopes up to 1.2. Neither climbing nor zooming takes the player off the ground.
        var ground = new TestGround((x, z) => 4 + 4 * Math.Sin(z * 0.3), Home);
        void Near(DroneState s, float _) => Assert.InRange(s.Y - ground.Height(s.View, 0, 0), 0.5f, 2.5f);
        var s = Fly(Start(), Input(forward: 1, climb: 1, style: FlightStyle.Ground), ground, 8, Near);
        Assert.True(Moved(s) > 100);
        s = Fly(s, Input(zoom: 1, style: FlightStyle.Ground), ground, 2, Near);
        Assert.True(s.View.Width < Home.Width / 10);
        Fly(s, Input(zoom: -1, style: FlightStyle.Ground), ground, 2, Near);
    }

    [Fact]
    public void PlateausKeepTheirHeightWhileZooming()
    {
        var rules = Rules.Default with { Plateau = 12, Shape = TerrainShape.Default with { Steepness = 1.5 } };
        var place = Places.All[7].Center;
        var reference = new Reference(place, 5000);
        int inland = 0;
        for (int i = 0; i < 100; i++)
        {
            var offset = Complex.FromPolarCoordinates(3e-3 * (1 + i % 5), i); // seen from the place, in the plane
            float Height(double width)
            {
                var view = new Viewpoint(place, width);
                var at = offset / view.Unit;
                return new ComputedGround(view, () => rules).Height(view, (float)at.Real, (float)at.Imaginary);
            }
            if (reference.Sample(offset, 1e-5, 5000).D < 64) continue; // close to the shore, land still rises
            inland++;
            Assert.InRange(Height(1e-5) - Height(1e-3), -3, 3); // 100 times larger, but not higher
        }
        Assert.True(inland > 20);
    }

    [Theory]
    [InlineData(Calm, false)]
    [InlineData(Sport, false)]
    [InlineData(FlightStyle.Ground, false)]
    [InlineData(Calm, true)]
    [InlineData(Sport, true)]
    [InlineData(FlightStyle.Ground, true)]
    public void StaysInsideTheTunnels(byte style, bool solid)
    {
        var rules = Rules.Default with { Cave = 9, Solid = solid, Shape = TerrainShape.Default with { Steepness = 1 } };
        double travelled = 0;
        int leaps = 0;
        var sum = new Lock();
        Parallel.For(1, 5, place =>
        {
            var start = StartPoint.Facing(Places.All[place], rules);
            double way = 0;
            var ground = new ComputedGround(start.View, () => rules);
            var s = new DroneState { View = start.View, Chosen = start.Height, Land = float.NaN };
            for (int i = 0; i < 20 * World.TicksPerSecond; i++)
            {
                float time = i * World.TickSeconds, zoom = (time % 8) switch { < 2 => 0, < 4 => 1, < 6 => 0, _ => -1 };
                var before = s.View;
                s = Flight.Step(s, new PilotInput(1, 0, MathF.Sin(time), zoom, start.Heading + time * 0.7f, 0, style), ground, rules, ZoomRange.Free, out _);
                float top = ground.Height(s.View, 0, 0);
                Assert.True(top > 1.5f && s.Y >= 0.5f && s.Y <= top - 0.5f, $"place {place}, {time:0.0} s: height {s.Y}, ceiling {top}");
                double moved = before.OffsetTo(s.View.Point).Magnitude;
                way += moved;
                if (moved > 2 && i > 0) Interlocked.Increment(ref leaps);
            }
            lock (sum) travelled += way;
        });
        Assert.True(travelled > 4 * 60, $"stuck: only {travelled:0} units");
        Assert.True(leaps < 10, $"{leaps} leaps");
    }

    [Theory]
    [InlineData(Calm)]
    [InlineData(Sport)]
    [InlineData(FlightStyle.Ground)]
    public void PassesThroughWallsAndReturnsToATunnel(byte style)
    {
        var rules = Rules.Default with { Cave = 9, Solid = true, Shape = TerrainShape.Default with { Steepness = 1 } };
        int escapes = 0;
        Parallel.For(1, 5, place =>
        {
            var start = StartPoint.Facing(Places.All[place], rules);
            var ground = new ComputedGround(start.View, () => rules);
            for (int way = 0; way < 6; way++)
            {
                var s = new DroneState { View = start.View, Chosen = start.Height, Land = float.NaN };
                var input = new PilotInput(1, 0, 0, 0, way * MathF.Tau / 6, 0, style, Buttons.Ghost);
                var from = s.View;
                float expected = 0;
                for (int i = 0; i < 300 && !(i > 120 && ground.Height(s.View, 0, 0) < -1); i++)
                {
                    s = Flight.Step(s, input, ground, rules, ZoomRange.Free, out float impact);
                    expected += new Vector2(s.Velocity.X, s.Velocity.Z).Length() * World.TickSeconds;
                    Assert.True(impact == 0 && s.Y >= 0.5f);
                }
                Assert.Equal(expected, from.OffsetTo(s.View.Point).Magnitude, 0.5); // straight on, nothing stopped it
                if (ground.Height(s.View, 0, 0) >= 0) continue;
                for (int i = 0; i < 3; i++) s = Flight.Step(s, input with { Forward = 0, Buttons = 0 }, ground, rules, ZoomRange.Free, out _);
                float top = ground.Height(s.View, 0, 0);
                Assert.True(top > 1.5f && s.Y >= 0.5f && s.Y <= top - 0.5f, $"place {place}, way {way}: height {s.Y}, ceiling {top}");
                Interlocked.Increment(ref escapes);
            }
        });
        Assert.True(escapes >= 6, $"only {escapes} ended in rock");
    }

    [Fact]
    public void SportCoastsFurtherThanCalm()
    {
        var ground = new TestGround((_, _) => 0, Home);
        double Coast(byte style)
        {
            var s = Fly(Start(), Input(forward: 1, style: style), ground, 5);
            double at = Moved(s), speed = s.Velocity.Length();
            return (Moved(Fly(s, Input(style: style), ground, 5)) - at) / speed; // in seconds of flight
        }
        Assert.True(Coast(Sport) > 1.5 * Coast(Calm));
    }

    [Fact]
    public void CalmClimbsOverHills()
    {
        // Hills of 8 units with slopes up to 1.2
        var ground = new TestGround((_, z) => 4 - 4 * Math.Cos(z * 0.3), Home);
        Fly(Start(3), Input(forward: 1), ground, 10, (s, impact) =>
        {
            Assert.Equal(0, impact);
            Assert.True(s.Y >= ground.Height(s.View, 0, 0) + Craft.All[0].Clearance - 1e-3f);
        });
    }

    [Fact]
    public void SportFliesLevelAndHitsWalls()
    {
        var ground = new TestGround((_, z) => 15 * (1 + Math.Tanh((-z - 60) / 3)), Home);
        float hardest = 0;
        var s = Fly(Start(), Input(forward: 1, style: Sport), ground, 1.5, (s, _) => Assert.Equal(10, s.Y, 0.01f));
        Assert.InRange(Moved(s), 20, 50);
        Fly(s, Input(forward: 1, style: Sport), ground, 4, (s, impact) =>
        {
            hardest = Math.Max(hardest, impact);
            Assert.True(s.Y >= ground.Height(s.View, 0, 0) + Craft.All[0].Clearance - 1e-3f);
        });
        Assert.InRange(hardest, 5, 60);
    }

    /// <summary>Land below grows with the zoom; the height above it must not shrink.</summary>
    [Theory]
    [InlineData(Calm)]
    [InlineData(Sport)]
    public void ZoomingKeepsTheHeightAboveLand(byte style)
    {
        var ground = new TestGround((_, _) => 2, Home);
        var s = Fly(Start(), Input(style: style), ground, 1);
        Assert.Equal(12, s.Y, 1e-3f);
        s = Fly(s, Input(zoom: 1, style: style), ground, 3);
        Assert.InRange(s.View.Width / Home.Width, 0.05, 0.2);
        s = Fly(s, Input(style: style), ground, 3);
        Assert.Equal(10, s.Y - ground.Height(s.View, 0, 0), 0.05f);
    }

    [Fact]
    public void ChangingStyleDoesNotJump()
    {
        var ground = new TestGround((x, z) => 3 + 2 * Math.Sin(z * 0.2), Home);
        var s = Start(2);
        for (int i = 0; i < 20; i++)
        {
            float before = s.Y;
            if (i > 0) before = Fly(s, Input(forward: 1, style: s.Style), ground, 0.01).Y;
            byte style = (byte)(i % 2);
            var next = Fly(s, Input(forward: 1, style: style), ground, 0.01);
            if (i > 0) Assert.InRange(Math.Abs(next.Y - before), 0, 0.6f);
            s = Fly(next, Input(forward: 1, style: style), ground, 0.7);
        }
    }

    [Theory]
    [InlineData(1, -1, 1)]    // forwards, turning right: leans right
    [InlineData(1, 1, -1)]
    [InlineData(-1, -1, -1)]  // backwards: the other way
    [InlineData(0, -1, 0)]    // turning on the spot: level
    [InlineData(1, 0, 0)]
    public void BanksIntoTurns(float forward, float turn, float lean)
    {
        var ground = new TestGround((_, _) => 0, Home);
        for (byte style = Calm; style <= Sport; style++)
        {
            var s = Fly(Start(), Input(forward, style: style), ground, 4);
            for (int i = 0; i < 60; i++)
            {
                float heading = s.Heading + turn * FlightStyle.All[style].TurnSpeed * World.TickSeconds;
                s = Fly(s, Input(forward, style: style) with { Heading = heading }, ground, World.TickSeconds);
            }
            Assert.Equal(lean, Math.Sign(MathF.Round(s.Lean, 1)));
            if (lean != 0) Assert.InRange(Math.Abs(s.Lean), 0.3f, 1);
            Assert.Equal(0, Fly(s, Input(forward, style: style) with { Heading = s.Heading }, ground, 2).Lean, 0.01f);
        }
    }

    [Theory]
    [InlineData(1)]
    [InlineData(-1)]
    public void SportCarvesThroughTurns(float turn)
    {
        var ground = new TestGround((_, _) => 0, Home);
        var s = Fly(Start(), Input(1, style: Sport), ground, 5);
        float speed = s.Velocity.Length();
        for (int i = 0; i < 90; i++)
        {
            float heading = s.Heading + turn * FlightStyle.All[Sport].TurnSpeed * World.TickSeconds;
            s = Fly(s, Input(1, style: Sport) with { Heading = heading }, ground, World.TickSeconds);
        }
        var flat = new Vector2(s.Velocity.X, s.Velocity.Z);
        double slip = Math.Acos(Vector2.Dot(Vector2.Normalize(flat), s.Forward)) * 180 / Math.PI;
        Assert.InRange(slip, 0, 20);
        Assert.InRange(flat.Length() / speed, 0.9f, 1.01f);
    }

    /// <summary>Low above a high hill, then zooming out until the hill is gone.</summary>
    [Theory]
    [InlineData(Calm)]
    [InlineData(Sport)]
    public void ZoomingOutDoesNotSinkIntoTheMist(byte style)
    {
        var ground = new TestGround((_, _) => 40, Home);
        var s = Fly(Start(3), Input(style: style), ground, 1);
        Assert.Equal(43, s.Y, 1e-3f);
        s = Fly(s, Input(zoom: -1, style: style), ground, 5);
        Assert.InRange(ground.Height(s.View, 0, 0), 0, 1.5f);
        s = Fly(s, Input(style: style), ground, 3);
        Assert.InRange(s.Y, Plain.SafeHeight - 0.5f, Plain.SafeHeight + 1);

        // Whoever flies low by choice stays low.
        s = Fly(Start(3), Input(style: style), ground = new TestGround((_, _) => 0, Home), 1);
        Assert.Equal(3, Fly(s, Input(zoom: -1, style: style), ground, 3).Y, 0.01f);
    }

    [Fact]
    public void ZoomStopsForAReason()
    {
        var ground = new TestGround((_, _) => 0, Home);
        var zoom = Input(zoom: 1);
        Assert.Equal(ZoomStop.NotAllowed, Flight.Step(Start(), zoom, ground, Plain, new ZoomRange(Home.Width, Home.Width), out _).ZoomStop);
        ground.Coast = false;
        var s = Flight.Step(Start(), zoom, ground, Plain, ZoomRange.Free, out _);
        Assert.Equal((ZoomStop.NothingFiner, Home.Width), (s.ZoomStop, s.View.Width));
        ground.Coast = true;
        s = Start() with { View = Home with { Width = Viewpoint.MinWidth } };
        Assert.Equal(ZoomStop.Deepest, Flight.Step(s, zoom, ground, Plain, ZoomRange.Free, out _).ZoomStop);
        ground.Coast = false; // out needs no coast
        Assert.True(Flight.Step(Start(), Input(zoom: -1), ground, Plain, ZoomRange.Free, out _).View.Width > Home.Width);
        // Allowed scales are reached exactly
        s = Start();
        ground.Coast = true;
        for (int i = 0; i < 200; i++) s = Flight.Step(s, zoom, ground, Plain, new ZoomRange(Home.Width / 3, Home.Width), out _);
        Assert.Equal(Home.Width / 3, s.View.Width);
    }

    [Fact]
    public void WaitsForUnknownGround()
    {
        var ground = new TestGround((_, _) => 5, Home) { Known = false };
        var s = Fly(Start(), Input(), ground, 1);
        Assert.True(float.IsNaN(s.Land));
        ground.Known = true;
        Assert.Equal(15, Fly(s, Input(), ground, 0.1).Y, 1e-3f);
    }
}
