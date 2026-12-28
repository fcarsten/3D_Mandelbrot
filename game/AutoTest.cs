using Godot;
using Mandel.Core;

namespace MandelbrotFlyer;

/// <summary>
/// Unattended runs: "shot=&lt;folder&gt;" captures every place and look, "dive=&lt;folder&gt;" flies from the full
/// set to 10^12x, "mist=&lt;folder&gt;"
/// captures mist settings, "smooth" looks for sudden changes of the picture while zooming, "steps=&lt;folder&gt;" captures one place at three zoom steps, "low=&lt;folder&gt;" does a shorter one
/// from the seahorse valley, "deep=&lt;folder&gt;" one to the zoom limit, "sync=&lt;seed&gt;" compares drawn and collision heights after
/// random actions. An exception fails the run.
/// </summary>
public abstract class AutoTest(Main main)
{
    protected Main Main { get; } = main;

    /// <summary>Position of the zoom button, -1 to 1.</summary>
    public double Zoom { get; protected set; }

    public virtual void BeforeFrame(double delta) { }
    public abstract void AfterFrame(double delta);

    public static AutoTest? Create(Main main, string[] args)
    {
        foreach (var a in args)
        {
            if (a.StartsWith("shot=")) return new Shots(main, a[5..]);
            if (a.StartsWith("dive=")) return new Dive(main, a[5..]);
            if (a.StartsWith("mist=")) return new Mist(main, a[5..]);
            if (a == "smooth") return new Smooth(main);
            if (a.StartsWith("steps=")) return new Steps(main, a[6..]);
            if (a.StartsWith("low=")) return new Dive(main, a[4..], 1, 1e-8);
            if (a.StartsWith("deep=")) return new Dive(main, a[5..], 9, ZoomFlight.MinWidth * 1.01);
            if (a.StartsWith("sync=")) return new Sync(main, int.Parse(a[5..]));
        }
        return null;
    }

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
        GD.Print($"{(ok ? "ok  " : "FAIL")} {name}: width {Main.Flight.Width:0.0e+0}, height mismatch {worst:0.000}, "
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
            if (_index >= 0)
            {
                if (Main.Terrain.Busy) return;
                if (++_settled > 15) _times.Add(delta * 1000);
                if (_settled < 45) return;
                string name = _index < places ? $"place{_index:00}" : $"look{_index - places}";
                GD.Print($"{name} {Places.All[Main.PlaceIndex].Name}, {Look.All[Main.Tuning.Look].Name}: {Summary(_times)}");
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
            Main.GoTo(_index < places ? _index : 1);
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
            if (_index % Settings.Length == 0) Main.GoTo(Spots[_index / Settings.Length]);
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
            if (_last != null) _changes.Add((now.Zip(_last, (a, b) => Math.Abs(a - b)).Average(), Main.Flight.Width));
            _last = now;
            if (_step++ < 2 * Frames)
            {
                Main.Flight.Zoom(Math.Pow(4, (_step <= Frames ? -1.0 : 1.0) / Frames));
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
            Main.GoTo(4);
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
            if (_index % 3 == 0) Main.GoTo(4);
            else Main.Flight.Zoom(1 / 1.6);
        }
    }

    private sealed class Dive(Main main, string folder, int start = 0, double goal = 3e-12) : AutoTest(main)
    {
        private readonly List<double> _times = [];
        private readonly BigComplex _target = Places.All[9].Center;
        private double _next = 1, _elapsed;
        private readonly List<float> _clearance = [];
        private int _skip, _frames, _incomplete, _failures, _wait = 100;

        public override void BeforeFrame(double delta)
        {
            if (_wait > 0) return;
            // Fly to the target like a pilot, and zoom while it is close.
            var o = Main.Flight.OffsetTo(_target) / Main.Camera.Heading;
            float ahead = (float)o.Real, right = (float)o.Imaginary;
            Main.Camera.Autopilot = new Vector2(right, ahead) / Math.Max(12, MathF.Sqrt(ahead * ahead + right * right)) * 1.6f;
            Zoom = o.Magnitude < 12 ? 1 : 0;
        }

        public override void AfterFrame(double delta)
        {
            if (_wait > 0)
            {
                if (--_wait == 60)
                {
                    Main.GoTo(start);
                    _next = Main.Flight.Width / 3;
                }
                return;
            }
            _elapsed += delta;
            _clearance.Add(Main.Camera.Position.Y - Main.Surface(0, 0));
            if (_skip > 0) _skip--; // the frame after a capture includes the capture itself
            else _times.Add(delta * 1000);
            _frames++;
            if (Main.Terrain.Missing > 0) _incomplete++;
            if (Main.Flight.Width < _next)
            {
                _next /= 1000;
                _skip = 2;
                Save($"{folder}/dive{-Math.Log10(Main.Flight.Width):00}.png");
                if (!Check("in flight")) _failures++;
            }
            if (Main.Flight.Width > goal && _elapsed < 90) return;
            GD.Print($"dive to width {Main.Flight.Width:0.0e+0} in {_elapsed:0} s: {Summary(_times)}, "
                + $"finest detail late in {100.0 * _incomplete / _frames:0.0}% of frames");
            float first = _clearance[0];
            _clearance.Sort();
            float At(double p) => _clearance[(int)(p * (_clearance.Count - 1))];
            GD.Print($"height above ground: start {first:0.0}, 5% {At(.05):0.0}, median {At(.5):0.0}, 95% {At(.95):0.0}");
            Quit(_failures == 0 && Main.Flight.Width <= goal);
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
                case 0: Main.GoTo(Random.Next(Places.All.Count)); break;
                case 1: Main.Flight.Move(Random.Next(-60, 60), Random.Next(-60, 60)); break;
                case 2:
                    Main.Tuning.Steepness.Value = 0.3 + Random.NextDouble();
                    Main.Tuning.Period.Value = Random.Next(1, 12);
                    Main.ApplyTuning();
                    break;
                case 3: Main.Tuning.Ridge = !Main.Tuning.Ridge; Main.ApplyTuning(); break;
                default: Main.Flight.Zoom(Math.Pow(10, Random.NextDouble() * 2 - 1.5)); break;
            }
        }
    }
}
