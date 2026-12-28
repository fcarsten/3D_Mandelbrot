using System.Numerics;
using Godot;
using Mandel.Core;
using Vector2 = Godot.Vector2;
using Vector3 = Godot.Vector3;

namespace MandelbrotFlyer;

/// <summary>
/// Fly around and zoom in or out at any time. Arguments after "--" select a test, see
/// <see cref="AutoTest"/>; without any the program is interactive.
/// </summary>
public partial class Main : Node3D
{
    private const string Help = """
        Left stick / WASD: fly        Right stick / right mouse: look        Triggers / Q E: down, up
        LB RB / Z X: zoom out, in        D-pad left, right / , .: place        D-pad up, down / L: look
        Y / R: ridge or valley        X / Tab: sliders        Esc: quit
        """;
    private const double ZoomSpeed = 0.8, StartDistance = 45;

    private readonly DirectionalLight3D _sun = new()
    {
        ShadowEnabled = true, DirectionalShadowMaxDistance = 350, ShadowNormalBias = 1.5f,
    };
    private readonly ProceduralSkyMaterial _sky = new() { SunAngleMax = 3 };
    private readonly Label _status = new();
    private readonly CanvasLayer _ui = new();
    private Godot.Environment _environment = null!;
    private TuningPanel _panel = null!;
    private AutoTest? _test;
    private double _zoomSpeed;
    private bool _nothingFiner;

    public Terrain Terrain { get; } = new();
    public FreeCamera Camera { get; } = new() { Fov = 65, Near = 0.1f, Far = 8000 };
    public Tuning Tuning { get; } = new();
    public ZoomFlight Flight { get; private set; } = null!;
    public int PlaceIndex { get; private set; }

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
            SetProcess(false);
            GetTree().Quit();
            return;
        }
        AddChild(Terrain);
        AddChild(Camera);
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
        AddChild(_ui);
        _ui.AddChild(_status);
        _status.Position = new Vector2(14, 10);
        _status.AddThemeColorOverride("font_shadow_color", new Color(0, 0, 0, 0.8f));
        _panel = new TuningPanel(Tuning, ApplyTuning) { Position = new Vector2(14, 170), Visible = false };
        _ui.AddChild(_panel);

        _test = AutoTest.Create(this, args);
        if (_test == null) Tuning.Load();
        Flight = new ZoomFlight(Places.All[0].Center, Places.All[0].Width);
        ApplyTuning();
        GoTo(0);
    }

    public void ShowOverlay(bool visible) => _ui.Visible = visible;

    /// <summary>Jumps to a place, starting where the view of its centre is clearest.</summary>
    public void GoTo(int place)
    {
        PlaceIndex = Mathf.PosMod(place, Places.All.Count);
        var p = Places.All[PlaceIndex];
        Flight.Reset(p.Center, p.Width);

        bool whole = p.Width >= 2;
        float height = whole ? 55 : 10, distance = whole ? 60 : (float)StartDistance;
        float best = float.MaxValue, bestAngle = 0;
        int max = Reference.IterationsFor(p.Width);
        for (int i = 0; i < (whole ? 1 : 24); i++)
        {
            float angle = Mathf.Tau * i / 24, cost = 0;
            var back = new Vector2(Mathf.Sin(angle), Mathf.Cos(angle));
            for (int j = 1; j <= 8; j++)
            {
                float f = j / 8f;
                for (int side = -1; side <= 1; side++) // centre line and both edges of the view
                {
                    var at = back * distance * f + back.Orthogonal() * side * (1 - f) * distance * 0.5f;
                    var s = Flight.Reference.Sample(new Complex(at.X, at.Y) * Flight.Unit, Flight.Unit, max);
                    cost += Math.Max(0, Terrain.Flattened((float)Terrain.Shape.Height(s, Flight.Unit)) - height * f + 2) * (side == 0 ? 2 : 1);
                }
            }
            if (cost < best) (best, bestAngle) = (cost, angle);
        }
        Flight.Move(Mathf.Sin(bestAngle) * distance, Mathf.Cos(bestAngle) * distance);
        Camera.Reset(height, bestAngle, -Mathf.Atan2(height, distance) * (whole ? 1 : 0.8f));
    }

    public void ApplyTuning()
    {
        var look = Look.All[Tuning.Look];
        Terrain.SetMist((float)Tuning.Mist.Value, (float)Tuning.MistHeight.Value, HazeDensity);
        look.Apply(Terrain);
        Terrain.Shape = Tuning.Shape;
        Terrain.SetParameter("water_level", (float)Tuning.Water.Value);
        Terrain.SetParameter("snow", (float)Tuning.Snow.Value);
        Terrain.Flatten = (float)Tuning.Flatten.Value;
        Terrain.SetParameter("flatten", Terrain.Flatten);
        Terrain.SetParameter("color_period", (float)Tuning.Colors.Value);
        Terrain.SetParameter("ridge", Tuning.Ridge);
        _sun.RotationDegrees = new Vector3((float)-Tuning.SunHeight.Value, (float)Tuning.SunDirection.Value, 0);
        _sun.LightColor = look.Sun;
        _sun.LightEnergy = look.SunEnergy;
        _sky.SkyTopColor = look.SkyTop;
        _sky.SkyHorizonColor = _sky.GroundHorizonColor = _sky.GroundBottomColor = look.Horizon;
        _environment.AmbientLightEnergy = look.Ambient;
        _environment.FogLightColor = look.Horizon;
        _environment.FogDensity = HazeDensity;
        _panel.Refresh();
    }

    private float HazeDensity => 0.0012f * (float)Tuning.Haze.Value;

    /// <summary>Lowest visible surface: ground, or water where that is higher.</summary>
    public float Surface(float x, float z)
    {
        float ground = Terrain.GroundHeight(x, z);
        return Tuning.Ridge ? ground : Math.Max(ground, (float)Tuning.Water.Value);
    }

    public override void _Process(double delta)
    {
        try
        {
            Frame(delta);
        }
        catch (Exception e) when (_test != null)
        {
            GD.Print($"FAIL {e}");
            SetProcess(false);
            GetTree().Quit(1);
        }
    }

    private void Frame(double delta)
    {
        _test?.BeforeFrame(delta);
        float zoom = Held(JoyButton.RightShoulder, Key.X) - Held(JoyButton.LeftShoulder, Key.Z);

        var step = Camera.Fly(delta);
        Flight.Move(step.X, step.Y);
        _zoomSpeed = Mathf.Lerp(_zoomSpeed, (_test?.Zoom ?? zoom) * ZoomSpeed, 1 - Math.Exp(-6 * delta)); // soft start and stop
        if (Math.Abs(_zoomSpeed) > 0.005) _nothingFiner = !Flight.Zoom(Math.Exp(-_zoomSpeed * delta)) && _zoomSpeed > 0;
        else _nothingFiner = false;
        Flight.Update();
        Terrain.Follow(Flight, Camera.Position.Y - Surface(0, 0), delta);
        var ahead = step / Math.Max((float)delta, 1e-4f) * 0.4f; // where we will be in 0.4 seconds
        float Land(Vector2 at) => Math.Max(Terrain.LandHeight(at.X, at.Y), Tuning.Ridge ? float.MinValue : (float)Tuning.Water.Value);
        if (Terrain.HasGround) Camera.HoldHeight(Surface(0, 0), Surface(ahead.X, ahead.Y), (Land(Vector2.Zero) + Land(ahead)) / 2, delta);

        _status.Text = $"zoom {FormatZoom(3 / Flight.Width)}   {Look.All[Tuning.Look].Name}   "
            + $"{Engine.GetFramesPerSecond()} fps"
            + (!_nothingFiner ? "" : Flight.Width <= ZoomFlight.MinWidth * 1.001 ? "   deepest zoom reached" : "   nothing finer here, fly to a coast")
            + $"\n{Help}";
        _test?.AfterFrame(delta);
    }

    private static string FormatZoom(double z) => z < 1e5 ? $"{z:#,0.#}x" : $"10^{Math.Log10(z):0.0}x";

    private static float Held(JoyButton button, Key key) =>
        Input.IsJoyButtonPressed(0, button) || Input.IsPhysicalKeyPressed(key) ? 1 : 0;

    public override void _UnhandledInput(InputEvent e)
    {
        if (_test != null || !e.IsPressed() || e.IsEcho()) return;
        Key key = e is InputEventKey k ? k.PhysicalKeycode : Key.None;
        JoyButton button = e is InputEventJoypadButton b ? b.ButtonIndex : JoyButton.Invalid;
        switch (key, button)
        {
            case (Key.Escape, _): GetTree().Quit(); break;
            case (Key.Period, _) or (_, JoyButton.DpadRight): GoTo(PlaceIndex + 1); break;
            case (Key.Comma, _) or (_, JoyButton.DpadLeft): GoTo(PlaceIndex - 1); break;
            case (Key.L, _) or (_, JoyButton.DpadDown): NextLook(1); break;
            case (_, JoyButton.DpadUp): NextLook(-1); break;
            case (Key.R, _) or (_, JoyButton.Y): Tuning.Ridge = !Tuning.Ridge; ApplyTuning(); break;
            case (Key.Tab, _) or (_, JoyButton.X): _panel.Visible = !_panel.Visible; break;
        }
    }

    private void NextLook(int step)
    {
        Tuning.Look = Mathf.PosMod(Tuning.Look + step, Look.All.Length);
        ApplyTuning();
    }
}
