using Godot;
using Mandel.Core;

namespace MandelbrotFlyer;

/// <summary>
/// M1: judge the terrain with a free camera at several depths.
/// Arguments after "--": bench | shot=&lt;folder&gt; | zoom=&lt;folder&gt; | (none) for interactive use.
/// </summary>
public partial class Main : Node3D
{
    private const double MinWidth = 1e-29, MaxWidth = 4;
    private const string Help = """
        Left stick / WASD: move        Right stick / right mouse: look
        Triggers / Q E: down, up       LB RB / Z X: zoom out, in (around the marker)
        D-pad left, right / , .: place      D-pad up, down / L: look
        A / C: centre here       Y / R: ridge or valley       X / Tab: sliders       Esc: quit
        """;

    private readonly Terrain _terrain = new();
    private readonly FreeCamera _camera = new() { Fov = 65, Near = 0.1f, Far = 4000 };
    private readonly Tuning _tuning = new();
    private readonly DirectionalLight3D _sun = new()
    {
        ShadowEnabled = true, DirectionalShadowMaxDistance = 350, ShadowNormalBias = 1.5f,
    };
    private readonly ProceduralSkyMaterial _sky = new() { SunAngleMax = 3 };
    private readonly Label _status = new();
    private readonly MeshInstance3D _marker = new();
    private Godot.Environment _environment = null!;
    private TuningPanel _panel = null!;
    private int _place;
    private bool _findStart;
    private BigComplex _center;
    private double _width;
    private ShotRun? _shots;
    private bool _syncTest;
    private int _syncStep, _syncWait, _syncFailures;
    private readonly Random _random = new(7);
    private string? _zoomTest;
    private readonly List<double> _zoomTimes = [];

    public override void _Ready()
    {
        try
        {
            Start();
        }
        catch (Exception e)
        {
            // Without this, a half-initialised scene would log an error every frame.
            GD.PrintErr(e.ToString());
            SetProcess(false);
            GetTree().Quit(1);
        }
    }

    private void Start()
    {
        var args = OS.GetCmdlineUserArgs();
        if (args.Contains("bench"))
        {
            Bench.Run();
            GetTree().Quit();
            return;
        }
        AddChild(_terrain);
        AddChild(_camera);
        AddChild(_sun);
        _environment = new Godot.Environment
        {
            BackgroundMode = Godot.Environment.BGMode.Sky,
            Sky = new Sky { SkyMaterial = _sky },
            TonemapMode = Godot.Environment.ToneMapper.Aces,
            AmbientLightSource = Godot.Environment.AmbientSource.Sky,
            SsaoEnabled = true,
            SsaoRadius = 2,
            GlowEnabled = true,
            GlowIntensity = 0.4f,
            FogEnabled = true,
            FogAerialPerspective = 0.6f,
            FogSkyAffect = 0,
        };
        AddChild(new WorldEnvironment { Environment = _environment });
        _marker.Mesh = new CylinderMesh { TopRadius = 0.12f, BottomRadius = 0.12f, Height = 12 };
        _marker.CastShadow = GeometryInstance3D.ShadowCastingSetting.Off;
        _marker.MaterialOverride = new StandardMaterial3D
        {
            ShadingMode = BaseMaterial3D.ShadingModeEnum.Unshaded, AlbedoColor = new Color(1, 0.5f, 0.1f),
        };
        _marker.Position = new Vector3(0, 6, 0);
        AddChild(_marker);

        var ui = new CanvasLayer();
        AddChild(ui);
        ui.AddChild(_status);
        _status.Position = new Vector2(14, 10);
        _status.AddThemeColorOverride("font_shadow_color", new Color(0, 0, 0, 0.8f));
        _panel = new TuningPanel(_tuning, ApplyTuning) { Position = new Vector2(14, 170) };
        ui.AddChild(_panel);

        _syncTest = args.Contains("sync");
        _zoomTest = args.FirstOrDefault(a => a.StartsWith("zoom="))?[5..];
        string? folder = args.FirstOrDefault(a => a.StartsWith("shot="))?[5..];
        if (folder != null)
        {
            _shots = new ShotRun(folder);
            ui.Visible = _marker.Visible = false;
        }
        else
        {
            _tuning.Load();
        }
        _camera.Surface = (x, z) =>
        {
            float ground = _terrain.GroundHeight(x, z);
            return _tuning.Ridge ? ground : Math.Max(ground, (float)_tuning.Water.Value);
        };
        ApplyTuning();
        GoTo(_zoomTest != null ? 7 : 0);
    }

    private void GoTo(int place)
    {
        _place = Mathf.PosMod(place, Places.All.Count);
        (_center, _width) = (Places.All[_place].Center, Places.All[_place].Width);
        _terrain.SetView(_center, _width);
        _findStart = true;
    }

    /// <summary>Starts at a spot around the centre with the clearest view of it.</summary>
    private void FindStart()
    {
        bool whole = _width >= 2;
        float height = whole ? 55 : 14, distance = whole ? 60 : 46, best = float.MaxValue, bestAngle = 0;
        for (int i = 0; i < (whole ? 1 : 24); i++)
        {
            float angle = Mathf.Tau * i / 24, cost = 0;
            var back = new Vector2(Mathf.Sin(angle), Mathf.Cos(angle));
            for (int j = 1; j <= 8; j++)
            {
                float f = j / 8f;
                for (int side = -1; side <= 1; side++) // centre line and both edges of the view
                {
                    var p = back * distance * f + back.Orthogonal() * side * (1 - f) * distance * 0.5f;
                    cost += Math.Max(0, _camera.Surface(p.X, p.Y) - height * f + 2) * (side == 0 ? 2 : 1);
                }
            }
            if (cost < best) (best, bestAngle) = (cost, angle);
        }
        var start = new Vector3(Mathf.Sin(bestAngle) * distance, height, Mathf.Cos(bestAngle) * distance);
        _camera.Reset(start, bestAngle, -Mathf.Atan2(height, distance) * (whole ? 1 : 0.8f));
    }

    private void ApplyTuning()
    {
        var look = Look.All[_tuning.Look];
        look.Apply(_terrain);
        _terrain.Shape = _tuning.Shape;
        _terrain.SetParameter("water_level", (float)_tuning.Water.Value);
        _terrain.SetParameter("peak_height", (float)_tuning.Snow.Value);
        _terrain.SetParameter("color_period", (float)_tuning.Colors.Value);
        _terrain.SetParameter("ridge", _tuning.Ridge);
        _sun.RotationDegrees = new Vector3((float)-_tuning.SunHeight.Value, (float)_tuning.SunDirection.Value, 0);
        _sun.LightColor = look.Sun;
        _sun.LightEnergy = look.SunEnergy;
        _sky.SkyTopColor = look.SkyTop;
        _sky.SkyHorizonColor = _sky.GroundHorizonColor = _sky.GroundBottomColor = look.Horizon;
        _environment.AmbientLightEnergy = look.Ambient;
        _environment.FogLightColor = look.Horizon;
        _environment.FogDensity = 0.0012f * (float)_tuning.Haze.Value;
        _panel.Refresh();
    }

    public override void _Process(double delta)
    {
        if (_findStart && !_terrain.Busy)
        {
            _findStart = false;
            FindStart();
        }
        if (_syncTest)
        {
            RunSyncTest();
            return;
        }
        if (_shots != null)
        {
            RunShots(_shots, delta);
            return;
        }
        float zoom = Held(JoyButton.RightShoulder, Key.X) - Held(JoyButton.LeftShoulder, Key.Z);
        if (_zoomTest != null) zoom = 1;
        if (zoom != 0)
        {
            _width = Math.Clamp(_width * Math.Exp(-zoom * 0.8 * delta), MinWidth, MaxWidth);
            _terrain.SetView(_center, _width);
        }
        _status.Text = $"{Places.All[_place].Name}   zoom {FormatZoom(3 / _width)}   {Look.All[_tuning.Look].Name}   "
            + $"{Engine.GetFramesPerSecond()} fps{(_terrain.Busy ? "   computing" : "")}\n{Help}";
        if (_zoomTest != null) RunZoomTest(delta);
    }

    /// <summary>Holds the zoom button for a while and reports frame times.</summary>
    private void RunZoomTest(double delta)
    {
        _zoomTimes.Add(delta * 1000);
        if (_zoomTimes.Count < 2000) return;
        var image = GetViewport().GetTexture().GetImage();
        image.SavePng($"{_zoomTest}/zoom.png");
        _zoomTimes.RemoveRange(0, 100);
        _zoomTimes.Sort();
        GD.Print($"zoom test ended at width {_width:0.0e+0}: median {_zoomTimes[_zoomTimes.Count / 2]:0.0} ms, "
            + $"99% {_zoomTimes[_zoomTimes.Count * 99 / 100]:0.0} ms, worst {_zoomTimes[^1]:0.0} ms, "
            + $"terrain updates per frame {_terrain.Updates / 2000.0:0.00}");
        GetTree().Quit();
    }

    /// <summary>Random actions, each followed by a comparison of drawn and collision heights.</summary>
    private void RunSyncTest()
    {
        if (_terrain.Busy) { _syncWait = 0; return; }
        if (++_syncWait < 3) return;
        _syncWait = 0;
        var drawn = _terrain.ReadDrawnHeights();
        float worst = 0, at = 0;
        int invalid = drawn.Sum(level => level.Count(h => !float.IsFinite(h)));
        for (int i = 0; i < 400; i++)
        {
            float x = (_random.NextSingle() - .5f) * 500, z = (_random.NextSingle() - .5f) * 500;
            float a = Terrain.DrawnHeight(drawn, x, z), b = _terrain.GroundHeight(x, z);
            if (!_tuning.Ridge) (a, b) = (Math.Max(a, (float)_tuning.Water.Value), Math.Max(b, (float)_tuning.Water.Value));
            if (!(Math.Abs(a - b) <= worst)) (worst, at) = (Math.Abs(a - b), Math.Max(Math.Abs(x), Math.Abs(z)));
        }
        float inner = drawn[0].Max(Math.Abs);
        bool outside = drawn.Select((h, i) => h.Max(Math.Abs) > _terrain.Reach(i)).Any(o => o);
        bool ok = invalid == 0 && !outside && worst < 0.1f;
        _syncFailures += ok ? 0 : 1;
        GD.Print($"{(ok ? "ok  " : "FAIL")} {_syncStep,3} width {_width:0.0e+0} ridge {_tuning.Ridge,-5} worst mismatch {worst:0.00} at {at:0}, "
            + $"highest near ground {inner:0}, invalid {invalid}{(outside ? ", outside drawing bounds" : "")}");
        if (++_syncStep >= 60)
        {
            GD.Print($"sync test: {_syncFailures} of {_syncStep} steps failed");
            GetTree().Quit(_syncFailures > 0 ? 1 : 0);
            return;
        }
        switch (_random.Next(6))
        {
            case 0: GoTo(_random.Next(Places.All.Count)); break;
            case 1:
                _camera.Position = new Vector3(_random.Next(-100, 100), 0, _random.Next(-100, 100));
                CenterHere();
                break;
            case 2: _tuning.Steepness.Value = 0.3 + _random.NextDouble(); _tuning.Period.Value = _random.Next(1, 12); ApplyTuning(); break;
            case 3: _tuning.Ridge = !_tuning.Ridge; ApplyTuning(); break;
            default:
                _width = Math.Clamp(_width * Math.Pow(10, _random.NextDouble() * 2 - 1.5), MinWidth, MaxWidth);
                _terrain.SetView(_center, _width);
                break;
        }
    }

    private static string FormatZoom(double z) => z < 1e5 ? $"{z:#,0.#}x" : $"10^{Math.Log10(z):0.0}x";

    private static float Held(JoyButton button, Key key) =>
        Input.IsJoyButtonPressed(0, button) || Input.IsPhysicalKeyPressed(key) ? 1 : 0;

    public override void _UnhandledInput(InputEvent e)
    {
        if (_shots != null || !e.IsPressed() || e.IsEcho()) return;
        Key key = e is InputEventKey k ? k.PhysicalKeycode : Key.None;
        JoyButton button = e is InputEventJoypadButton b ? b.ButtonIndex : JoyButton.Invalid;
        switch (key, button)
        {
            case (Key.Escape, _): GetTree().Quit(); break;
            case (Key.Period, _) or (_, JoyButton.DpadRight): GoTo(_place + 1); break;
            case (Key.Comma, _) or (_, JoyButton.DpadLeft): GoTo(_place - 1); break;
            case (Key.L, _) or (_, JoyButton.DpadDown): NextLook(1); break;
            case (_, JoyButton.DpadUp): NextLook(-1); break;
            case (Key.R, _) or (_, JoyButton.Y): _tuning.Ridge = !_tuning.Ridge; ApplyTuning(); break;
            case (Key.Tab, _) or (_, JoyButton.X): _panel.Visible = !_panel.Visible; break;
            case (Key.C, _) or (_, JoyButton.A): CenterHere(); break;
        }
    }

    private void NextLook(int step)
    {
        _tuning.Look = Mathf.PosMod(_tuning.Look + step, Look.All.Length);
        ApplyTuning();
    }

    private void CenterHere()
    {
        double scale = _width / Terrain.InnerWidth;
        _center = _center.Offset(_camera.Position.X * scale, _camera.Position.Z * scale);
        _terrain.SetView(_center, _width);
        _camera.Position = _camera.Position with { X = 0, Z = 0 };
    }

    /// <summary>Captures every place, then every look, for review without a person at the controls.</summary>
    private sealed class ShotRun(string folder)
    {
        public string Folder { get; } = folder;
        public int Index = -1, Settled;
        public readonly List<double> Times = [];
    }

    private void RunShots(ShotRun run, double delta)
    {
        int places = Places.All.Count, total = places + Look.All.Length;
        if (run.Index >= 0)
        {
            if (_terrain.Busy || _findStart) return;
            _camera.StayAbove();
            if (++run.Settled > 25) run.Times.Add(delta * 1000);
            if (run.Settled < 60) return;
            run.Times.Sort();
            string name = run.Index < places ? $"place{run.Index:00}" : $"look{run.Index - places}";
            GD.Print($"{name} {Places.All[_place].Name}, {Look.All[_tuning.Look].Name}: median {run.Times[run.Times.Count / 2]:0.0} ms, worst {run.Times[^1]:0.0} ms");
            GetViewport().GetTexture().GetImage().SavePng($"{run.Folder}/{name}.png");
        }
        run.Index++;
        run.Settled = 0;
        run.Times.Clear();
        if (run.Index >= total)
        {
            GetTree().Quit();
            return;
        }
        _tuning.Look = Math.Max(0, run.Index - places);
        _tuning.Ridge = run.Index == places; // the first look shot doubles as the ridge check
        ApplyTuning();
        GoTo(run.Index < places ? run.Index : 1);
    }
}
