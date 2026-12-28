using System.Numerics;
using Godot;
using Mandel.Core;
using Vector2 = Godot.Vector2;
using Vector3 = Godot.Vector3;

namespace MandelbrotFlyer;

/// <summary>
/// M2: fly towards a focus point to zoom into it. Arguments after "--" select a test, see
/// <see cref="AutoTest"/>; without any the program is interactive.
/// </summary>
public partial class Main : Node3D
{
    private const string Help = """
        Left stick / WASD: fly        Right stick / right mouse: look        Triggers / Q E: down, up
        Fly towards something to zoom into it, fly backwards to zoom out.   LB RB / Z X: zoom directly
        A / F: lock focus        B / G: cruise (no zoom)        D-pad left, right / , .: place
        D-pad up, down / L: look        Y / R: ridge or valley        X / Tab: sliders        Esc: quit
        """;

    private readonly DirectionalLight3D _sun = new()
    {
        ShadowEnabled = true, DirectionalShadowMaxDistance = 350, ShadowNormalBias = 1.5f,
    };
    private readonly ProceduralSkyMaterial _sky = new() { SunAngleMax = 3 };
    private readonly Label _status = new();
    private readonly MeshInstance3D _marker = new();
    private readonly StandardMaterial3D _markerMaterial = new()
    {
        ShadingMode = BaseMaterial3D.ShadingModeEnum.Unshaded, Transparency = BaseMaterial3D.TransparencyEnum.Alpha,
    };
    private readonly CanvasLayer _ui = new();
    private Godot.Environment _environment = null!;
    private TuningPanel _panel = null!;
    private AutoTest? _test;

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
        _marker.Mesh = new CylinderMesh { TopRadius = 0.25f, BottomRadius = 0.02f, Height = 10 };
        _marker.CastShadow = GeometryInstance3D.ShadowCastingSetting.Off;
        _marker.MaterialOverride = _markerMaterial;
        AddChild(_marker);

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

    public void ShowOverlay(bool visible) => _ui.Visible = _marker.Visible = visible;

    /// <summary>Jumps to a place, starting where the view of its centre is clearest.</summary>
    public void GoTo(int place)
    {
        PlaceIndex = Mathf.PosMod(place, Places.All.Count);
        var p = Places.All[PlaceIndex];
        Flight.Reset(p.Center, p.Width);

        bool whole = p.Width >= 2;
        float height = whole ? 55 : 10, distance = whole ? 60 : (float)ZoomFlight.IdealDistance;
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
        Flight.PlaceAt(Mathf.Sin(bestAngle) * distance, Mathf.Cos(bestAngle) * distance);
        Camera.Reset(height, bestAngle, -Mathf.Atan2(height, distance) * (whole ? 1 : 0.8f));
    }

    public void ApplyTuning()
    {
        var look = Look.All[Tuning.Look];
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
        _environment.FogDensity = 0.0012f * (float)Tuning.Haze.Value;
        _panel.Refresh();
    }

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
        if (zoom != 0 && _test == null) Flight.Zoom(Math.Exp(-zoom * 0.8 * delta));

        var step = Camera.Fly(delta);
        Flight.Move(step.X, step.Y);
        Flight.Update(Camera.Heading, Camera.FlyingForward, delta);
        Terrain.Follow(Flight, Camera.Position.Y - Surface(0, 0), delta);
        var ahead = step / Math.Max((float)delta, 1e-4f) * 0.4f; // where we will be in 0.4 seconds
        float Land(Vector2 at) => Math.Max(Terrain.LandHeight(at.X, at.Y), Tuning.Ridge ? float.MinValue : (float)Tuning.Water.Value);
        if (Terrain.HasGround) Camera.HoldHeight(Surface(0, 0), Surface(ahead.X, ahead.Y), (Land(Vector2.Zero) + Land(ahead)) / 2, delta);

        UpdateMarker();
        string mode = Flight.Mode switch
        {
            FocusMode.Locked => "focus locked",
            FocusMode.Cruise => "cruise",
            _ => Flight.Focus == null ? "no focus" : "auto focus",
        };
        _status.Text = $"zoom {FormatZoom(3 / Flight.Width)}   {mode}   {Look.All[Tuning.Look].Name}   "
            + $"{Engine.GetFramesPerSecond()} fps\n{Help}";
        _test?.AfterFrame(delta);
    }

    private void UpdateMarker()
    {
        var offset = Flight.Mode == FocusMode.Cruise ? null : Flight.FocusOffset;
        _marker.Visible = _ui.Visible && offset is { Magnitude: < 2000 };
        if (offset is not { } o || !_marker.Visible) return;
        float scale = Math.Clamp((float)o.Magnitude / 45, 0.3f, 6);
        _marker.Scale = Vector3.One * scale;
        _marker.Position = new Vector3((float)o.Real, (float)Tuning.Water.Value + 5.5f * scale, (float)o.Imaginary);
        _markerMaterial.AlbedoColor = Flight.Mode == FocusMode.Locked ? new Color(1, 0.25f, 0.15f, 0.9f) : new Color(1, 0.6f, 0.1f, 0.6f);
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
            case (Key.F, _) or (_, JoyButton.A): Toggle(FocusMode.Locked); break;
            case (Key.G, _) or (_, JoyButton.B): Toggle(FocusMode.Cruise); break;
        }
    }

    private void Toggle(FocusMode mode) => Flight.Mode = Flight.Mode == mode ? FocusMode.Auto : mode;

    private void NextLook(int step)
    {
        Tuning.Look = Mathf.PosMod(Tuning.Look + step, Look.All.Length);
        ApplyTuning();
    }
}
