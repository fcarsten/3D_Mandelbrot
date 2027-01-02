using Godot;
using Mandel.Core;
using Mandel.Engine;
using Mandel.Games;
using MandelbrotFlyer.Engine;

namespace MandelbrotFlyer.Testing;

/// <summary>
/// Unattended runs: "shot=&lt;folder&gt;" captures every place and look, "plants=&lt;folder&gt;" plants from close by, "sun=&lt;folder&gt;" eight times of day, "day" looks for sudden changes of light during a day, "stay" checks that none vanish while flying, "unfold=<folder>" that the change between simple and detailed trees cannot be seen, "dive=&lt;folder&gt;" flies from the full
/// set to 10^12x, "mist=&lt;folder&gt;"
/// captures mist settings, "smooth" looks for sudden changes of the picture while zooming, "steps=&lt;folder&gt;" captures one place at three zoom steps, "low=&lt;folder&gt;" does a shorter one
/// from the seahorse valley, "deep=&lt;folder&gt;" one to the zoom limit, "sync=&lt;seed&gt;" compares drawn and collision heights after
/// random actions, "trip=&lt;folder&gt;" and "sporttrip=&lt;folder&gt;" fly to a spiral and back using only the
/// controls and the display, "descent=&lt;folder&gt;" lets a bot play Descent, "turn=&lt;folder&gt;" captures
/// right turns, "land=&lt;folder&gt;" lands on flat and sloping ground and on water, and looks at the legs, "players=&lt;folder&gt;" captures drones of other players at other scales. An exception fails the run.
/// </summary>
public abstract class AutoTest(Main main)
{
    protected Main Main { get; } = main;

    /// <summary>What to fly, if the game leaves the choice.</summary>
    public byte CraftId { get; set; }

    /// <summary>Game to run the test in.</summary>
    public virtual string Game => "explore";

    /// <summary>True if the test presses keys. Otherwise all are ignored, so that nobody disturbs it.</summary>
    public virtual bool TakesKeys => false;

    /// <summary>Replaces the pilot.</summary>
    public virtual PilotInput NextInput() => new(0, 0, 0, 0, Main.Pilot.Heading, Main.Pilot.Pitch);

    public abstract void AfterFrame(double delta);

    public static AutoTest? Create(Main main, string[] args)
    {
        foreach (var a in args)
        {
            if (a.StartsWith("shot=")) return new Shots(main, a[5..]);
            if (a.StartsWith("sun=")) return new Sun(main, a[4..]);
            if (a == "day") return new Day(main);
            if (a == "steady") return new Steady(main);
            if (a == "stay") return new Stay(main);
            if (a.StartsWith("panel=")) return new PanelRun(main, a[6..]);
            if (a.StartsWith("levels=")) return new Levels(main, a[7..]);
            if (a == "quit") return new QuitRun(main);
            if (a.StartsWith("screen=")) return new ScreenRun(main, a[7..]);
            if (a.StartsWith("unfold=")) return new Unfold(main, a[7..]);
            if (a.StartsWith("plants=")) return new Plants(main, a[7..], args.Contains("bare"));
            if (a.StartsWith("capture=")) return new CaptureRun(main, a[8..]);
            if (a.StartsWith("dive=")) return new Dive(main, a[5..]);
            if (a.StartsWith("mist=")) return new Mist(main, a[5..]);
            if (a == "smooth") return new Smooth(main);
            if (a.StartsWith("steps=")) return new Steps(main, a[6..]);
            if (a.StartsWith("low=")) return new Dive(main, a[4..], 1, 1e-8);
            if (a.StartsWith("deep=")) return new Dive(main, a[5..], 9, Viewpoint.MinWidth * 1.01);
            if (a.StartsWith("trip=")) return new Trip(main, a[5..], 0);
            if (a.StartsWith("sporttrip=")) return new Trip(main, a[10..], 1);
            if (a.StartsWith("courier=")) return new CourierRun(main, a[8..]);
            if (a.StartsWith("descent=")) return new DescentRun(main, a[8..]);
            if (a.StartsWith("cycle=")) return new Cycle(main, a[6..]);
            if (a.StartsWith("land=")) return new LandRun(main, a[5..]);
            if (a.StartsWith("pictures=")) return new PictureRun(main, a[9..]);
            if (a.StartsWith("cockpit=")) return new CockpitRun(main, a[8..]);
            if (a.StartsWith("turn=")) return new Turn(main, a[5..]);
            if (a.StartsWith("players=")) return new Players(main, a[8..]);
            if (a.StartsWith("materials=")) return new Materials(main, a[10..]);
            if (a.StartsWith("replay=")) return new Replay(main, a[7..], args);
            if (a.StartsWith("map=")) return new MapRun(main, a[4..], args.Contains("flat"));
            if (a.StartsWith("tunnel=")) return new TunnelRun(main, a[7..]);
            if (a.StartsWith("walls=")) return new WallRun(main, a[6..]);
            if (a.StartsWith("roam=")) return new RoamRun(main, a[5..]);
            if (a.StartsWith("sync=")) return new Sync(main, int.Parse(a[5..]));
        }
        return null;
    }

    /// <summary>Jumps to a place and hides everything but the land.</summary>
    protected void GoTo(int place)
    {
        Main.World.Place(Main.Me, StartPoint.Facing(Places.All[place], Main.World.Rules));
        Main.Pilot.Cockpit = true;
    }

    /// <summary>Moves or zooms at once, without the pilot.</summary>
    protected void Shift(Func<Viewpoint, Viewpoint> change)
    {
        // Only the view: heights must go on blending from tick to tick.
        Main.Me.State.View = Main.Me.Previous.View = change(Main.Me.State.View);
    }

    protected Viewpoint View => Main.Shown.View;

    protected void Quit(bool ok) => Main.GetTree().Quit(ok ? 0 : 1);

    protected void Save(string path) => Main.GetViewport().GetTexture().GetImage().SavePng(path);

    protected static string Summary(List<double> ms)
    {
        ms.Sort();
        return $"median {ms[ms.Count / 2]:0.0} ms, 99% {ms[ms.Count * 99 / 100]:0.0} ms, worst {ms[^1]:0.0} ms";
    }

    protected bool Check(string name)
    {
        float water = Main.Tuning.Ridge ? float.MinValue : (float)Main.Tuning.Water.Value;
        var (worst, invalid, outside) = Main.Terrain.CheckHeights(Random, water);
        bool ok = worst < 0.15f && invalid == 0 && !outside;
        GD.Print($"{(ok ? "ok  " : "FAIL")} {name}: width {View.Width:0.0e+0}, height mismatch {worst:0.000}, "
            + $"invalid {invalid}{(outside ? ", outside drawing bounds" : "")}");
        return ok;
    }

    protected Random Random { get; init; } = new(7);

    private sealed class Shots(Main main, string folder) : AutoTest(main)
    {
        private int _index = -1, _settled;
        private readonly List<double> _times = [];

        public override void AfterFrame(double delta)
        {
            int places = Places.All.Count;
            var viewport = Main.GetViewport().GetViewportRid();
            RenderingServer.ViewportSetMeasureRenderTime(viewport, true); // the frame time is capped by the monitor
            if (_index >= 0)
            {
                if (Main.Terrain.Busy) return;
                if (++_settled > 15) _times.Add(RenderingServer.ViewportGetMeasuredRenderTimeGpu(viewport));
                if (_settled < 45) return;
                string name = _index < places ? $"place{_index:00}" : $"look{_index - places}";
                GD.Print($"{name} {Places.All[Math.Min(_index, places) % places].Name}, {Look.All[Main.Tuning.Look].Name}: GPU {Summary(_times)}");
                Save($"{folder}/{name}.png");
            }
            Main.ShowOverlay(false);
            _index++;
            _settled = 0;
            _times.Clear();
            if (_index >= places + Look.All.Length)
            {
                Quit(true);
                return;
            }
            Main.Tuning.Look = Math.Max(0, _index - places);
            Main.Tuning.Ridge = _index == places; // the first look also serves as the ridge check
            Main.ApplyTuning();
            GoTo(_index < places ? _index : 1);
        }
    }

    /// <summary>A whole day: the picture must change gradually, and the running clock must not cost much.</summary>
    private sealed class Day(Main main) : AutoTest(main)
    {
        private const double Step = 0.05, Seconds = 5;
        private readonly List<double> _times = [], _work = [];
        private readonly List<(double Hour, Color Sky, Color Land)> _seen = [];
        private double _elapsed = -1;
        private int _settled;

        public override void AfterFrame(double delta)
        {
            if (_elapsed < 0)
            {
                GoTo(7);
                _elapsed = 0;
                Main.Tuning.DayLength.Value = Seconds / 60;
                Main.Tuning.Headlight.Value = 0;
                return;
            }
            if (Main.Terrain.Busy) return;
            if (_elapsed < Seconds)
            {
                _elapsed += delta;
                _times.Add(delta * 1000);
                _work.Add(Main.Work);
                return;
            }
            Main.ShowOverlay(false);
            Main.Tuning.DayLength.Value = 0;
            if (++_settled > 2)
            {
                _settled = 0;
                var image = Main.GetViewport().GetTexture().GetImage();
                image.Resize(16, 8, Image.Interpolation.Bilinear);
                Color Mean(int from, int to)
                {
                    var sum = new Color(0, 0, 0, 0);
                    for (int y = from; y < to; y++) for (int x = 0; x < 16; x++) sum += image.GetPixel(x, y);
                    return sum / (16 * (to - from));
                }
                _seen.Add((_seen.Count * Step, Mean(0, 3), Mean(5, 8)));
            }
            Main.Tuning.Time.Value = _seen.Count * Step;
            Main.ApplyTuning();
            if (_seen.Count * Step < 24) return;
            GD.Print($"with the clock running: {Summary(_times)}; own work {Summary(_work)}");
            static float Apart(Color a, Color b) => Math.Abs(a.R - b.R) + Math.Abs(a.G - b.G) + Math.Abs(a.B - b.B);
            bool ok = true;
            foreach (var (name, part) in new (string, Func<int, Color>)[] { ("sky", i => _seen[i].Sky), ("land", i => _seen[i].Land) })
            {
                var steps = Enumerable.Range(1, _seen.Count - 1).Select(i => (Hour: _seen[i].Hour, Change: Apart(part(i), part(i - 1)))).ToList();
                // Three minutes of the day may not change the picture by more than this, out of 3.
                var (hour, most) = steps.MaxBy(s => s.Change);
                float darkest = Enumerable.Range(0, _seen.Count).Min(i => part(i).Luminance);
                int when = Enumerable.Range(0, _seen.Count).MinBy(i => part(i).Luminance);
                bool good = most < 0.09f && darkest > 0.03f;
                ok &= good;
                GD.Print($"{(good ? "ok  " : "FAIL")} {name}: largest change {most:0.000} at {hour:0.00} h, darkest {darkest:0.000} at {_seen[when].Hour:0.00} h");
            }
            Quit(ok);
        }
    }

    /// <summary>Captures the sun at several heights, looking towards it and away from it, with GPU times.</summary>
    private sealed class Sun(Main main, string folder) : AutoTest(main)
    {
        private static readonly double[] Times = [12, 15.25, 18.2, 19.1, 19.7, 21, 0, 4.6]; // sunset is at about 19:10
        private static readonly (int Place, double X, double Y)[] Spots = [(0, 25, -20), (7, 0, 0)];
        private readonly List<double> _times = [];
        private int _index = -1, _settled;

        public override void AfterFrame(double delta)
        {
            var viewport = Main.GetViewport().GetViewportRid();
            RenderingServer.ViewportSetMeasureRenderTime(viewport, true);
            if (_index >= 0)
            {
                if (Main.Terrain.Busy) return;
                if (++_settled > 15) _times.Add(RenderingServer.ViewportGetMeasuredRenderTimeGpu(viewport));
                if (_settled < 45) return;
                GD.Print($"sun{_index:00} at {Times[_index / 4]:0.0} h: GPU {Summary(_times)}");
                Save($"{folder}/sun{_index:00}.png");
            }
            Main.ShowOverlay(false);
            (_settled, _index) = (0, _index + 1);
            _times.Clear();
            if (_index >= Times.Length * 4)
            {
                Quit(true);
                return;
            }
            Main.Tuning.Time.Value = Times[_index / 4];
            Main.ApplyTuning();
            var light = Daylight.At(Main.Tuning.Time.Value, (float)Main.Tuning.SunDirection.Value);
            var way = light.ByMoon ? light.Moon : light.Sun;
            float direction = MathF.Atan2(way.X, way.Z);
            var (place, x, y) = Spots[_index / 2 % 2];
            var p = Places.All[place];
            float heading = direction + (_index % 2 == 0 ? MathF.PI : 0); // towards the sun or moon, then away from it
            Main.World.Place(Main.Me, new StartPoint(new Viewpoint(p.Center, p.Width).Move(x, y), 8, heading, 0.12f));
            Main.Pilot.Cockpit = true;
        }
    }

    /// <summary>Flies past plants in small steps. Each must stay where it is and keep its size until far away.</summary>
    private sealed class Stay(Main main) : AutoTest(main)
    {
        private const int Moves = 45;
        private static readonly string[] Names = ["conifers", "stones", "grass", "broadleaf trees", "bushes", "flowers"];
        private static readonly float[] Full = [4.2f, 1, 0.55f, 4, 0.8f, 0.4f]; // usual sizes
        // Distances within which nothing may change; further away plants shrink to nothing.
        private static readonly float[] Reach = [60, 40, 8, 60, 40, 8];
        // The first crosses zero, where the numbers of the lattice cells start again.
        private static readonly (int Place, double X, double Y, double StepX, double StepY)[] Flights =
            [(0, 2, -20, 1, 0), (0, -30, -58, 0, -1), (0, 30, 20, 1, 1), (1, 0, 0, 1, 0.5), (4, 0, 0, -0.5, 1), (8, 0, 0, 1, 1)];
        private int _flight = -1, _step, _settled;
        private readonly int[] _seen = new int[6], _gone = new int[6], _new = new int[6], _changed = new int[6];
        private bool _ok = true;
        private Dictionary<(int, int, int), List<float>> _last = [];
        private Viewpoint _start;

        public override void AfterFrame(double delta)
        {
            if (_flight >= 0)
            {
                if (Main.Terrain.Busy || ++_settled < 3) return;
                _settled = 0;
                Compare();
                if (++_step < Moves)
                {
                    var (_, _, _, x, y) = Flights[_flight];
                    Shift(v => v.Move(x, y));
                    return;
                }
                for (int i = 0; i < 6; i++)
                {
                    if (_seen[i] == 0) continue;
                    bool ok = _gone[i] + _new[i] + _changed[i] == 0;
                    _ok &= ok;
                    GD.Print($"{(ok ? "ok  " : "FAIL")} flight {_flight}, {Names[i]}: {_seen[i]} seen, {_gone[i]} vanished, {_new[i]} appeared, {_changed[i]} changed their size suddenly");
                }
            }
            if (++_flight >= Flights.Length)
            {
                Quit(_ok);
                return;
            }
            var f = Flights[_flight];
            var p = Places.All[f.Place];
            Main.Scatter.KeepAll = true;
            Main.World.Place(Main.Me, new StartPoint(new Viewpoint(p.Center, p.Width).Move(f.X, f.Y), 10, 0, 0));
            _start = Main.Me.State.View;
            _last = [];
            _step = 0;
            foreach (var a in (int[][])[_seen, _gone, _new, _changed]) Array.Clear(a);
        }

        private void Compare()
        {
            var o = _start.OffsetTo(View.Point);
            var now = new Dictionary<(int, int, int), List<float>>();
            // By place in the plane, in steps of 5 cm; neighbouring steps are looked up, too.
            foreach (var (kind, at, size) in Main.Scatter.ReadBack())
            {
                var k = (kind, Mathf.RoundToInt((at.X + o.Real) * 20), Mathf.RoundToInt((at.Z + o.Imaginary) * 20));
                if (!now.TryGetValue(k, out var here)) now[k] = here = [];
                here.Add(size); // tufts of grass may be this close to each other
            }
            float Away((int, int Y, int Z) k) => new Vector2((float)(k.Y / 20.0 - o.Real), (float)(k.Z / 20.0 - o.Imaginary)).Length();
            static float? Find(Dictionary<(int, int, int), List<float>> all, (int K, int X, int Z) k, float size)
            {
                float? best = null;
                for (int x = -1; x <= 1; x++)
                    for (int z = -1; z <= 1; z++)
                        foreach (float s in all.GetValueOrDefault((k.K, k.X + x, k.Z + z)) ?? [])
                            if (best == null || Math.Abs(s - size) < Math.Abs(best.Value - size)) best = s;
                return best;
            }
            if (_last.Count > 0)
            {
                foreach (var (k, size) in _last.SelectMany(p => p.Value.Select(s => (p.Key, s))))
                {
                    if (Away(k) > Reach[k.Item1] || size < 0.03f) continue;
                    _seen[k.Item1]++;
                    if (Find(now, k, size) is not { } s) _gone[k.Item1]++;
                    else if (Math.Abs(s - size) > 0.2f * Full[k.Item1]) _changed[k.Item1]++;
                }
                foreach (var (k, size) in now.SelectMany(p => p.Value.Select(s => (p.Key, s))))
                    if (Away(k) < Reach[k.Item1] && size >= 0.03f && Find(_last, k, size) == null) _new[k.Item1]++;
            }
            _last = now;
        }
    }

    /// <summary>
    /// Flies over hills near the ground at constant zoom, and measures how much the land ahead changes on approach: how often a place
    /// changes between rock and grass, and how far its height moves as seen from the drone.
    /// </summary>
    private sealed class Steady(Main main) : AutoTest(main)
    {
        private const double Every = 0.5, Long = 36;
        private double _time = -1, _next = 6; // first goes down
        private int _frame, _places, _flips, _looks;
        private BigComplex[] _points = [];
        private (float Height, float Level)[] _before = [];
        private readonly List<float> _moves = [];
        private float _low = 1e9f, _high;

        public override PilotInput NextInput() => _time < 0 ? base.NextInput()
            : new(0.5f, 0, Math.Clamp(3.5f + 2.5f * MathF.Sin((float)_time * 1.2f) - (Main.Shown.Y - Main.Surface(0, 0)), -1, 1), 0, Main.Me.State.Heading, -0.2f);

        public override void AfterFrame(double delta)
        {
            if (_frame++ == 0)
            {
                GoTo(Places.All.Count > 1 ? 1 : 0);
                Shift(v => v with { Width = 3 / 21.4 });
                return;
            }
            if (_time < 0 && (_frame < 40 || Main.Terrain.Busy)) return;
            _time = Math.Max(_time, 0) + delta;
            if (_time < _next || !Main.Terrain.HasGround) return;
            _next += Every;
            var s = Main.Shown;
            _low = Math.Min(_low, s.Y - Main.Surface(0, 0));
            _high = Math.Max(_high, s.Y - Main.Surface(0, 0));
            if (_points.Length > 0)
            {
                var at = _points.Select(p => s.View.OffsetTo(p)).Select(o => new Vector2((float)o.Real, (float)o.Imaginary)).ToArray();
                var now = Main.Terrain.Drawn(at);
                for (int i = 0; i < at.Length; i++)
                {
                    float distance = at[i].Length();
                    if (distance is < 5 or > 60 || Math.Abs(now[i].Height) < 0.6f) continue;
                    _places++;
                    if (Math.Abs(Mathf.SmoothStep(0.62f, 0.78f, now[i].Level) - Mathf.SmoothStep(0.62f, 0.78f, _before[i].Level)) > 0.4f) _flips++;
                    _moves.Add(1000 * Math.Abs(Main.World.Rules.Flattened(now[i].Height, 0) - Main.World.Rules.Flattened(_before[i].Height, 0)) / distance);
                }
            }
            if (_looks++ % 3 == 0) // new places ahead
            {
                var random = new Random(_looks);
                _points = [.. Enumerable.Range(0, 3000).Select(_ =>
                {
                    var way = new Vector2(s.Forward.X, s.Forward.Y).Rotated((random.NextSingle() - 0.5f) * 1.2f) * (10 + 45 * random.NextSingle());
                    return s.View.Move(way.X, way.Y).Point;
                })];
            }
            _before = Main.Terrain.Drawn([.. _points.Select(p => s.View.OffsetTo(p)).Select(o => new Vector2((float)o.Real, (float)o.Imaginary))]);
            if (_time < Long) return;
            _moves.Sort();
            float moved = _moves[_moves.Count * 99 / 100], flips = 1000f * _flips / _places;
            bool ok = flips < 1 && moved < 5;
            GD.Print($"{(ok ? "ok  " : "FAIL")} of 1000 places {flips:0.00} change their material in {Every} s; height moves by up to {moved:0.0} thousandths of the distance (99%), {_moves[_moves.Count * 999 / 1000]:0.0} (99.9%); flown {_low:0.0} to {_high:0.0} above the ground");
            Quit(ok);
        }
    }

    /// <summary>Captures plants, first from above and then from low above the ground, and shores, with GPU times.</summary>
    private sealed class Plants(Main main, string folder, bool bare) : AutoTest(main)
    {
        public static readonly (int Place, double X, double Y, float Heading)[] Spots =
            [(0, 0, 60, 0), (0, 25, -20, 0.6f), (0, -40, -10, 2.5f), (0, 10, 38, 4), (1, 20, 0, 1), (2, 0, -25, 0), (3, 15, 15, 5), (5, -20, 10, 3), (8, 10, 20, 2), (12, 30, 30, 1),
                (0, 25, -20, 0.6f), (1, 20, 0, 1), (12, 30, 30, 1)];
        private const int Shores = 10; // from here on, a look down at the shore
        private readonly List<double> _times = [];
        private int _index = -1, _settled;

        public override void AfterFrame(double delta)
        {
            var viewport = Main.GetViewport().GetViewportRid();
            RenderingServer.ViewportSetMeasureRenderTime(viewport, true);
            if (_index >= 0)
            {
                if (Main.Terrain.Busy) return;
                if (++_settled > 15) _times.Add(RenderingServer.ViewportGetMeasuredRenderTimeGpu(viewport));
                if (_settled < 45) return;
                GD.Print($"plants{_index}: GPU {Summary(_times)}");
                Save($"{folder}/plants{_index}.png");
            }
            Main.ShowOverlay(false);
            (_settled, _index) = (0, _index + 1);
            _times.Clear();
            if (bare) Main.Tuning.Plants.Value = 0;
            if (_index >= Spots.Length)
            {
                Quit(true);
                return;
            }
            var (place, x, y, heading) = Spots[_index];
            var p = Places.All[place];
            bool shore = _index >= Shores;
            Main.World.Place(Main.Me, new StartPoint(new Viewpoint(p.Center, p.Width).Move(x, y), _index == 0 ? 55 : shore ? 2.5f : 4, heading, _index == 0 ? -0.75f : shore ? -0.4f : -0.12f));
            Main.Pilot.Cockpit = true;
        }
    }

    /// <summary>
    /// The detailed shape of trees and bushes has to start out with exactly the look of the simple one, or plants change suddenly on
    /// approach. Compares pictures of both while time stands still, and for comparison with the usual look.
    /// </summary>
    private sealed class Unfold(Main main, string folder) : AutoTest(main)
    {
        private static readonly int[] Looks = [1, 2, 0], Spots = [1, 2, 7, 8]; // of Plants, those with many trees
        private readonly Image[] _images = new Image[3];
        private int _spot = -1, _look, _settled;
        private bool _failed;

        public override void AfterFrame(double delta)
        {
            if (_spot >= 0)
            {
                if (Main.Terrain.Busy || ++_settled < 30) return;
                Godot.Engine.TimeScale = 0; // no wind
                Main.Scatter.Far = Looks[_look];
                if (_settled < 40) return;
                _images[_look] = Main.GetViewport().GetTexture().GetImage();
                Save($"{folder}/unfold{_spot}-{_look}.png");
                _settled = 30;
                if (++_look < 3) return;
                double swap = Changed(_images[0], _images[1]), usual = Changed(_images[0], _images[2]);
                bool ok = swap < 0.001 && usual > 0.01;
                _failed |= !ok;
                GD.Print($"{(ok ? "ok  " : "FAIL")} unfold{_spot}: {swap:P3} of the picture changes with the shape, {usual:P1} between far and near look");
            }
            Godot.Engine.TimeScale = 1;
            Main.Scatter.Far = 0;
            (_look, _settled) = (0, 0);
            if (++_spot >= Spots.Length)
            {
                Quit(!_failed);
                return;
            }
            Main.ShowOverlay(false);
            var (place, x, y, heading) = Plants.Spots[Spots[_spot]];
            var p = Places.All[place];
            Main.World.Place(Main.Me, new StartPoint(new Viewpoint(p.Center, p.Width).Move(x, y), 4, heading, -0.12f));
            Main.Pilot.Cockpit = true;
        }

        private static double Changed(Image a, Image b)
        {
            int changed = 0, all = 0;
            for (int y = 0; y < a.GetHeight(); y += 2)
                for (int x = 0; x < a.GetWidth(); x += 2, all++)
                {
                    Color p = a.GetPixel(x, y), q = b.GetPixel(x, y);
                    if (Math.Abs(p.R - q.R) + Math.Abs(p.G - q.G) + Math.Abs(p.B - q.B) > 0.06f) changed++;
                }
            return (double)changed / all;
        }
    }

    /// <summary>Alt+Enter changes to full screen and back, without the meaning that Enter alone has.</summary>
    private sealed class ScreenRun(Main main, string folder) : AutoTest(main)
    {
        private double _time;
        private int _step, _jumps;
        private bool _ok = true;
        private Vector2I _before;

        public override bool TakesKeys => true;

        public override PilotInput NextInput() => Main.Pilot.Take();

        private static void AltEnter()
        {
            foreach (bool down in (bool[])[true, false])
                Input.ParseInputEvent(new InputEventKey { PhysicalKeycode = Key.Enter, AltPressed = true, Pressed = down });
        }

        public override void AfterFrame(double delta)
        {
            if ((_time += Math.Min(delta, 0.1)) < 2) return;
            _time = 0;
            var window = Main.GetWindow();
            var monitor = DisplayServer.ScreenGetSize(window.CurrentScreen);
            if (_step > 0)
            {
                bool full = _step == 1, ok = Main.Screen.Full == full && window.Size == (full ? monitor : _before) && Main.Me.State.Jumps == _jumps;
                _ok &= ok;
                GD.Print($"{(ok ? "ok  " : "FAIL")} {(full ? "full screen" : "window")}: {window.Size}, screen {monitor}");
                Save($"{folder}/screen{_step}.png");
            }
            else (_before, _jumps) = (window.Size, Main.Me.State.Jumps);
            if (_step++ < 2) AltEnter();
            else Quit(_ok);
        }
    }

    /// <summary>All quality levels: pictures and times of the graphics card, and the choice between them for cards of different speed.</summary>
    private sealed class Levels(Main main, string folder) : AutoTest(main)
    {
        private static readonly int[] Spots = [0, 1, 3, 8]; // of Plants
        private readonly double[,] _gpu = new double[QualityLevel.All.Length, Spots.Length];
        private readonly List<double> _times = [];
        private int _spot, _level = QualityLevel.All.Length, _settled = -1;

        public override void AfterFrame(double delta)
        {
            var id = Main.GetViewport().GetViewportRid();
            RenderingServer.ViewportSetMeasureRenderTime(id, true);
            if (_settled >= 0)
            {
                if (Main.Terrain.Busy) return;
                if (++_settled > 20) _times.Add(RenderingServer.ViewportGetMeasuredRenderTimeGpu(id));
                if (_settled < 60) return;
                _times.Sort();
                _gpu[_level, _spot] = _times[_times.Count / 2];
                Save($"{folder}/level{_spot}-{_level}.png");
            }
            _times.Clear();
            bool move = _settled < 0;
            _settled = 0;
            if (--_level < 0)
            {
                (_level, move) = (QualityLevel.All.Length - 1, true);
                _spot++;
            }
            if (_spot >= Spots.Length)
            {
                Finish();
                return;
            }
            Main.Quality.Choice = _level;
            if (!move) return;
            Main.ShowOverlay(false);
            var (place, x, y, heading) = Plants.Spots[Spots[_spot]];
            var p = Places.All[place];
            Main.World.Place(Main.Me, new StartPoint(new Viewpoint(p.Center, p.Width).Move(x, y), _spot == 0 ? 55 : 4, heading, _spot == 0 ? -0.75f : -0.12f));
            Main.Pilot.Cockpit = true;
        }

        private void Finish()
        {
            int top = QualityLevel.All.Length - 1;
            var mean = Enumerable.Range(0, top + 1).Select(l => Enumerable.Range(0, Spots.Length).Average(s => _gpu[l, s])).ToArray();
            for (int l = 0; l <= top; l++)
                GD.Print($"{QualityLevel.All[l].Name,-8} GPU {mean[l]:0.0} ms: {string.Join(", ", Enumerable.Range(0, Spots.Length).Select(s => $"{_gpu[l, s]:0.0}"))}");
            bool good = true;
            for (int l = 1; l <= top; l++) good &= mean[l] > mean[l - 1];
            // Cards that are slower by a factor, with a screen of 60 Hz
            foreach (double slower in (double[])[0.5, 1, 1.5, 2, 3, 4, 6, 10, 30])
                foreach (int start in (int[])[0, top])
                {
                    int level = start, limit = top, last = 0;
                    for (int i = 0; i < 40; i++)
                    {
                        double gpu = mean[level] * slower;
                        int before = level;
                        (level, limit) = Quality.Next(level, limit, gpu, Math.Max(gpu / 1000, 1 / 60.0));
                        if (level != before) last = i + 1;
                    }
                    bool ok = last < 12 && (mean[level] * slower < 17.6 || level == 0);
                    good &= ok;
                    GD.Print($"{(ok ? "ok  " : "FAIL")} {slower} times slower, from {QualityLevel.All[start].Name}: {QualityLevel.All[level].Name} after {last} steps, {mean[level] * slower:0.0} ms");
                }
            Quit(good);
        }
    }

    /// <summary>The settings must fit into windows of any size, with all sliders within reach of the wheel and none changed by it.</summary>
    private sealed class PanelRun(Main main, string folder) : AutoTest(main)
    {
        private static readonly Vector2I[] Sizes = [new(1280, 720), new(1000, 500), new(1600, 1100)];
        private int _step, _wait;
        private bool _ok = true;

        public override bool TakesKeys => true;

        public override void AfterFrame(double delta)
        {
            if (Main.Terrain.Busy || ++_wait < 10) return;
            _wait = 0;
            var panel = Main.FindChildren("*", "PanelContainer", true, false).OfType<TuningPanel>().First();
            var scroll = panel.FindChildren("*", "ScrollContainer", true, false).OfType<ScrollContainer>().First(s => s.GetChildCount() > 0); // the quality menu has an empty one
            int size = (_step - 1) / 3;
            if (_step == 0)
                foreach (bool down in (bool[])[true, false]) Input.ParseInputEvent(new InputEventKey { PhysicalKeycode = Key.Tab, Pressed = down });
            else if (size >= Sizes.Length)
            {
                // Ridge and valley each keep their own mist, and ridges start without.
                var t = Main.Tuning;
                double valley = t.Mist.Value;
                t.SwitchRidge();
                bool mist = valley > 0 && t.Ridge && t.Mist.Value == 0;
                t.Mist.Value = 0.1;
                t.SwitchRidge();
                mist &= !t.Ridge && t.Mist.Value == valley;
                t.SwitchRidge();
                mist &= t.Mist.Value == 0.1;
                GD.Print($"{(mist ? "ok  " : "FAIL")} mist of ridge and valley");
                _ok &= mist;
                Quit(_ok);
                return;
            }
            else if (_step % 3 == 1) Main.GetWindow().Size = Sizes[size];
            else if (_step % 3 == 2)
            {
                Check(panel, $"{Sizes[size]}");
                Save($"{folder}/panel{size}.png");
                // Over a slider
                var at = scroll.GlobalPosition + new Vector2(230, 60);
                for (int i = 0; i < 60; i++)
                    foreach (bool down in (bool[])[true, false])
                        Main.GetViewport().PushInput(new InputEventMouseButton { ButtonIndex = MouseButton.WheelDown, Pressed = down, Position = at, GlobalPosition = at });
            }
            else
            {
                var last = (Control)scroll.GetChild(0).GetChild(-1);
                bool reached = last.GetGlobalRect().End.Y <= scroll.GetGlobalRect().End.Y + 1, same = Main.Tuning.Sliders.All(s => s == Main.Tuning.Time || s.Value == s.Default);
                _ok &= reached && same;
                GD.Print($"{(reached && same ? "ok  " : "FAIL")} {Sizes[size]}: last slider {(reached ? "reached" : "out of reach")}, values {(same ? "kept" : "changed")}");
                Save($"{folder}/panel{size}-end.png");
                scroll.ScrollVertical = 0;
            }
            _step++;
        }

        private void Check(Control panel, string name)
        {
            var window = Main.GetViewport().GetVisibleRect();
            bool ok = panel.Visible && window.Encloses(panel.GetGlobalRect());
            _ok &= ok;
            GD.Print($"{(ok ? "ok  " : "FAIL")} {name}: panel {panel.GetGlobalRect()} in {window.Size}");
        }
    }

    /// <summary>Esc ends the program only if pressed twice within a few seconds.</summary>
    private sealed class QuitRun(Main main) : AutoTest(main)
    {
        private static readonly double[] Presses = [1, 5, 6]; // seconds
        private double _time;
        private int _pressed;

        public override bool TakesKeys => true;

        public override void AfterFrame(double delta)
        {
            _time += Math.Min(delta, 0.1);
            if (_pressed < Presses.Length && _time > Presses[_pressed])
            {
                if (++_pressed == Presses.Length) GD.Print("ok   still running after Esc twice with a long pause");
                foreach (bool down in (bool[])[true, false]) Input.ParseInputEvent(new InputEventKey { PhysicalKeycode = Key.Escape, Pressed = down });
            }
            if (_time < 8) return;
            GD.Print("FAIL still running after Esc twice");
            Quit(false);
        }
    }

    /// <summary>Captures several places at four mist settings and reports frame times.</summary>
    private sealed class Mist(Main main, string folder) : AutoTest(main)
    {
        private static readonly int[] Spots = [8, 4, 1];
        private static readonly (double Amount, double Height, int Look)[] Settings =
            [(0, 5, 0), (0.3, 5, 0), (0.45, 5, 0), (0.7, 6, 0), (1, 8, 0), (0.6, 6, 3)];
        private readonly List<double> _times = [];
        private int _index = -1, _settled;

        public override void AfterFrame(double delta)
        {
            if (_index >= 0)
            {
                if (Main.Terrain.Busy) return;
                if (++_settled > 15) _times.Add(delta * 1000);
                if (_settled < 60) return;
                GD.Print($"mist {_index:00}: {Summary(_times)}");
                Save($"{folder}/mist{_index:00}.png");
            }
            Main.ShowOverlay(false);
            (_settled, _index) = (0, _index + 1);
            _times.Clear();
            if (_index >= Spots.Length * Settings.Length)
            {
                Quit(true);
                return;
            }
            var (amount, height, look) = Settings[_index % Settings.Length];
            (Main.Tuning.Mist.Value, Main.Tuning.MistHeight.Value, Main.Tuning.Look) = (amount, height, look);
            Main.ApplyTuning();
            if (_index % Settings.Length == 0) GoTo(Spots[_index / Settings.Length]);
        }
    }

    /// <summary>
    /// Zooms in and out slowly, with and without mist, and compares each picture with the one before. A
    /// pattern that jumps shows up as one change much larger than those around it.
    /// </summary>
    private sealed class Smooth(Main main) : AutoTest(main)
    {
        private const int Frames = 280; // 4x in, then 4x out again: passes every noise octave change twice
        private const double Limit = 2;
        private readonly List<(double Change, double Width)> _changes = [];
        private byte[]? _last;
        private int _run = -1, _step, _settled;
        private bool _failed;

        public override void AfterFrame(double delta)
        {
            if (_run < 0)
            {
                Next();
                return;
            }
            // Patterns that drift with time jump further the longer the program runs, so wait a while.
            if (_step == 0 && (Main.Terrain.Busy || ++_settled < 600)) return;
            var image = Main.GetViewport().GetTexture().GetImage();
            image.Convert(Image.Format.L8);
            image.Resize(320, 180, Image.Interpolation.Bilinear);
            var now = image.GetData();
            if (_last != null) _changes.Add((now.Zip(_last, (a, b) => Math.Abs(a - b)).Average(), View.Width));
            _last = now;
            if (_step++ < 2 * Frames)
            {
                Shift(v => v.Zoom(Math.Pow(4, (_step <= Frames ? -1.0 : 1.0) / Frames)));
                return;
            }
            double worst = 0, at = 0;
            for (int i = 10; i < _changes.Count - 10; i++)
            {
                double usual = _changes.GetRange(i - 10, 21).Select(c => c.Change).Order().ElementAt(10);
                double ratio = _changes[i].Change / Math.Max(usual, 0.05);
                if (!(ratio <= worst)) (worst, at) = (ratio, _changes[i].Width);
            }
            bool ok = worst < Limit;
            _failed |= !ok;
            GD.Print($"{(ok ? "ok  " : "FAIL")} mist {Main.Tuning.Mist.Value:0.0}: largest change {worst:0.0} times the usual, at width {at:0.00e+0}");
            Next();
        }

        private void Next()
        {
            if (++_run >= 3)
            {
                Quit(!_failed);
                return;
            }
            Main.ShowOverlay(false);
            Main.Tuning.Mist.Value = new[] { 0, 0.3, 0.7 }[_run];
            Main.ApplyTuning();
            GoTo(4);
            (_step, _settled, _last) = (0, 0, null);
            _changes.Clear();
        }
    }

    /// <summary>Captures the same place at three zoom steps, without and with flattened hills.</summary>
    private sealed class Steps(Main main, string folder) : AutoTest(main)
    {
        private int _index = -1, _settled;

        public override void AfterFrame(double delta)
        {
            if (_index >= 0)
            {
                if (Main.Terrain.Busy || ++_settled < 40) return;
                Save($"{folder}/step{_index}.png");
            }
            Main.ShowOverlay(false);
            _settled = 0;
            if (++_index >= 6)
            {
                Quit(true);
                return;
            }
            Main.Tuning.Flatten.Value = _index < 3 ? 0 : Main.Tuning.Flatten.Default;
            Main.ApplyTuning();
            if (_index % 3 == 0) GoTo(4);
            else Shift(v => v.Zoom(1 / 1.6));
        }
    }

    /// <summary>Takes a picture and a video while flying and zooming, and compares the frame times with and without recording.</summary>
    private sealed class CaptureRun(Main main, string folder) : AutoTest(main)
    {
        private const double Seconds = 6;

        public override bool TakesKeys => true;

        private static void Press(Key key)
        {
            foreach (bool down in (bool[])[true, false]) Input.ParseInputEvent(new InputEventKey { PhysicalKeycode = key, Pressed = down });
        }

        private static void Stick(bool down) => Input.ParseInputEvent(new InputEventJoypadButton { ButtonIndex = JoyButton.RightStick, Pressed = down });

        private readonly List<double> _without = [], _with = [];
        private string _picture = "";
        private bool _ok;
        private double _time = -2;
        private int _step;

        public override PilotInput NextInput() => _time < 0 ? base.NextInput() : new(0.6f, 0, 0, _time % 6 < 3 ? 1 : -1, Main.Pilot.Heading + 0.004f, Main.Pilot.Pitch);

        public override void AfterFrame(double delta)
        {
            if (_step == 0)
            {
                Directory.CreateDirectory(folder);
                File.WriteAllText(Path.Combine(folder, "blocked"), ""); // no folder can be created below a file
                Main.Capture.OwnDialog = true;
                // No place works for pictures, so that a dialog must appear; for videos the second one does.
                Main.Capture.Pictures.Places = [Path.Combine(folder, "blocked", "a")];
                Main.Capture.Videos.Places = [Path.Combine(folder, "blocked", "b"), Path.Combine(folder, "new", "videos")];
                GoTo(1);
                Main.Pilot.Cockpit = false;
                _step++;
            }
            if (Main.Terrain.Busy && _time < 0) return;
            Main.Pilot.Face(Main.Me.State.Heading, Main.Pilot.Pitch);
            _time += delta;
            switch (_step)
            {
                case 1 when _time > 0:
                    if (_time < Seconds) _without.Add(delta * 1000);
                    else
                    {
                        Press(Key.F12);
                        _step++;
                    }
                    break;
                case 2 when Main.Capture.Dialog is { } dialog:
                    dialog.EmitSignal(FileDialog.SignalName.DirSelected, Path.Combine(folder, "chosen"));
                    break;
                case 2 when Main.Capture.Last.Path != "":
                    _picture = Main.Capture.Last.Path;
                    Press(Key.F11);
                    _time = 0;
                    _step++;
                    break;
                case 3 when _time > 2:
                    if (_time < 2 + Seconds) _with.Add(delta * 1000);
                    else
                    {
                        Stick(true); // held for a while, it ends the video
                        _step++;
                    }
                    break;
                case 4 when !Main.Capture.Busy:
                    var (path, taken, lost) = Main.Capture.Last;
                    bool ok = path.EndsWith(".mp4") && new FileInfo(path).Length > 1e6 && new FileInfo(_picture).Length > 1e5 && lost < taken / 20;
                    GD.Print($"without recording: {Summary(_without)}\nwith recording: {Summary(_with)}");
                    GD.Print($"{(ok ? "ok  " : "FAIL")} capture: {path}, {(ok ? new FileInfo(path).Length / 1e6 : 0):0.0} MB, {taken} pictures, {lost} lost");
                    Stick(false);
                    Press(Key.F11);
                    _ok = ok;
                    _time = 0;
                    _step++;
                    break;
                case 5 when _time > 4:
                    // The file must be complete although nobody ended the video, look at it after the test.
                    Quit(_ok);
                    break;
            }
            if (_time < 30) return;
            GD.Print($"FAIL capture hangs in step {_step}");
            Quit(false);
        }
    }

    private sealed class Dive(Main main, string folder, int start = 0, double goal = 3e-12) : AutoTest(main)
    {
        private readonly List<double> _times = [];
        private readonly BigComplex _target = Places.All[9].Center;
        private double _next = 1, _elapsed;
        private readonly List<float> _clearance = [];
        private readonly List<string> _slow = [];
        private TimeSpan _pause;
        private string _before = "";
        private int _skip, _frames, _incomplete, _failures, _wait = 100;

        public override PilotInput NextInput()
        {
            if (_wait > 0) return base.NextInput();
            // Fly to the target like a pilot, and zoom while it is close.
            var o = Main.Me.State.View.OffsetTo(_target);
            float forward = (float)Math.Min(1, o.Magnitude / 8);
            float heading = o.Magnitude > 2 ? Mathf.Atan2(-(float)o.Real, -(float)o.Imaginary) : Main.Pilot.Heading;
            Main.Pilot.Face(heading, Main.Pilot.Pitch);
            return new PilotInput(forward, 0, 0, o.Magnitude < 12 ? 1 : 0, heading, Main.Pilot.Pitch);
        }

        public override void AfterFrame(double delta)
        {
            if (_wait > 0)
            {
                if (--_wait == 60)
                {
                    GoTo(start);
                    _next = View.Width / 3;
                }
                return;
            }
            _elapsed += delta;
            _clearance.Add(Main.Shown.Y - Main.Surface(0, 0));
            if (_skip > 0) _skip--; // the frame after a capture includes the capture itself
            else
            {
                _times.Add(delta * 1000);
                // The time of a frame is known in the next one, so what happened in it was noted one frame ago.
                if (delta > 0.0125) _slow.Add($"{delta * 1000:0.0} ms after {_elapsed:0.00} s at width {View.Width:0.0e+0}: {_before}");
            }
            var pause = GC.GetTotalPauseDuration();
            _before = $"own work {Main.Work:0.0} ms, of it memory clean-up {(pause - _pause).TotalMilliseconds:0.0} ms";
            _pause = pause;
            _frames++;
            if (Main.Terrain.Missing > 0) _incomplete++;
            if (View.Width < _next)
            {
                _next /= 1000;
                _skip = 4;
                Save($"{folder}/dive{-Math.Log10(View.Width):00}.png");
                if (!Check("in flight")) _failures++;
            }
            if (View.Width > goal && _elapsed < 90) return;
            GD.Print($"dive to width {View.Width:0.0e+0} in {_elapsed:0} s: {Summary(_times)}, "
                + $"finest detail late in {100.0 * _incomplete / _frames:0.0}% of frames");
            foreach (var s in _slow) GD.Print($"slow frame: {s}");
            float first = _clearance[0];
            _clearance.Sort();
            float At(double p) => _clearance[(int)(p * (_clearance.Count - 1))];
            GD.Print($"height above ground: start {first:0.0}, 5% {At(.05):0.0}, median {At(.5):0.0}, 95% {At(.95):0.0}");
            Quit(_failures == 0 && View.Width <= goal);
        }
    }

    /// <summary>
    /// Exit test of M3: from the whole set to a chosen spiral and back out, only with what a player has.
    /// </summary>
    private sealed class Trip(Main main, string folder, byte style) : AutoTest(main)
    {
        private const int Spiral = 7;
        private readonly List<double> _times = [];
        private int _presses = Spiral - 1, _wait = 100, _legs, _photos, _skip;
        private double _elapsed, _legTime, _nextPhoto = 1;
        private float _lowest = float.MaxValue, _jolt, _lastY = float.NaN;

        private Guidance Guide => ((Explore)Main.World.Game).Guide(Main.Me)!.Value;

        public override PilotInput NextInput()
        {
            var hover = base.NextInput() with { Style = style };
            if (_wait > 0) return hover;
            if (_presses != 0)
            {
                bool next = _presses > 0;
                _presses -= Math.Sign(_presses);
                return hover with { Buttons = next ? Buttons.Next : Buttons.Previous };
            }
            var s = Main.Me.State;
            var g = Guide;
            float distance = (float)g.Offset.Magnitude;
            float wanted = distance > 3 ? Mathf.Atan2(-(float)g.Offset.Real, -(float)g.Offset.Imaginary) : s.Heading;
            float turn = Mathf.AngleDifference(s.Heading, wanted);
            float heading = s.Heading + Math.Clamp(turn, -1, 1) * FlightStyle.All[style].TurnSpeed * World.TickSeconds;
            Main.Pilot.Face(heading, -0.25f);
            // Slow down for the turn and near the target, or a fast drone circles around it.
            float forward = g.Advice == Advice.ZoomOut ? 0 : Math.Min(1, distance / 30) * Math.Max(0, 1 - Math.Abs(turn));
            // In sport nothing keeps the drone off the hills, so look ahead like a pilot.
            float climb = style == 0 && s.Chosen > 6 ? -1 : 0; // low enough that hills are in the way
            if (style == 1 && Main.Terrain.HasGround)
            {
                float above = float.MaxValue;
                for (int i = 0; i <= 8; i++)
                {
                    var at = s.Forward * i * 4;
                    above = Math.Min(above, s.Y - Main.Surface(at.X, at.Y));
                }
                climb = above < 4 ? 1 : above > 14 ? -0.6f : 0;
            }
            float zoom = g.Advice == Advice.ZoomIn ? 1 : g.Advice == Advice.ZoomOut ? -1 : 0;
            return new PilotInput(forward, 0, climb, zoom, heading, -0.25f, style);
        }

        public override void AfterFrame(double delta)
        {
            if (_wait > 0)
            {
                _wait--;
                return;
            }
            if (_skip > 0) _skip--;
            else _times.Add(delta * 1000);
            (_elapsed, _legTime) = (_elapsed + delta, _legTime + delta);
            float above = Main.Shown.Y - Main.Surface(0, 0);
            _lowest = Math.Min(_lowest, above);
            float cameraAbove = Main.Camera.Position.Y - Main.Surface(Main.Camera.Position.X, Main.Camera.Position.Z);
            if (cameraAbove < 0.1f) _lowest = Math.Min(_lowest, cameraAbove);
            if (!float.IsNaN(_lastY)) _jolt = Math.Max(_jolt, Math.Abs(Main.Shown.Y - _lastY) / (float)Math.Max(delta, 0.004));
            _lastY = Main.Shown.Y;
            if (_legTime > _nextPhoto)
            {
                _nextPhoto = _legTime + 4;
                _skip = 2;
                Main.Pilot.Cockpit = _photos % 3 == 2; // both cameras get used
                Save($"{folder}/trip{style}_{_photos++:00}.png");
            }
            bool there = _presses == 0 && Guide.Advice == Advice.Arrived && _legTime > 0.5;
            if (!there && _legTime < 70) return;
            GD.Print($"{(there ? "ok  " : "FAIL")} {(_legs == 0 ? "to" : "back to")} {Guide.Place.Name} in {_legTime:0} s, width {View.Width:0.0e+0}");
            if (!there || ++_legs == 2)
            {
                bool clear = _lowest > 0;
                GD.Print($"{(clear ? "ok  " : "FAIL")} {FlightStyle.All[style].Name}: lowest height {_lowest:0.00}, fastest height change {_jolt:0} m/s; {Summary(_times)}");
                Quit(there && clear);
                return;
            }
            (_presses, _legTime, _nextPhoto) = (-Spiral, 0, 1);
        }
    }

    /// <summary>
    /// Hovers over one spot, zooms in deep and out again to the same scale. The drone must not end up lower than
    /// before, or it would be in the mist. For both styles: over water, over land that grows into a hill, and the
    /// latter with a descent close to the hill before zooming out.
    /// </summary>
    private sealed class Cycle(Main main, string folder) : AutoTest(main)
    {
        private const double Start = 1e-3, Deep = 1e-7;
        private int _index = -1, _phase, _wait;
        private float _zoom, _climb, _before;
        private bool _failed;

        private byte Style => (byte)(_index % 2);

        public override PilotInput NextInput() => base.NextInput() with { Zoom = _zoom, Climb = _climb, Style = Style };

        public override void AfterFrame(double delta)
        {
            var s = Main.Shown;
            switch (_phase)
            {
                case 0:
                    if (++_index == 6)
                    {
                        Quit(!_failed);
                        return;
                    }
                    var at = new Viewpoint(Places.All[7].Center, Start).Move(_index < 2 ? 0 : 1, _index < 2 ? 0 : 6);
                    Main.World.Place(Main.Me, new StartPoint(at, 10, 0, -0.4f));
                    (_phase, _wait) = (1, 0);
                    break;
                case 1:
                    if (Main.Terrain.Busy || ++_wait < 90) return;
                    _before = s.Y;
                    Save($"{folder}/cycle{_index}a.png");
                    (_phase, _zoom) = (2, 1);
                    break;
                case 2:
                    if (View.Width > Deep && s.ZoomStop == ZoomStop.None) return;
                    _zoom = 0;
                    float above = s.Y - Main.Surface(0, 0);
                    _climb = _index >= 4 && above > 3 ? -0.5f : 0;
                    if (_climb != 0) return;
                    GD.Print($"{_index}: deep, height above the sea {s.Y:0.0}, above land {above:0.0}");
                    (_phase, _zoom) = (3, -1);
                    break;
                case 3:
                    if (View.Width < Start) return;
                    Shift(v => v with { Width = Start });
                    _zoom = 0;
                    Main.Me.State.ZoomSpeed = 0;
                    (_phase, _wait) = (4, 0);
                    break;
                case 4:
                    if (Main.Terrain.Busy || ++_wait < 90) return;
                    Save($"{folder}/cycle{_index}b.png");
                    bool ok = s.Y > _before - 0.5f;
                    _failed |= !ok;
                    GD.Print($"{(ok ? "ok  " : "FAIL")} {_index} {FlightStyle.All[Style].Name}: height before {_before:0.0}, after {s.Y:0.0}");
                    _phase = 0;
                    break;
            }
        }
    }

    /// <summary>Captures a right turn at full speed: both styles, each with both cameras, then flying backwards.</summary>
    private sealed class Turn(Main main, string folder) : AutoTest(main)
    {
        private int _index;
        private double _time;

        private byte Style => (byte)(_index / 2 % 2);

        public override PilotInput NextInput()
        {
            if (_time > 2.2) Main.Pilot.Face(Main.Pilot.Heading - FlightStyle.All[Style].TurnSpeed * World.TickSeconds, -0.25f);
            return base.NextInput() with { Forward = _index < 4 ? 1 : -1, Style = Style };
        }

        public override void AfterFrame(double delta)
        {
            if (_time == 0)
            {
                GoTo(4);
                Main.Pilot.Cockpit = _index % 2 == 1;
            }
            _time += delta;
            if (_time < 3) return;
            Save($"{folder}/turn{_index}.png");
            GD.Print($"turn {_index}: lean {Main.Shown.Lean:0.00}");
            _time = 0;
            if (++_index == 5) Quit(true);
        }
    }

    /// <summary>
    /// Two drones flown elsewhere: one beside this one, one far away at 8 times the scale. Their positions in
    /// the scene are checked, and a picture is taken.
    /// </summary>
    private sealed class Players(Main main, string folder) : AutoTest(main)
    {
        private int _settled;

        public override void AfterFrame(double delta)
        {
            if (_settled++ == 0)
            {
                GoTo(4);
                Main.Pilot.Cockpit = false;
                var me = Main.Me.State;
                Viewpoint At(float forward, float right)
                {
                    var o = me.Forward * forward + me.Right * right;
                    return me.View.Move(o.X, o.Y);
                }
                Main.World.Place(Main.World.Add(2, "Same scale", null), new StartPoint(At(2, 3), 10, me.Heading + 1, 0));
                var giant = At(60, -20);
                Main.World.Place(Main.World.Add(3, "Giant", null), new StartPoint(giant with { Width = giant.Width * 8 }, 2.5f, me.Heading + 1, 0));
                return;
            }
            if (Main.Terrain.Busy || _settled < 60) return;
            var drones = Main.GetChildren().OfType<Dragonfly>().OrderBy(d => d.Scale.X).ToArray();
            bool ok = drones.Length == 3 && Math.Abs(drones[2].Scale.X - 8) < 0.01f && Math.Abs(drones[2].Position.Y - 20) < 0.01f
                && Math.Abs(new Vector2(drones[2].Position.X, drones[2].Position.Z).Length() - MathF.Sqrt(4000)) < 0.1f;
            GD.Print($"{(ok ? "ok  " : "FAIL")} {string.Join(", ", drones.Select(d => $"{d.Position} x{d.Scale.X:0.0}"))}");
            Save($"{folder}/players.png");
            Quit(ok);
        }
    }

    /// <summary>
    /// Lands at several spots using only the controls, checks that all feet stand on the drawn ground, and takes pictures
    /// of the drone in flight, coming down and standing.
    /// </summary>
    private sealed class LandRun(Main main, string folder) : AutoTest(main)
    {
        // Wanted slopes; the last one is water.
        private static readonly (string Name, float Low, float High)[] Spots = [("flat", 0, 0.12f), ("slope", 0.25f, 0.45f), ("steep", 0.5f, 0.65f), ("cliff", 1.1f, 3), ("water", 0, 0)];
        private int _spot = -1, _step, _shot;
        private double _time;
        private bool _failed;
        private float _climb, _forward, _gap;

        public override PilotInput NextInput() => new(_forward, 0, _climb, 0, Main.Pilot.Heading, Main.Pilot.Pitch);

        private void Next(int step) => (_step, _time, _shot) = (step, 0, 0);

        private void Report(bool ok, string text)
        {
            _failed |= !ok;
            GD.Print($"{(ok ? "ok  " : "FAIL")} {Spots[_spot].Name}: {text}");
        }

        /// <summary>Looks at the drone from a direction relative to its body.</summary>
        private void Look(float angle, float height, float distance)
        {
            var drone = new Vector3(0, Main.Shown.Y, 0);
            (height, distance) = (height * Main.Shown.Craft.CameraDistance, distance * Main.Shown.Craft.CameraDistance);
            var at = drone + new Vector3(0, height, distance).Rotated(Vector3.Up, Main.Shown.Heading + Main.Shown.Twist + angle);
            at.Y = Math.Max(at.Y, Main.Surface(at.X, at.Z) + 0.3f);
            Main.Camera.Transform = new Transform3D(Basis.Identity, at).LookingAt(drone);
        }

        /// <summary>Takes a picture from the cockpit in a part of the current step.</summary>
        private void Cockpit(string name, double from, double to)
        {
            bool inside = _time > from && _time < to;
            if (Main.Pilot.Cockpit && !inside) Save($"{folder}/{Spots[_spot].Name}-cockpit-{name}.png");
            Main.Pilot.Cockpit = inside;
        }

        private bool Photo(string name, float angle, float height, float distance)
        {
            Look(angle, height, distance);
            if (++_shot < 4) return false; // the picture shows an earlier frame
            Save($"{folder}/{Spots[_spot].Name}-{name}.png");
            _shot = 0;
            return true;
        }

        private bool Find()
        {
            var (_, low, high) = Spots[_spot];
            bool water = high == 0;
            for (float r = 0; r < 200; r += 0.7f)
            {
                var at = new Vector2(r, 0).Rotated(r * 2.4f);
                float S(float x, float z) => Main.Terrain.GroundHeight(at.X + x, at.Y + z);
                const float e = 0.35f;
                float slope = new Vector2(S(e, 0) - S(-e, 0), S(0, e) - S(0, -e)).Length() / (2 * e), lowest = S(0, 0);
                for (int i = 0; i < 8; i++)
                {
                    var far = new Vector2(1.5f, 0).Rotated(i * Mathf.Pi / 4);
                    lowest = Math.Min(lowest, S(far.X, far.Y));
                }
                if (water ? S(0, 0) < Main.World.Rules.Water - 0.2f : lowest > Main.World.Rules.Water + 0.5f && slope >= low && slope <= high)
                {
                    Shift(v => v.Move(at.X, at.Y));
                    return true;
                }
            }
            return false;
        }

        public override void AfterFrame(double delta)
        {
            var s = Main.Shown;
            _time += delta;
            var model = Main.GetChildren().OfType<Dragonfly>().First();
            switch (_step)
            {
                case 0: // the next spot
                    if (_spot + 1 == Spots.Length)
                    {
                        Quit(!_failed);
                        return;
                    }
                    _spot++;
                    GoTo(4);
                    Main.Pilot.Cockpit = false;
                    Main.Tuning.Plants.Value = 0; // they would hide the legs
                    Main.ShowOverlay(false);
                    Main.Pilot.Face(Main.Me.State.Heading, -0.25f);
                    (_climb, _forward) = (0, 0);
                    Next(1);
                    break;
                case 1:
                    if (Main.Terrain.Busy || _time < 0.5) return;
                    if (Find()) Next(2);
                    else
                    {
                        Report(false, "no such place");
                        Next(0);
                    }
                    break;
                case 2: // in the air, seen from the cockpit and from the side
                    Cockpit("flying", 0.3, 0.7);
                    if (Main.Terrain.Busy || _time < 1 || _spot == 0 && !Photo("flying", Mathf.Pi / 2, 0.05f, 2.2f)) return;
                    if (_spot == 1) // at night, from the front
                    {
                        if (_shot == 0)
                        {
                            Main.Tuning.Time.Value = 0;
                            Main.ApplyTuning();
                        }
                        if (!Photo("night", 2.5f, 0.3f, 2.2f)) return;
                        Main.Tuning.Time.Value = Daylight.Morning;
                        Main.ApplyTuning();
                    }
                    if (_spot == 2) Save($"{folder}/chase-flying.png");
                    _climb = -1;
                    Next(3);
                    break;
                case 3:
                    if (_spot == 0 && s.Phase == FlightPhase.Landing && s.Y - Main.Surface(0, 0) < (s.Craft.Stand + s.Craft.Clearance) / 2 + 0.07f && _shot < 100 && Photo("landing", 2.2f, 0.25f, 2.2f)) _shot = 100;
                    if (_spot < 3 && s.Phase == FlightPhase.Landed)
                    {
                        _climb = 0;
                        Next(4);
                    }
                    else if (_time > 6)
                    {
                        var wanted = Spots[_spot].High == 0 ? LandingStop.Water : LandingStop.TooSteep;
                        if (_spot < 3) Report(false, $"not landed after {_time:0} s: {s.Phase}, {s.LandingStop}");
                        else Report(s.Phase == FlightPhase.Flying && s.LandingStop == wanted, $"{s.Phase}, {s.LandingStop}");
                        Next(0);
                    }
                    break;
                case 4: // standing, and looking around
                    Main.Pilot.Face(Main.Pilot.Heading + 0.5f * (float)delta, -0.25f);
                    if (_time < 1.5) return;
                    Cockpit("standing", 1.6, 2.0);
                    _gap = Math.Max(_gap, model.FootGap);
                    if (_time < 2.5) return;
                    Report(_gap < 0.02f, $"feet at most {_gap:0.000} from the ground, slope {s.Slope.Length():0.00}");
                    _gap = 0;
                    Save($"{folder}/{Spots[_spot].Name}-chase.png");
                    Next(5);
                    break;
                case 5:
                    if (_shot < 100 && Photo("front", 2.5f, 0.45f, 1.9f)) _shot = 100;
                    if (_shot < 100) return;
                    Look(Mathf.Pi, 0.1f, 1.7f);
                    if (++_shot < 105) return;
                    Save($"{folder}/{Spots[_spot].Name}-ahead.png");
                    Next(6);
                    break;
                case 6:
                    if (!Photo("side", Mathf.Pi / 2, 0.15f, 2.0f)) return;
                    if (_spot % 2 == 0) _climb = 1;
                    else _forward = 1;
                    Next(7);
                    break;
                case 7:
                    if (_time < 1.5) return;
                    Report(s.Phase == FlightPhase.Flying && s.Sunk == 0, $"took off to {s.Y - Main.Surface(0, 0):0.0}");
                    Next(0);
                    break;
            }
        }
    }

    /// <summary>A bot plays Descent for three layers, with calm and then sport handling.</summary>
    private sealed class DescentRun(Main main, string folder) : AutoTest(main)
    {
        private readonly List<double> _times = [];
        private double _elapsed, _nextPhoto = 2;
        private int _photos, _skip, _depth;

        public override string Game => "descent";

        private Diver Diver => ((Descent)Main.World.Game).Find(Main.Me.Id)!;

        public override PilotInput NextInput()
        {
            var input = DescentBot.Play(Main.World, Main.Me, (byte)(_depth % 2));
            // Use the sonar now and then, as a player would.
            if (Main.World.Tick % 900 == 200 && Diver.Energy > 30) input = input with { Buttons = Buttons.Special };
            Main.Pilot.Face(input.Heading, input.Pitch);
            return input;
        }

        public override void AfterFrame(double delta)
        {
            _elapsed += delta;
            if (_skip > 0) _skip--;
            else if (_elapsed > 1) _times.Add(delta * 1000);
            if (_elapsed > _nextPhoto)
            {
                _nextPhoto = _elapsed + (Diver.Gate >= 0 ? 1.5 : 5);
                _skip = 2;
                Save($"{folder}/descent{_photos++:00}.png");
            }
            if (Diver.Deepest > _depth) GD.Print($"depth {_depth = Diver.Deepest} after {_elapsed:0} s, energy {Diver.Energy:0}, width {View.Width:0.0e+0}");
            if (Diver.Deepest < 3 && _elapsed < 150) return;
            GD.Print($"{(Diver.Deepest >= 3 ? "ok  " : "FAIL")} descent: {Summary(_times)}");
            Quit(Diver.Deepest >= 3);
        }
    }

    /// <summary>
    /// Zooms in while standing still, and compares the heights of the hills around before and after. Then travels to a
    /// place and to the next one like a player. The avatar must stay close to the ground all the time.
    /// </summary>
    private sealed class RoamRun(Main main, string folder) : AutoTest(main)
    {
        private readonly List<double> _times = [];
        private readonly List<float> _above = [];
        private readonly List<(BigComplex Point, float Height)> _hills = [];
        private int _wait = 100, _photos, _skip, _legs, _missing;
        private double _legTime, _nextPhoto = 1;
        private bool _failed, _press;
        private float _zoom;

        public override string Game => "roam";

        private Guidance Guide => ((Explore)Main.World.Game).Guide(Main.Me)!.Value;

        public override PilotInput NextInput()
        {
            var still = base.NextInput() with { Zoom = _zoom };
            if (_legs == 0 || _wait > 0) return still;
            if (_press)
            {
                _press = false;
                return still with { Buttons = Buttons.Next };
            }
            var s = Main.Me.State;
            var g = Guide;
            float distance = (float)g.Offset.Magnitude;
            float turn = distance > 3 ? Mathf.AngleDifference(s.Heading, Mathf.Atan2(-(float)g.Offset.Real, -(float)g.Offset.Imaginary)) : 0;
            float heading = s.Heading + Math.Clamp(turn, -1, 1) * FlightStyle.All[s.Style].TurnSpeed * World.TickSeconds;
            Main.Pilot.Face(heading, -0.25f);
            float forward = g.Advice == Advice.ZoomOut ? 0 : Math.Min(1, distance / 15) * Math.Max(0, 1 - Math.Abs(turn));
            return new PilotInput(forward, 0, 0, g.Advice == Advice.ZoomIn ? 1 : g.Advice == Advice.ZoomOut ? -1 : 0, heading, -0.25f);
        }

        private void Photo(string name)
        {
            _skip = 2;
            Save($"{folder}/roam-{name}.png");
        }

        public override void AfterFrame(double delta)
        {
            if (_wait > 0)
            {
                if (!Main.Terrain.Busy) _wait--;
                return;
            }
            if (_skip > 0) _skip--;
            else _times.Add(delta * 1000);
            _above.Add(Main.Shown.Y - Main.Surface(0, 0));
            if (Main.Terrain.Missing > 0) _missing++;
            _legTime += delta;
            if (_legs == 0)
            {
                StandingZoom();
                return;
            }
            if (_legTime > _nextPhoto)
            {
                _nextPhoto = _legTime + 2.5;
                Photo($"trip{_photos++:00}");
            }
            bool there = !_press && Guide.Advice == Advice.Arrived && _legTime > 0.5;
            if (!there && _legTime < 60) return;
            _failed |= !there;
            GD.Print($"{(there ? "ok  " : "FAIL")} to {Guide.Place.Name} in {_legTime:0} s, width {View.Width:0.0e+0}");
            Photo($"there{_legs}");
            (_press, _legTime, _nextPhoto) = (true, 0, 1);
            if (there && ++_legs <= 2) return;
            _above.Sort();
            bool low = _above[0] > 0.3f && _above[^1] < 6;
            GD.Print($"{(low ? "ok  " : "FAIL")} above ground: lowest {_above[0]:0.0}, median {_above[_above.Count / 2]:0.0}, 99% {_above[_above.Count * 99 / 100]:0.0}, highest {_above[^1]:0.0}");
            GD.Print($"{Summary(_times)}, detail late in {100.0 * _missing / _above.Count:0.0}% of frames");
            Quit(low && !_failed);
        }

        private void StandingZoom()
        {
            const float factor = 8;
            if (_zoom == 0)
            {
                Photo("before");
                for (int i = 0; i < 4000 && _hills.Count < 200; i++)
                {
                    float x = Random.Next(-60, 60), z = Random.Next(-60, 60), h = Main.Surface(x, z);
                    if (h > 5) _hills.Add((View.Move(x, z).Point, h));
                }
                (_zoom, _legTime) = (1, 0);
                _start = View.Width;
                return;
            }
            if (View.Width > _start / factor) return;
            var changes = _hills.Select(h => Main.ToScene(h.Point, 0) is var at ? Main.Surface(at.X, at.Z) - h.Height : 0).Order().ToArray();
            float typical = changes[changes.Length / 2];
            GD.Print($"zoom {factor}x in {_legTime:0.0} s: {changes.Length} hills changed their height by {changes[changes.Length / 10]:0.0} to {changes[changes.Length * 9 / 10]:0.0}, median {typical:0.0}");
            Photo("after");
            (_zoom, _legs, _legTime, _press) = (0, 1, 0, false);
        }

        private double _start;
    }

    /// <summary>Compares the map with the ground at several places and headings. Works with every game.</summary>
    private sealed class MapRun(Main main, string folder, bool flat) : AutoTest(main)
    {
        private int _place = -1, _wait;
        private bool _failed;

        public override string Game => "tunnels";

        public override void AfterFrame(double delta)
        {
            if (_place >= 0)
            {
                if (Main.Terrain.Busy || ++_wait < 20) return;
                var image = Main.GetViewport().GetTexture().GetImage();
                var map = Main.Map;
                int open = 0, closed = 0, wrong = 0;
                for (int i = 0; i < 6000; i++)
                {
                    float within = Main.World.Rules.Solid ? 0.6f : 0.86f;
                    float angle = Random.NextSingle() * MathF.Tau, radius = 0.08f + within * MathF.Sqrt(Random.NextSingle());
                    var q = new Godot.Vector2(MathF.Cos(angle), MathF.Sin(angle)) * radius;
                    var at = map.ToScene(q);
                    // Only clear cases: the same all around, and far from the limit
                    float size = Math.Max(0.02f * at.Length(), 6 * at.Length() / radius / map.Size.X); // wider than a pixel
                    if (Main.World.Rules.Solid && at.Length() > 250) continue; // rock inside the set is only known up to there
                    int? kind = Kind(at.X, at.Y);
                    if (kind == null || kind != Kind(at.X + size, at.Y) || kind != Kind(at.X - size, at.Y) || kind != Kind(at.X, at.Y + size) || kind != Kind(at.X, at.Y - size)) continue;
                    var pixel = map.Position + map.Size / 2 + q * map.Size.X / 2;
                    var c = image.GetPixel((int)pixel.X, (int)pixel.Y);
                    bool blue = c.B > c.R + 0.12f; // the sky shines through a little
                    if (kind == 1) open++;
                    else closed++;
                    if (blue != (kind == 1)) wrong++;
                }
                bool ok = open + closed > 300 && wrong < 0.03 * (open + closed);
                _failed |= !ok;
                GD.Print($"{(ok ? "ok  " : "FAIL")} {Places.All[_place].Name}: {open} points open or water, {closed} rock or land, {wrong} wrong on the map");
                Save($"{folder}/map-{Main.World.Game.Id}{_place}.png");
            }
            if (++_place >= Places.All.Count)
            {
                Quit(!_failed);
                return;
            }
            GoTo(_place);
            Main.Pilot.Face(_place * 0.9f, -0.3f);
            Main.Hud.Visible = Main.Map.Signs.Visible = false; // they may cover the land on the map
            if (flat) Main.Tuning.MapLens.Value = 0;
            Main.Tuning.Map.Value = _place % 2 == 0 ? MapView.Large : MapView.Small;
            _wait = 0;
        }

        /// <summary>1 for open tunnels and water, 0 for rock and land.</summary>
        private int? Kind(float x, float z)
        {
            float h = Main.Terrain.GroundHeight(x, z);
            if (Main.World.Rules.Cave > 0) return h > 4 ? 1 : h < 0 ? 0 : null;
            return h < Main.World.Rules.Water * 0.5f ? 1 : h > 3 ? 0 : null;
        }
    }

    /// <summary>
    /// Wanders through tunnels, zooming in and out again and again. Drone and camera must stay out of the rock. Run it also
    /// with "game=tunnelflight".
    /// </summary>
    private sealed class TunnelRun(Main main, string folder) : AutoTest(main)
    {
        private readonly List<double> _times = [];
        private double _time, _nextPhoto = 1;
        private int _wait = 60, _photos, _skip, _late, _hidden, _bare;
        private float _tightest = float.MaxValue, _camera = float.MaxValue, _turn;
        private double _narrowest = 1, _widest;

        public override string Game => "tunnels";

        public override PilotInput NextInput()
        {
            if (_wait > 0) return base.NextInput();
            var s = Main.Me.State;
            // Turn towards the side with more room, with some wandering.
            float Room(float angle)
            {
                float sum = 0;
                for (int i = 1; i <= 4; i++) 
                {
                    float top = Main.Top(-MathF.Sin(s.Heading + angle) * i * 5, -MathF.Cos(s.Heading + angle) * i * 5);
                    sum += top > 8.99f && !Main.World.Rules.Solid ? 0 : Math.Clamp(top, 0, 4); // rather no bare halls
                }
                return sum;
            }
            if (Main.World.Tick % 90 == 0) _turn = Random.NextSingle() * 1.2f - 0.6f;
            float turn = Math.Clamp((Room(0.6f) - Room(-0.6f)) * 0.3f + _turn, -1, 1) * 1.8f;
            float heading = s.Heading + turn * World.TickSeconds;
            Main.Pilot.Face(heading, -0.15f);
            float zoom = (_time % 12) switch { > 3 and < 5.5 => 1, > 9 and < 11 => -1, _ => 0 };
            float climb = MathF.Sin((float)_time);
            return new PilotInput(1, 0, climb, zoom, heading, -0.15f, (byte)(_time % 24 < 12 ? 0 : 1));
        }

        /// <summary>Room above and below a point; negative in rock.</summary>
        private float Free(Vector3 at) => Math.Min(Main.Top(at.X, at.Z) - at.Y, at.Y - Main.Surface(at.X, at.Z));

        public override void AfterFrame(double delta)
        {
            if (_wait > 0)
            {
                if (!Main.Terrain.Busy) _wait--;
                return;
            }
            _time += delta;
            if (_skip > 0) _skip--;
            else _times.Add(delta * 1000);
            if (Main.Terrain.Missing > 0) _late++;
            if (!Main.Terrain.HasGround) _bare++;
            _tightest = Math.Min(_tightest, Free(new Vector3(0, Main.Shown.Y, 0)));
            var c = Main.Camera.Position;
            _camera = Math.Min(_camera, Free(c));
            if (Enumerable.Range(1, 19).Any(i => Free(new Vector3(0, Main.Shown.Y, 0).Lerp(c, i / 20f)) < 0)) _hidden++;
            (_narrowest, _widest) = (Math.Min(_narrowest, View.Width), Math.Max(_widest, View.Width));
            if (_time > _nextPhoto)
            {
                _nextPhoto = _time + 2;
                _skip = 2;
                Main.Pilot.Cockpit = _photos % 6 == 5;
                Save($"{folder}/tunnel{_photos++:00}.png");
            }
            if (_time < 48) return;
            bool ok = _tightest > 0.2f && _camera > 0 && _bare == 0 && _hidden < _times.Count / 50;
            GD.Print($"{(ok ? "ok  " : "FAIL")} {Main.World.Game.Id}: least room above and below the drone {_tightest:0.0}, the camera {_camera:0.0}, drone hidden in {100.0 * _hidden / _times.Count:0.0}% of frames, no land at all in {_bare} frames, widths {_narrowest:0.0e+0} to {_widest:0.0e+0}");
            GD.Print($"{Summary(_times)}, detail late in {100.0 * _late / _times.Count:0.0}% of frames");
            Quit(ok);
        }
    }

    /// <summary>
    /// Switches walls off, goes straight through rock, and switches them on again inside it, at each place. The drone must
    /// get through, and be back in a tunnel afterwards. Run it also with "game=tunnelflight".
    /// </summary>
    private sealed class WallRun(Main main, string folder) : AutoTest(main)
    {
        private int _place, _frames = -1;
        private double _time;
        private bool _failed, _passed;
        private Viewpoint _start;

        public override string Game => "tunnels";

        public override bool TakesKeys => true;

        public override PilotInput NextInput() => _frames < 0 ? base.NextInput() : Main.Pilot.Take() with { Forward = Main.Pilot.Ghost ? 1 : 0 };

        private static void Press() => Input.ParseInputEvent(new InputEventKey { PhysicalKeycode = Key.G, Pressed = true });

        public override void AfterFrame(double delta)
        {
            if (Main.Terrain.Busy) return;
            if (_frames < 0) // start of a place
            {
                if (_place++ == 0) return;
                (_frames, _time, _start) = (0, 0, View);
                // Towards the thickest rock.
                float Rock(float angle) => Enumerable.Range(4, 7).Sum(i => Math.Clamp(Main.Top(-MathF.Sin(angle) * i * 6, -MathF.Cos(angle) * i * 6), -5, 5));
                Main.Pilot.Face(Enumerable.Range(0, 24).Select(i => i * MathF.Tau / 24 - MathF.PI).MinBy(Rock), -0.15f);
                Press();
                return;
            }
            _frames++;
            _time += delta;
            float room = Main.Top(0, 0), top = Main.Top(0, 0) - Main.Shown.Y;
            if (Main.Pilot.Ghost)
            {
                if (_time < 2.4f || room > -1 && _time < 12) return;
                double way = _start.OffsetTo(View.Point).Magnitude;
                Save($"{folder}/walls{_place - 1:00}a.png");
                bool rock = room <= -1;
                _passed = true;
                _failed |= !rock || way < 15;
                GD.Print($"{(rock && way >= 15 ? "ok  " : "FAIL")} place {_place - 1}: {way:0} m straight on, room there {room:0.0}");
                (_time, _frames) = (0, 0);
                Press();
                return;
            }
            if (_time < 1) return;
            var c = Main.Camera.Position;
            float free = Math.Min(Main.Top(c.X, c.Z) - c.Y, c.Y - Main.Surface(c.X, c.Z));
            bool ok = top > 0.3f && room > 1.5f && free > 0 && _passed; // the key must have worked
            _passed = false;
            _failed |= !ok;
            GD.Print($"{(ok ? "ok  " : "FAIL")} place {_place - 1}: walls on, room above the drone {top:0.0}, around the camera {free:0.0}");
            Save($"{folder}/walls{_place - 1:00}b.png");
            if (_place > 5)
            {
                Quit(!_failed);
                return;
            }
            GoTo(_place);
            Main.ShowOverlay(true);
            _frames = -1;
        }
    }

    /// <summary>
    /// Looks straight down at several shores in Roam while zooming in. Every spot must keep its material, also where its hill
    /// is small in one of the pictures. Only the strip along the shore may change, as the shore itself moves.
    /// </summary>
    private sealed class Materials(Main main, string folder) : AutoTest(main)
    {
        private const int Zooms = 7, Pixels = 128;
        private const float Across = 300, Factor = 1.35f, Limit = 0.03f, Strip = 8;
        private static readonly int[] Spots = [1, 2, 3, 4];
        private readonly List<Image> _images = [];
        private readonly List<float[]> _shores = [];
        private int _spot = -1, _settled;
        private bool _failed;

        public override string Game => "roam";

        private enum Kind { Water, Sand, Rock, Grass, Snow }

        private static Kind Of(Color c) => c.R > 0.3f && c.B > 0.3f && c.G < 0.25f ? Kind.Water : Math.Max(c.R, Math.Max(c.G, c.B)) < 0.25f ? Kind.Sand
            : c.R >= c.G && c.R >= c.B ? Kind.Rock : c.G >= c.B ? Kind.Grass : Kind.Snow;

        public override void AfterFrame(double delta)
        {
            if (_spot < 0)
            {
                Main.ShowOverlay(false);
                Main.Tuning.Mist.Value = Main.Tuning.Haze.Value = 0;
                Main.ApplyTuning();
                Main.Terrain.SetParameter("show_materials", true);
                Main.Camera.Projection = Camera3D.ProjectionType.Orthogonal;
                Main.Camera.Size = Across;
                Next();
                return;
            }
            Main.Camera.Transform = new Transform3D(Basis.FromEuler(new Vector3(-MathF.PI / 2, 0, 0)), new Vector3(0, 200, 0));
            if (Main.Terrain.Busy || ++_settled < 40) return;
            _settled = 0;
            var image = Main.GetViewport().GetTexture().GetImage();
            int side = image.GetHeight();
            image = image.GetRegion(new Rect2I((image.GetWidth() - side) / 2, 0, side, side));
            image.SavePng($"{folder}/materials{_spot}-{_images.Count}.png");
            _images.Add(image);
            var shores = new float[Pixels * Pixels]; // distances to the shore
            int max = Reference.IterationsFor(View.Width);
            var reference = new Reference(View.Point, max);
            for (int i = 0; i < shores.Length; i++)
            {
                var at = new System.Numerics.Complex((i % Pixels + 0.5) / Pixels - 0.5, (i / Pixels + 0.5) / Pixels - 0.5) * Across;
                shores[i] = (float)reference.Sample(at * View.Unit, View.Unit, max).D;
            }
            _shores.Add(shores);
            if (_images.Count < Zooms)
            {
                Shift(v => v.Zoom(1 / Factor));
                return;
            }
            Compare();
            Next();
        }

        private void Next()
        {
            _images.Clear();
            _shores.Clear();
            if (++_spot == Spots.Length)
            {
                Quit(!_failed);
                return;
            }
            Main.World.Place(Main.Me, new StartPoint(new Viewpoint(Places.All[Spots[_spot]].Center, Places.All[Spots[_spot]].Width).Move(6, 4), 30, 0, -1));
        }

        /// <summary>Each picture with the one before, and the last with the first.</summary>
        private void Compare()
        {
            int side = _images[0].GetHeight();
            (float Share, int Count, string What) Changed(int a, int b, float factor)
            {
                int changed = 0, count = 0;
                var kinds = new SortedDictionary<string, int>();
                for (int y = 0; y < Pixels; y++)
                {
                    for (int x = 0; x < Pixels; x++)
                    {
                        float u = (x + 0.5f) / Pixels - 0.5f, v = (y + 0.5f) / Pixels - 0.5f; // in b
                        Kind At(Image i, float s) => Of(i.GetPixel((int)((u * s + 0.5f) * side), (int)((v * s + 0.5f) * side)));
                        var (before, after) = (At(_images[a], 1 / factor), At(_images[b], 1));
                        int cell = (int)((v / factor + 0.5f) * Pixels) * Pixels + (int)((u / factor + 0.5f) * Pixels);
                        if (_shores[a][cell] < Strip) continue;
                        count++;
                        if (before == after) continue;
                        changed++;
                        string what = $"{before}>{after}";
                        kinds[what] = kinds.GetValueOrDefault(what) + 1;
                    }
                }
                return ((float)changed / Math.Max(count, 1), count, string.Join(" ", kinds.Select(k => $"{k.Key} {100 * k.Value / Math.Max(count, 1)}%")));
            }
            var all = Changed(0, Zooms - 1, MathF.Pow(Factor, Zooms - 1));
            var worst = Enumerable.Range(1, Zooms - 1).Select(i => Changed(i - 1, i, Factor)).MaxBy(c => c.Share);
            // Mixture on all land of each picture: rock, grass, snow
            var mix = _images.Select(i =>
            {
                var n = new float[5];
                for (int y = 0; y < Pixels; y++)
                    for (int x = 0; x < Pixels; x++) n[(int)Of(i.GetPixel(x * side / Pixels, y * side / Pixels))]++;
                return n[2..].Select(v => v / (n[2] + n[3] + n[4])).ToArray();
            }).ToArray();
            bool ok = worst.Share < Limit && worst.Count > 200 && all.Share < 2 * Limit && all.Count > 200;
            _failed |= !ok;
            GD.Print($"{(ok ? "ok  " : "FAIL")} {Places.All[Spots[_spot]].Name}: changed {worst.Share * 100:0.0}% of {worst.Count} spots in the worst step ({worst.What}), {all.Share * 100:0.0}% of {all.Count} from first to last ({all.What})\n"
                + $"     rock, grass, snow: {string.Join("  ", mix.Select(m => $"{m[0] * 100:0}/{m[1] * 100:0}/{m[2] * 100:0}"))}");
        }
    }

    private sealed class Sync : AutoTest
    {
        public Sync(Main main, int seed) : base(main) => Random = new Random(seed);

        private int _step, _wait, _failures;
        private double _stuck;

        public override void AfterFrame(double delta)
        {
            _stuck = Main.Terrain.Busy ? _stuck + delta : 0;
            if (_stuck > 8)
            {
                GD.Print($"FAIL terrain never finished at step {_step}: {Main.Terrain.Describe()}");
                Quit(false);
                return;
            }
            // Every fourth check happens while the terrain is still changing.
            if (Main.Terrain.Busy && _step % 4 != 3 || ++_wait < 3) return;
            _wait = 0;
            if (!Check($"{_step,3} {(Main.Tuning.Ridge ? "ridge " : "valley")}")) _failures++;
            if (++_step >= 40)
            {
                GD.Print($"sync test: {_failures} of {_step} steps failed");
                Quit(_failures == 0);
                return;
            }
            switch (Random.Next(6))
            {
                case 0: GoTo(Random.Next(Places.All.Count)); break;
                case 1: Shift(v => v.Move(Random.Next(-60, 60), Random.Next(-60, 60))); break;
                case 2:
                    Main.Tuning.Steepness.Value = 0.3 + Random.NextDouble();
                    Main.Tuning.Period.Value = Random.Next(1, 12);
                    Main.ApplyTuning();
                    break;
                case 3: Main.Tuning.Ridge = !Main.Tuning.Ridge; Main.ApplyTuning(); break;
                default: Shift(v => v.Zoom(Math.Pow(10, Random.NextDouble() * 2 - 1.5))); break;
            }
        }
    }
}
