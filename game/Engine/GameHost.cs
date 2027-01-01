using Godot;
using Mandel.Core;
using Mandel.Engine;

namespace MandelbrotFlyer.Engine;

/// <summary>
/// Runs a game on this computer: collects input, advances the <see cref="World"/> in ticks, and displays
/// the result with terrain, drones, camera and HUD. The same for all games.
/// </summary>
public abstract partial class GameHost : Node3D
{
    private const int LocalPlayer = 1;

    private readonly DirectionalLight3D _sun = new()
    {
        ShadowEnabled = true, DirectionalShadowMaxDistance = 350, ShadowNormalBias = 1.5f,
    };
    private readonly ShaderMaterial _sky = new();
    private readonly CanvasLayer _ui = new();
    private readonly TickClock _clock = new();
    private readonly Dictionary<int, DroneModel> _models = [];
    private Godot.Environment _environment = null!;
    private TuningPanel _panel = null!;
    private GameView _view = null!;
    private readonly Scatter _scatter = new();
    public Scatter Scatter => _scatter;
    private readonly CaveLights _caveLights = new() { Visible = false };
    private int _jumps = -1;      // of the local drone, as far as already handled
    private int? _look;           // chosen by the game
    private float _surface;       // drawn surface below the local drone

    public Terrain Terrain { get; } = new();
    public DroneCamera Camera { get; } = new() { Fov = 65, Near = 0.1f, Far = 8000 };
    public Tuning Tuning { get; } = new();
    public Pilot Pilot { get; } = new();
    public Hud Hud { get; } = new();
    private readonly DebugDisplay _debug = new();
    public Tones Tones { get; } = new();
    public Capture Capture { get; } = new();
    public MapView Map { get; } = new();
    public World World { get; private set; } = null!;
    public Player Me { get; private set; } = null!;

    private bool _quiet;
    private double _work;

    /// <summary>Milliseconds this program's own code took in the last frame.</summary>
    public double Work => _work;

    /// <summary>No sound and no rumble, for automated runs.</summary>
    protected void BeQuiet()
    {
        _quiet = true;
        AudioServer.SetBusMute(0, true);
    }

    /// <summary>False if pressing the right stick is needed for something else.</summary>
    public bool RightStickFree { get; set; } = true;

    /// <summary>Whether the local drone passes through the walls of tunnels now.</summary>
    public bool Ghost => World.Rules.Cave > 0 && Me.Pressed(Buttons.Ghost);

    /// <summary>The local drone as displayed in this frame.</summary>
    public DroneState Shown { get; private set; }

    /// <param name="interactive">False for tests: no stored settings are read or written.</param>
    protected void Run(GameEntry game, bool interactive)
    {
        AddChild(Terrain);
        AddChild(Camera);
        AddChild(_sun);
        AddChild(_caveLights);
        AddChild(_scatter);
        Terrain.Guests.AddRange(_scatter.Materials);
        Terrain.Guests.Add(_sky);
        Terrain.SetParameter("cloud_texture", Terrain.CloudTexture());
        AddChild(Pilot);
        AddChild(Tones);
        AddChild(Capture);
        _sky.Shader = GD.Load<Shader>("res://shaders/sky.gdshader");
        _environment = new Godot.Environment
        {
            BackgroundMode = Godot.Environment.BGMode.Sky,
            // Clouds move, so the light from the sky is updated in every frame, which needs this size.
            Sky = new Sky { SkyMaterial = _sky, ProcessMode = Sky.ProcessModeEnum.Realtime, RadianceSize = Sky.RadianceSizeEnum.Size256 },
            TonemapMode = Godot.Environment.ToneMapper.Aces,
            TonemapWhite = 6,
            AmbientLightSource = Godot.Environment.AmbientSource.Sky,
            SsaoEnabled = true,
            SsaoRadius = 2,
            SsaoIntensity = 2.5f,
            SsilEnabled = true, // light that one slope throws onto the next
            SsilRadius = 6,
            SsrEnabled = true,  // hills mirrored in the water
            SsrMaxSteps = 48,
            AdjustmentEnabled = true,
            GlowEnabled = true,
            GlowIntensity = 0.4f,
            FogEnabled = true,
            FogAerialPerspective = 0.6f,
            FogSkyAffect = 0,
        };
        AddChild(new WorldEnvironment { Environment = _environment });
        AddChild(_ui);
        _ui.AddChild(Map);
        _ui.AddChild(Hud);
        _ui.AddChild(_debug);
        _panel = new TuningPanel(Tuning, ApplyTuning) { Position = new Vector2(14, 14), Visible = false };
        _ui.AddChild(_panel);
        game.Settings?.Invoke(Tuning);
        if (interactive)
        {
            Tuning.Load();
            Pilot.LoadPreferences();
        }

        World = new World(game.Rules()) { Rules = Tuning.Rules };
        Pilot.CanChooseStyle = World.Game.FixedStyle == null;
        if (World.Rules.Cave > 0) Hud.HelpForTunnels();
        if (World.Game.FixedStyle == FlightStyle.Ground) Hud.HelpForGround();
        ApplyTuning();
        Me = World.Add(LocalPlayer, "Player", Terrain);
        _view = game.View();
        _view.Attach(this);
        AddChild(_view);
        AfterJump();
    }

    public void ShowOverlay(bool visible) => _ui.Visible = _view.Visible = visible;

    /// <summary>Applies the sliders to the world and its display.</summary>
    public void ApplyTuning()
    {
        World.Rules = Terrain.Rules = Tuning.Rules;
        var look = Look.All[_look ?? Tuning.Look];
        float haze = 0.0012f * (float)Tuning.Haze.Value;
        Terrain.SetMist((float)Tuning.Mist.Value, (float)Tuning.MistHeight.Value, haze);
        look.Apply(Terrain);
        Terrain.SetParameter("snow", (float)Tuning.Snow.Value);
        Terrain.SetParameter("color_period", (float)Tuning.Colors.Value);
        _sun.RotationDegrees = new Vector3((float)-Tuning.SunHeight.Value, (float)Tuning.SunDirection.Value, 0);
        // A low sun is weaker and warmer, and colours the horizon.
        float low = 1 - Mathf.SmoothStep(2, 28, (float)Tuning.SunHeight.Value);
        var sunColor = look.Sun * Colors.White.Lerp(new Color(1, 0.52f, 0.24f), low);
        var horizon = look.Horizon.Lerp(look.Horizon * new Color(1.15f, 0.72f, 0.55f), low);
        _sun.LightColor = sunColor;
        _sun.LightEnergy = look.SunEnergy * (1 - 0.35f * low);
        (_environment.AdjustmentContrast, _environment.AdjustmentSaturation) = (look.Contrast, look.Saturation);
        _sky.SetShaderParameter("top_color", look.SkyTop.Darkened(0.35f * low));
        _sky.SetShaderParameter("horizon_color", horizon);
        _sky.SetShaderParameter("sun_color", sunColor);
        float clouds = look.Clouds * (float)Tuning.Clouds.Value;
        var sun = _sun.Basis.Z;
        const float cloudHeight = 300, inside = 60; // above the viewer; how far up in the clouds their shadow is taken from
        _sky.SetShaderParameter("cloud_height", cloudHeight);
        _sky.SetShaderParameter("cloud_steps", (int)Tuning.CloudSteps.Value);
        Terrain.SetParameter("cloud_lid", cloudHeight + inside);
        Terrain.SetParameter("cloud_amount", Math.Min(1, clouds));
        Terrain.SetParameter("cloud_shadow", Math.Min(1, 2 * clouds));
        Terrain.SetParameter("cloud_shift", new Vector2(sun.X, sun.Z) / Math.Max(sun.Y, 0.1f) * (cloudHeight + inside));
        Terrain.SetParameter("sun_direction", sun);
        Terrain.SetParameter("sun_color", sunColor * Math.Min(look.SunEnergy, 1));
        _environment.AmbientLightEnergy = look.Ambient;
        _environment.FogLightColor = horizon;
        Terrain.SetParameter("haze_color", horizon);
        Terrain.SetParameter("mist_color", look.Mist ?? horizon.Lerp(Colors.White, 0.25f));
        _environment.FogDensity = haze;
        bool cave = World.Rules.Cave > 0;
        _caveLights.Visible = cave;
        _sun.Visible = !cave;
        _environment.BackgroundMode = cave ? Godot.Environment.BGMode.Color : Godot.Environment.BGMode.Sky;
        _environment.AmbientLightSource = cave ? Godot.Environment.AmbientSource.Color : Godot.Environment.AmbientSource.Sky;
        if (cave)
        {
            _environment.BackgroundColor = _environment.FogLightColor = new Color("06080d");
            _environment.AmbientLightColor = new Color("8fa3c4");
            _environment.AmbientLightEnergy = 0.4f;
            _environment.FogDensity = haze * 6;
        }
        _panel.Refresh();
    }

    /// <summary>Lets the game choose a look. The player's own choice stays stored and returns when they change it.</summary>
    public void UseLook(int look)
    {
        _look = look;
        ApplyTuning();
    }

    /// <summary>Drawn surface at a position relative to the local drone: land, or water where that is higher.</summary>
    public float Surface(float x, float z) => World.Rules.Surface(Terrain.GroundHeight(x, z));

    /// <summary>Height of the drawn ceiling, infinite under the open sky.</summary>
    public float Top(float x, float z) => World.Rules.Cave > 0 && Terrain.HasGround ? World.Rules.Top(Terrain.GroundHeight(x, z)) : float.PositiveInfinity;

    /// <summary>Position of something in the scene, given its place in the plane.</summary>
    public Vector3 ToScene(BigComplex point, float y)
    {
        var o = Shown.View.OffsetTo(point);
        return new Vector3((float)o.Real, y, (float)o.Imaginary);
    }

    /// <summary>Input for the next tick; tests replace it.</summary>
    protected virtual PilotInput NextInput() => Pilot.Take();

    private void AfterJump()
    {
        if (Me.State.Jumps == _jumps) return;
        _jumps = Me.State.Jumps;
        Terrain.Reset(Me.State.View);
        Pilot.Face(Me.State.Heading, Me.State.Pitch);
    }

    protected void Advance(double delta)
    {
        long start = System.Diagnostics.Stopwatch.GetTimestamp();
        Pilot.Look(delta, FlightStyle.All[Me.State.Style].TurnSpeed);
        for (int i = _clock.Advance(delta); i > 0; i--)
        {
            AfterJump();
            World.Step(new Dictionary<int, PilotInput> { [Me.Id] = NextInput() });
        }
        AfterJump();

        var s = DroneState.Between(Me.Previous, Me.State, _clock.Fraction);
        Terrain.Follow(s.View, float.IsNaN(s.Land) ? s.Chosen : s.Y - _surface, delta);
        _surface = Terrain.HasGround ? Surface(0, 0) : 0;
        // Blending may dip a little below the ground, or into a ceiling that sinks while zooming.
        if (Terrain.HasGround && !Ghost) s.Y = Math.Min(s.Y, Top(0, 0) - Flight.Clearance * 0.8f);
        if (Terrain.HasGround) s.Y = Math.Max(s.Y, _surface + Flight.Clearance * 0.8f);
        Shown = s;

        Camera.Follow(s, Pilot.Heading, Pilot.Pitch, Pilot.Cockpit, (x, z) => Terrain.HasGround ? Surface(x, z) : 0,
            Ghost ? (_, _) => float.PositiveInfinity : Top, delta);
        if (_caveLights.Visible) _caveLights.Show(s, Pilot.Heading, Pilot.Pitch, (x, z) => Terrain.HasGround ? Top(x, z) : 0, Ghost);
        _scatter.Show(s.View, Terrain, Camera, World.Rules.Cave > 0 ? 0 : (float)Tuning.Plants.Value, (float)Tuning.Snow.Value, (float)Tuning.Colors.Value,
            (float)Tuning.SunHeight.Value);
        ShowDrones(delta);
        Hud.Begin(s, _surface, Ghost, delta);
        _debug.Show(Tuning.Debug.Value > 0, s, _surface, Terrain.Busy, _panel, _work, delta);
        foreach (var e in World.TakeEvents())
        {
            if (e is Bumped b && b.Player == Me.Id && !_quiet)
                Input.StartJoyVibration(0, 0.3f, Math.Clamp(b.Speed / 30, 0.2f, 1), 0.2f);
            _view.On(e);
        }
        _view.Show(s, delta);
        Map.Show(s, Pilot.Heading, Terrain, Tuning, Hud.Marks);
        _work = System.Diagnostics.Stopwatch.GetElapsedTime(start).TotalMilliseconds;
    }

    /// <summary>Drones of other players may be at another scale; they appear larger or smaller accordingly.</summary>
    private void ShowDrones(double delta)
    {
        foreach (int id in _models.Keys.Where(id => World.Find(id) == null).ToArray())
        {
            _models.Remove(id, out var gone);
            gone!.QueueFree();
        }
        foreach (var p in World.Players)
        {
            if (!_models.TryGetValue(p.Id, out var model))
            {
                _models[p.Id] = model = new DroneModel { Accent = p == Me ? new Color("ff8a1f") : new Color("2f9bff") };
                AddChild(model);
            }
            var s = p == Me ? Shown : DroneState.Between(p.Previous, p.State, _clock.Fraction);
            double size = s.View.Unit / Shown.View.Unit;
            model.Position = p == Me ? new Vector3(0, s.Y, 0) : ToScene(s.View.Point, (float)(s.Y * size));
            bool visible = p == Me ? !Pilot.Cockpit : size is > 0.01 and < 1000 && model.Position.Length() < Camera.Far;
            model.Visible = visible;
            if (!visible) continue;
            model.Pose(s, delta);
            model.Scale = Vector3.One * (float)size;
        }
    }

    public override void _UnhandledInput(InputEvent e)
    {
        if (e is InputEventJoypadButton { ButtonIndex: JoyButton.RightStick } stick && RightStickFree && World.Rules.Cave <= 0) Capture.Button(stick.Pressed);
        if (!e.IsPressed() || e.IsEcho()) return;
        Key key = e is InputEventKey k ? k.PhysicalKeycode : Key.None;
        JoyButton button = e is InputEventJoypadButton b ? b.ButtonIndex : JoyButton.Invalid;
        switch (key, button)
        {
            case (Key.L, _) or (_, JoyButton.DpadDown): NextLook(1); break;
            case (Key.N, _) or (_, JoyButton.DpadUp):
                Tuning.Map.Value = (Tuning.Map.Value + 1) % MapView.Sizes;
                _panel.Refresh();
                break;
            case (Key.G, _) or (_, JoyButton.RightStick) when World.Rules.Cave > 0 && (key == Key.G || RightStickFree):
                Pilot.Ghost = !Pilot.Ghost;
                Hud.Say(Pilot.Ghost ? "Walls off" : "Walls on");
                break;
            case (Key.R, _): Tuning.Ridge = !Tuning.Ridge; ApplyTuning(); break;
            case (Key.Tab, _) or (_, JoyButton.X): _panel.Visible = !_panel.Visible; break;
            case (Key.F12, _): Capture.TakePicture(); break;
            case (Key.F11, _): Capture.ToggleVideo(); break;
            case (Key.U, _): ShowOverlay(!_ui.Visible); break;
            case (Key.M, _): Tones.Muted = !Tones.Muted; break;
            case (Key.F3, _):
                Tuning.Debug.Value = 1 - Tuning.Debug.Value;
                _panel.Refresh();
                break;
            case (Key.H, _) or (_, JoyButton.Start): Hud.ToggleHelp(); break;
        }
    }

    private void NextLook(int step)
    {
        _look = null;
        Tuning.Look = Mathf.PosMod(Tuning.Look + step, Look.All.Length);
        ApplyTuning();
    }
}
