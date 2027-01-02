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
    private readonly Dictionary<int, Dragonfly> _models = [];
    private readonly SpotLight3D[] _headlights = [NewHeadlight(), NewHeadlight()];
    private float _lamps; // brightness of the headlights, 0 to 1

    /// <summary>How much lamps are needed: 0 by day, 1 at night.</summary>
    public float Lamps { get; private set; }

    private Godot.Environment _environment = null!;
    private TuningPanel _panel = null!;
    private GameView _view = null!;
    private readonly Scatter _scatter = new();
    public Scatter Scatter => _scatter;
    private readonly CaveLights _caveLights = new() { Visible = false };
    private int _jumps = -1;      // of the local drone, as far as already handled
    private int? _look;           // chosen by the game
    private float _surface;       // drawn surface below the local drone
    private Func<float, float, float>? _ground;

    public Terrain Terrain { get; } = new();
    public DroneCamera Camera { get; } = new() { Fov = 65, Near = 0.1f, Far = 8000 };
    public Tuning Tuning { get; } = new();
    public Pilot Pilot { get; } = new();
    public Hud Hud { get; } = new();
    public ChoicePanel Choices { get; } = new();
    private readonly DebugDisplay _debug = new();
    public CockpitFit Fit { get; } = new();
    private FittingPanel _fitting = null!;
    private bool _seated;      // in a cockpit
    private float _outerPitch; // where the pilot looked before sitting down
    public Tones Tones { get; } = new();
    public Capture Capture { get; } = new();
    public Quality Quality { get; private set; } = null!;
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

    /// <summary>Where this game is saved, if at all.</summary>
    public SaveFile? Saves { get; private set; }

    /// <summary>Saves the game, if it has a place for that.</summary>
    public void Save()
    {
        if (Saves is { } file && !file.Write(World, Me)) Hud.Say("The game could not be saved");
    }

    /// <summary>The display keeps its own time of day even if the game has one. For tests, which choose the light.</summary>
    public bool FreeClock { get; set; }

    /// <param name="interactive">False for tests: no stored settings are read or written.</param>
    /// <param name="saves">Goes on with the game in this file, if there is one.</param>
    protected void Run(GameEntry game, bool interactive, SaveFile? saves = null)
    {
        FreeClock = !interactive;
        AddChild(Terrain);
        AddChild(Camera);
        AddChild(_sun);
        AddChild(_caveLights);
        foreach (var light in _headlights) AddChild(light);
        AddChild(_scatter);
        Terrain.Guests.AddRange(_scatter.Materials);
        Terrain.Guests.Add(_sky);
        _view = game.View();
        Terrain.Guests.AddRange(_view.Materials);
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
        Quality = new Quality(interactive && FixedQuality == null, FixedQuality ?? QualityLevel.All.Length - 1, ApplyQuality);
        AddChild(_ui);
        _ui.AddChild(Map);
        _ui.AddChild(Hud);
        _ui.AddChild(Choices);
        _ui.AddChild(_debug);
        _panel = new TuningPanel(Tuning, Quality, ApplyTuning) { Position = new Vector2(14, 14), Visible = false };
        _ui.AddChild(_panel);
        _ui.AddChild(_fitting = new FittingPanel(Fit, Pilot) { Position = new Vector2(14, 14), Visible = false });
        game.Settings?.Invoke(Tuning);
        if (!interactive) Tuning.DayLength.SetDefault(0); // tests need the same light each time
        if (interactive)
        {
            Tuning.Load();
            Fit.Load();
            Pilot.LoadPreferences();
        }

        Terrain.SlowFrame = SlowFrame();
        World = new World(game.Rules()) { Rules = Tuning.Rules };
        Pilot.CanChooseStyle = World.Game.FixedStyle == null;
        Pilot.CanChooseCraft = World.Game.FixedCraft == null;
        if (Pilot.CanChooseCraft)
        {
            Hud.HelpForCraft();
            for (byte i = 0; i < Craft.All.Length; i++) DragonflyShape.Of(i); // not while flying, as it takes a moment
        }
        if (Tuning.LandLocked) Hud.HelpForLockedLand();
        if (World.Game.Hour != null) Hud.HelpForLockedTime();
        if (World.Rules.Cave > 0) Hud.HelpForTunnels();
        if (World.Game.FixedStyle == FlightStyle.Ground) Hud.HelpForGround();
        ApplyQuality();
        Me = World.Add(LocalPlayer, "Player", Terrain, saves != null ? SaveFile.PlayerKey() : Guid.NewGuid());
        if ((Saves = saves)?.Read() is { State: SaveState.Good } saved)
        {
            saved.Load(World);
            ApplyTuning();
        }
        _view.Attach(this);
        AddChild(_view);
        AfterJump();
    }

    public void ShowOverlay(bool visible) => _ui.Visible = _view.Visible = visible;

    /// <summary>A level chosen at the start, instead of the stored or automatic one.</summary>
    protected int? FixedQuality { get; set; }

    private void ApplyQuality()
    {
        var q = Quality.Level;
        var view = GetViewport();
        view.Scaling3DMode = q.Scale < 1 ? Viewport.Scaling3DModeEnum.Fsr : Viewport.Scaling3DModeEnum.Bilinear;
        view.Scaling3DScale = q.Scale;
        view.Msaa3D = q.Smoothing;
        view.ScreenSpaceAA = q.Smoothing == Viewport.Msaa.Disabled ? Viewport.ScreenSpaceAAEnum.Fxaa : Viewport.ScreenSpaceAAEnum.Disabled;
        _sun.ShadowEnabled = q.ShadowParts > 0;
        _sun.DirectionalShadowMode = q.ShadowParts > 2 ? DirectionalLight3D.ShadowMode.Parallel4Splits : DirectionalLight3D.ShadowMode.Parallel2Splits;
        _sun.DirectionalShadowMaxDistance = q.ShadowReach;
        RenderingServer.DirectionalShadowAtlasSetSize(q.ShadowSize, true);
        Terrain.Coarse = q.CoarseLand;
        (_environment.SsaoEnabled, _environment.SsilEnabled, _environment.SsrEnabled) = (q.Corners, q.Bounce, q.Mirror);
        ApplyTuning();
    }

    /// <summary>A frame is late if it takes longer than the screen shows it, but on fast screens 12 ms are always fine.</summary>
    private static double SlowFrame()
    {
        double rate = DisplayServer.ScreenGetRefreshRate(); // below 0 if unknown
        if (rate < 20) rate = 60;
        if (Godot.Engine.MaxFps > 0) rate = Math.Min(rate, Godot.Engine.MaxFps);
        return Math.Max(0.012, 1.15 / rate);
    }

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
        (_environment.AdjustmentContrast, _environment.AdjustmentSaturation) = (look.Contrast, look.Saturation);
        float clouds = look.Clouds * (float)Tuning.Clouds.Value;
        _sky.SetShaderParameter("cloud_height", CloudHeight);
        _sky.SetShaderParameter("cloud_steps", Math.Max(8, (int)(Tuning.CloudSteps.Value * Quality.Level.CloudShare)));
        Terrain.SetParameter("cloud_lid", CloudHeight + InsideClouds);
        Terrain.SetParameter("cloud_amount", Math.Min(1, clouds));
        _environment.FogDensity = haze;
        ShowTime();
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

    private const float CloudHeight = 300, InsideClouds = 60; // above the viewer; how far up in the clouds their shadow is taken from

    /// <summary>Lets time pass. Each player has their own clock, unless the time is part of the rules.</summary>
    private void PassTime(double delta)
    {
        if (!FreeClock && World.Game.Hour is { } hour)
        {
            if (Math.Abs(hour - Tuning.Time.Value) < 1e-9) return;
            Tuning.Time.Value = hour;
            ShowTime();
            return;
        }
        double hours = Tuning.DayLength.Value > 0 ? delta * 24 / (60 * Tuning.DayLength.Value) : 0;
        if (!_quiet && Input.IsPhysicalKeyPressed(Key.T)) hours = delta * 1.5;
        if (hours == 0 || World.Rules.Cave > 0 || !Look.All[_look ?? Tuning.Look].Day) return;
        Tuning.Time.Value = (Tuning.Time.Value + hours) % 24;
        ShowTime();
        if (_panel.Visible) _panel.RefreshValues();
    }

    /// <summary>Sets everything that depends on the time of day: the light of sun or moon, the sky, mist and haze.</summary>
    private void ShowTime()
    {
        var look = Look.All[_look ?? Tuning.Look];
        double time = look.Day ? Tuning.Time.Value : Daylight.Morning;
        var day = Daylight.At(time, (float)Tuning.SunDirection.Value);
        int minutes = (int)(time * 60);
        Hud.Clock = look.Day && World.Rules.Cave <= 0 ? $"{minutes / 60:00}:{minutes % 60:00}" : "";

        // A low sun is weaker and warmer, and colours the horizon. At night everything is dark and blue, but never black.
        float low = 1 - Mathf.SmoothStep(2, 28, day.Height), night = 1 - day.SkyShare;
        var sunColor = look.Sun * Colors.White.Lerp(new Color(1, 0.58f, 0.32f), low);
        var moonColor = new Color("a9c4ff");
        var horizon = look.Horizon.Lerp(look.Horizon * new Color(1.15f, 0.72f, 0.55f), low).Lerp(new Color("2c4470"), night);
        var top = look.SkyTop.Darkened(0.35f * low).Lerp(new Color("0f1c3c"), night);
        var way = _way = day.ByMoon ? day.Moon : day.Sun;
        _sun.Basis = Basis.LookingAt(-way);
        _sun.LightColor = day.ByMoon ? moonColor : sunColor;
        _sun.LightEnergy = day.ByMoon ? MoonEnergy * day.MoonShare : look.SunEnergy * (1 - 0.35f * low) * day.SunShare;

        _sky.SetParameter("top_color", top);
        _sky.SetParameter("horizon_color", horizon);
        // Clouds are high up, and still catch the sun when it has set for the land.
        var high = day.ByMoon ? moonColor * (0.30f * day.MoonShare) : sunColor * Mathf.SmoothStep(-6.5f, 1, day.Height);
        _sky.SetParameter("sun_color", high);
        _sky.SetParameter("light_way", way.Y < 0.03f ? (way with { Y = 0.03f }).Normalized() : way);
        _sky.SetParameter("sun_way", day.Sun);
        _sky.SetParameter("moon_way", day.Moon);
        _sky.SetParameter("moon_color", moonColor * (look.Day ? night : 0));
        _sky.SetParameter("dusk_color", look.Day ? new Color(1, 0.38f, 0.12f) * (0.55f * day.Dusk) : Colors.Black);
        _sky.SetParameter("star_light", look.Stars ? 1f : 1 - Mathf.SmoothStep(-12, -4, day.Height));
        _sky.SetParameter("star_turn", day.Stars);

        var shift = new Vector2(way.X, way.Z) / Math.Max(way.Y, 0.2f) * (CloudHeight + InsideClouds);
        // With a low sun, shadows of clouds would race over the land as time passes.
        Terrain.SetParameter("cloud_shadow", Math.Min(1, 2 * look.Clouds * (float)Tuning.Clouds.Value) * Mathf.SmoothStep(0.10f, 0.38f, way.Y));
        Terrain.SetParameter("cloud_shift", shift);
        Terrain.SetParameter("sun_direction", way);
        Terrain.SetParameter("sun_color", day.ByMoon ? moonColor * (0.30f * day.MoonShare) : sunColor * (Math.Min(look.SunEnergy, 1) * day.SunShare));
        // The sky alone would leave the land black at night.
        _environment.AmbientLightColor = new Color("4f6fae");
        _environment.AmbientLightSkyContribution = 1 - 0.85f * night;
        _environment.AmbientLightEnergy = Mathf.Lerp(look.Ambient, NightAmbient, night) * (1 + 0.8f * day.Dusk);
        _environment.FogLightColor = horizon;
        Terrain.SetParameter("haze_color", horizon);
        Terrain.SetParameter("mist_color", (look.Mist ?? horizon.Lerp(Colors.White, 0.25f)).Lerp(new Color("34496f"), night));
        Lamps = Mathf.SmoothStep(0.3f, 0.9f, night);
        _lamps = World.Rules.Cave > 0 ? 0 : (float)Tuning.Headlight.Value * Lamps;
        foreach (var light in _headlights)
        {
            light.LightEnergy = 5.5f * _lamps;
            light.Visible = _lamps > 0.001f;
        }
    }

    private static SpotLight3D NewHeadlight() => new()
    {
        SpotRange = 90, SpotAngle = 38, SpotAngleAttenuation = 1.6f, SpotAttenuation = 0.9f, LightColor = new Color("fff1d6"), Visible = false,
    };

    private const float MoonEnergy = 1.0f, NightAmbient = 1.1f;
    private Vector3 _way = Vector3.Up; // towards the sun or the moon, whichever shines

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
        _seated = false; // sits down again, with the usual view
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
        PassTime(delta);
        Terrain.Follow(s.View, float.IsNaN(s.Land) ? s.Chosen : s.Y - _surface, delta);
        _surface = Terrain.HasGround ? Surface(0, 0) : 0;
        // Blending may dip a little below the ground, or into a ceiling that sinks while zooming.
        if (Terrain.HasGround && !Ghost) s.Y = Math.Min(s.Y, Top(0, 0) - s.Craft.Clearance * 0.8f);
        if (Terrain.HasGround) s.Y = Math.Max(s.Y, _surface + (s.Craft.Clearance - s.Sunk) * 0.8f);
        Shown = s;

        ShowDrones(delta);
        var model = _models[Me.Id];
        bool seated = Pilot.Cockpit && model.HasCockpit;
        if (seated != _seated)
        {
            if (seated) _outerPitch = Pilot.Pitch;
            Pilot.Face(Pilot.Heading, seated ? model.SeatPitch : _outerPitch);
            _seated = seated;
        }
        if (!seated) _fitting.Visible = false;
        Camera.Fov = seated ? (float)Fit.Angle.Value : 65;
        float turned = seated ? Mathf.DegToRad((float)Fit.Turn.Value) : 0, raised = seated ? Mathf.DegToRad((float)Fit.Pitch.Value) : 0;
        Camera.Follow(s, Pilot.Heading - turned, Math.Clamp(Pilot.Pitch + raised, -1.5f, 1.5f), Pilot.Cockpit, model.Eye, (x, z) => Terrain.HasGround ? Surface(x, z) : 0,
            Ghost ? (_, _) => float.PositiveInfinity : Top, delta);
        if (_caveLights.Visible) _caveLights.Show(s, Pilot.Heading, Pilot.Pitch, (x, z) => Terrain.HasGround ? Top(x, z) : 0, Ghost);
        _scatter.Show(s.View, Terrain, Camera, World.Rules.Cave > 0 ? 0 : (float)Tuning.Plants.Value, (float)Tuning.Snow.Value, (float)Tuning.Colors.Value,
            Mathf.RadToDeg(MathF.Asin(Math.Clamp(_way.Y, 0, 1))));
        for (int side = -1; side <= 1; side += 2)
        {
            var place = new Vector3(0, s.Y, 0) + model.Lamp(side).Rotated(Vector3.Up, Pilot.Heading);
            _headlights[(side + 1) / 2].Transform = new Transform3D(
                Basis.FromEuler(new Vector3(Math.Clamp(Pilot.Pitch, -1.2f, 0.3f) * 0.7f - 0.08f, Pilot.Heading - side * 0.10f, 0)), place);
        }
        Hud.Begin(s, _surface, Ghost, delta);
        Quality.Measure(GetViewport(), Terrain.HasGround && !Capture.Busy, delta);
        _debug.Show(Tuning.Debug.Value > 0, s, _surface, Terrain.Busy, _fitting.Visible ? _fitting : _panel, _work, Quality, delta);
        foreach (var e in World.TakeEvents())
        {
            if (e is Bumped b && b.Player == Me.Id && !_quiet)
                Input.StartJoyVibration(0, 0.3f, Math.Clamp(b.Speed / 30, 0.2f, 1), 0.2f);
            if (e is TouchedDown && e.Player == Me.Id)
            {
                Tones.Play(150, 70, 0.16f, -12);
                if (!_quiet) Input.StartJoyVibration(0, 0.25f, 0.1f, 0.1f);
            }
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
            var s = p == Me ? Shown : DroneState.Between(p.Previous, p.State, _clock.Fraction);
            if (!_models.TryGetValue(p.Id, out var model) || model.CraftId != s.CraftId)
            {
                if (model != null)
                {
                    model.QueueFree();
                    if (p == Me) Hud.Say(s.Craft.Name);
                }
                _models[p.Id] = model = p == Me ? new Dragonfly { CraftId = s.CraftId, Fit = Fit } : new Dragonfly { CraftId = s.CraftId, Accent = new Color("2f7fe0") };
                AddChild(model);
            }
            double size = s.View.Unit / Shown.View.Unit;
            model.Position = p == Me ? new Vector3(0, s.Y, 0) : ToScene(s.View.Point, (float)(s.Y * size));
            model.Inside = p == Me && Pilot.Cockpit;
            model.Light = -_way;
            bool visible = p == Me ? !model.Inside || model.HasCockpit : size is > 0.01 and < 1000 && model.Position.Length() < Camera.Far;
            model.Visible = visible;
            if (!visible) continue;
            model.Pose(s, p == Me && Terrain.HasGround ? _ground ??= Surface : null, _lamps, Hud.Clock, delta);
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
            case (_, JoyButton.DpadDown or JoyButton.DpadUp) when Pilot.Choosing: break;
            case (Key.L, _) or (_, JoyButton.DpadDown): NextLook(1); break;
            case (Key.N, _) or (_, JoyButton.DpadUp):
                Tuning.Map.Value = (Tuning.Map.Value + 1) % MapView.Sizes;
                _panel.Refresh();
                break;
            case (Key.G, _) or (_, JoyButton.RightStick) when World.Rules.Cave > 0 && (key == Key.G || RightStickFree):
                Pilot.Ghost = !Pilot.Ghost;
                Hud.Say(Pilot.Ghost ? "Walls off" : "Walls on");
                break;
            case (Key.R, _) when Tuning.LandLocked: Hud.Say("The land stays as it is in this game"); break;
            case (Key.R, _): Tuning.SwitchRidge(); ApplyTuning(); break;
            case (Key.Tab, _) or (_, JoyButton.X):
                _panel.Visible = !_panel.Visible;
                _fitting.Visible = false;
                break;
            case (Key.F4, _): ShowFitting(!_fitting.Visible); break;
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

    /// <summary>Sliders for the places of eyes and instruments in the cockpit.</summary>
    internal void ShowFitting(bool visible)
    {
        if (visible && !(Pilot.Cockpit && _models[Me.Id].HasCockpit))
        {
            Hud.Say("Only in the cockpit of the large dragonfly");
            return;
        }
        _fitting.Visible = visible;
        if (!visible) return;
        _panel.Visible = false;
        _fitting.Refresh();
    }

    private void NextLook(int step)
    {
        _look = null;
        Tuning.Look = Mathf.PosMod(Tuning.Look + step, Look.All.Length);
        ApplyTuning();
    }
}
