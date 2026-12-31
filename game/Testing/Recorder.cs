using Godot;
using Mandel.Engine;

namespace MandelbrotFlyer.Testing;

/// <summary>
/// "debug=&lt;folder&gt;": for finding a problem together while someone plays. Writes a log with the exact state twice a
/// second and a picture every two seconds. F9 or pressing the right stick marks a moment. Lines in command.txt in the same
/// folder are carried out: "say &lt;text&gt;", "set &lt;slider&gt;=&lt;value&gt;", "look &lt;number&gt;", "materials on|off", "mark",
/// "go &lt;x&gt; &lt;z&gt; &lt;zoom factor&gt; &lt;heading in degrees&gt;" (all relative to now).
/// "replay=&lt;folder&gt;" shows a recording again, see <see cref="Replay"/>.
/// </summary>
public partial class Recorder(Main main, string folder) : Node
{
    private const double StateSeconds = 0.5, PictureSeconds = 2;
    private static int _pictures, _marks; // the scene starts afresh for each game
    private static readonly System.Diagnostics.Stopwatch Clock = System.Diagnostics.Stopwatch.StartNew();
    private double _nextState, _nextPicture;
    private string _settings = "";

    public static string Log(string folder) => Path.Combine(folder, "log.txt");

    public override void _Ready()
    {
        main.RightStickFree = false;
        Directory.CreateDirectory(folder);
        if (_pictures == 0) File.WriteAllText(Log(folder), "");
    }

    public override void _UnhandledInput(InputEvent e)
    {
        if (e is InputEventKey { PhysicalKeycode: Key.F9, Pressed: true, Echo: false } or InputEventJoypadButton { ButtonIndex: JoyButton.RightStick, Pressed: true }) Mark();
    }

    /// <summary>Call once per frame while a game runs.</summary>
    public void Frame()
    {
        double now = Clock.Elapsed.TotalSeconds;
        if (now >= _nextState)
        {
            _nextState = now + StateSeconds;
            Commands();
            WriteState();
        }
        if (now >= _nextPicture)
        {
            _nextPicture = now + PictureSeconds;
            Picture($"{_pictures++:0000}.jpg", 640);
        }
    }

    private void Write(string line) => File.AppendAllText(Log(folder), $"{Clock.Elapsed.TotalSeconds:0.0}\t{line}\n");

    private void WriteState()
    {
        string settings = string.Join(";", main.Tuning.Sliders.Select(s => FormattableString.Invariant($"{s.Name}={s.Value}")))
            + $";Ridge={main.Tuning.Ridge};Look={main.Tuning.Look}";
        if (settings != _settings) Write($"settings\t{main.World.Game.Id}\t{_settings = settings}");
        var s = main.Me.State;
        using var bytes = new MemoryStream();
        using (var w = new BinaryWriter(bytes)) s.Write(w);
        var i = main.Me.Input;
        Write(FormattableString.Invariant($"state\t{Convert.ToBase64String(bytes.ToArray())}\twidth {s.View.Width:0.00e+0}, height {s.Y:0.0}, ground {main.Surface(0, 0):0.0}, heading {s.Heading:0.00}, pitch {s.Pitch:0.00}, speed {s.Velocity.Length():0}, stick {i.Forward:0.0} {i.Right:0.0}, zoom {i.Zoom:0}, stop {s.ZoomStop}, {(main.Ghost ? "walls off, " : "")}{Godot.Engine.GetFramesPerSecond()} fps, next picture {_pictures:0000}"));
    }

    private void Mark()
    {
        WriteState();
        string name = $"mark{++_marks:00}.png";
        Picture(name, 0);
        Write($"MARK\t{name}");
        main.Hud.Say($"Marked: {_marks}");
    }

    private void Picture(string name, int width)
    {
        var image = main.GetViewport().GetTexture().GetImage();
        Task.Run(() =>
        {
            if (width > 0) image.Resize(width, width * image.GetHeight() / image.GetWidth(), Image.Interpolation.Bilinear);
            string path = Path.Combine(folder, name);
            if (width > 0) image.SaveJpg(path, 0.8f);
            else image.SavePng(path);
        });
    }

    private void Commands()
    {
        string file = Path.Combine(folder, "command.txt");
        if (!File.Exists(file)) return;
        string[] lines;
        try
        {
            lines = File.ReadAllLines(file);
            File.Delete(file);
        }
        catch (IOException)
        {
            return; // still being written, try again next time
        }
        foreach (var line in lines)
        {
            var parts = line.Trim().Split(' ', 2);
            string value = parts.Length > 1 ? parts[1] : "";
            bool known = true;
            switch (parts[0])
            {
                case "say": main.Hud.Say(value, 8); break;
                case "set": known = Set(main, value); break;
                case "look": known = Set(main, $"Look={value}"); break;
                case "materials": main.Terrain.SetParameter("show_materials", value == "on"); break;
                case "mark": Mark(); break;
                case "go": known = Go(value); break;
                default: known = false; break;
            }
            Write($"command\t{(known ? "done" : "NOT UNDERSTOOD")}\t{line}");
        }
    }

    private bool Go(string value)
    {
        var parts = value.Split(' ', StringSplitOptions.RemoveEmptyEntries);
        var v = new float[4];
        if (parts.Length != 4) return false;
        for (int i = 0; i < 4; i++)
            if (!float.TryParse(parts[i], System.Globalization.CultureInfo.InvariantCulture, out v[i])) return false;
        var p = main.Me;
        main.World.Place(p, new StartPoint(p.State.View.Move(v[0], v[1]).Zoom(1 / v[2]), p.State.Chosen, p.State.Heading + Mathf.DegToRad(v[3]), p.State.Pitch));
        return true;
    }

    /// <summary>Applies "name=value;name=value".</summary>
    public static bool Set(Main main, string settings)
    {
        bool ok = true;
        foreach (var part in settings.Split(';'))
        {
            var pair = part.Split('=');
            var slider = main.Tuning.Sliders.FirstOrDefault(s => s.Name.Equals(pair[0].Trim(), StringComparison.OrdinalIgnoreCase));
            if (pair.Length != 2) ok = false;
            else if (slider != null && double.TryParse(pair[1], System.Globalization.CultureInfo.InvariantCulture, out double v)) slider.Value = Math.Clamp(v, slider.Min, slider.Max);
            else if (pair[0] == "Ridge" && bool.TryParse(pair[1], out bool ridge)) main.Tuning.Ridge = ridge;
            else if (pair[0] == "Look" && int.TryParse(pair[1], out int look)) main.Tuning.Look = Math.Clamp(look, 0, Engine.Look.All.Length - 1);
            else ok = false;
        }
        main.ApplyTuning();
        return ok;
    }
}

/// <summary>
/// Puts the player through the states of a recording and takes a picture of each, to see the same again after a change.
/// "from=" and "to=" limit it to a time in seconds. Rules of the game do not run along.
/// </summary>
public sealed class Replay : AutoTest
{
    private readonly string _folder;
    private readonly List<(string Time, string Kind, string Data)> _steps = [];
    private readonly HashSet<string> _ghosts = []; // times at which walls were off
    private int _index = -1, _settled, _pictures;

    public override string Game { get; }

    public Replay(Main main, string folder, string[] args) : base(main)
    {
        _folder = Path.Combine(folder, "replay");
        Directory.CreateDirectory(_folder);
        double Limit(string name, double normal) =>
            args.FirstOrDefault(a => a.StartsWith(name)) is { } a ? double.Parse(a[name.Length..], System.Globalization.CultureInfo.InvariantCulture) : normal;
        double from = Limit("from=", 0), to = Limit("to=", double.MaxValue);
        string settings = "";
        foreach (var line in File.ReadLines(Recorder.Log(folder)))
        {
            var p = line.Split('\t');
            if (p.Length < 3 || p[1] is not ("state" or "settings")) continue;
            double time = double.Parse(p[0], System.Globalization.CultureInfo.InvariantCulture);
            if (time > to) break;
            if (p[1] == "settings")
            {
                Game ??= p[2];
                settings = p[3];
                if (time >= from) _steps.Add((p[0], p[1], p[3]));
            }
            else if (time >= from)
            {
                if (_steps.Count == 0) _steps.Add((p[0], "settings", settings)); // those in force at the start
                _steps.Add((p[0], p[1], p[2]));
                if (p.Length > 3 && p[3].Contains("walls off")) _ghosts.Add(p[0]);
            }
        }
        Game ??= "explore";
    }

    public override PilotInput NextInput() => base.NextInput() with
    {
        Style = Main.Me.State.Style,
        Buttons = _index >= 0 && _index < _steps.Count && _ghosts.Contains(_steps[_index].Time) ? Buttons.Ghost : 0,
    };

    public override void AfterFrame(double delta)
    {
        if (_index >= 0 && _index < _steps.Count && _steps[_index].Kind == "state")
        {
            if (Main.Terrain.Busy || ++_settled < 5) return;
            Save($"{_folder}/{_steps[_index].Time}.png");
            _pictures++;
        }
        _settled = 0;
        if (++_index >= _steps.Count)
        {
            GD.Print($"{(_pictures > 0 ? "ok  " : "FAIL")} replay: {_pictures} pictures in {_folder}");
            Quit(_pictures > 0);
            return;
        }
        var step = _steps[_index];
        if (step.Kind == "settings")
        {
            Recorder.Set(Main, step.Data);
            return;
        }
        using var r = new BinaryReader(new MemoryStream(Convert.FromBase64String(step.Data)));
        var s = DroneState.Read(r);
        s.Velocity = default;
        s.ZoomSpeed = 0;
        s.Jumps = Main.Me.State.Jumps + 1;
        Main.Me.State = Main.Me.Previous = s;
    }
}
