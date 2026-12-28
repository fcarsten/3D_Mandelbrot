using System.Numerics;
using Godot;
using Mandel.Core;

namespace MandelbrotFlyer;

/// <summary>
/// M0 spike: one compute-generated heightfield, zooming endlessly into a spiral.
/// Arguments after "--": bench | shot=&lt;folder&gt; | (none) for the live dive.
/// </summary>
public partial class Main : Node3D
{
    private const int Size = 512;
    private const float WorldWidth = 100;
    private const double StartWidth = 1e-1, EndWidth = 1e-28;
    private const int MaxIterations = 10000;

    private FractalCompute? _compute;
    private readonly Texture2Drd _texture = new();
    private readonly Label _label = new();
    private double _exponent = Math.Log10(StartWidth);
    private string? _shotFolder;
    private int _frame;
    private readonly List<double> _frameTimes = [];

    public override void _Ready()
    {
        var args = OS.GetCmdlineUserArgs();
        if (args.Contains("bench"))
        {
            Bench.Run();
            GetTree().Quit();
            return;
        }
        _shotFolder = args.FirstOrDefault(a => a.StartsWith("shot="))?[5..];
        DisplayServer.WindowSetVsyncMode(DisplayServer.VSyncMode.Disabled);
        BuildScene();
        var orbit = Fractal.ReferenceOrbit(Bench.Spiral, MaxIterations);
        RenderingServer.CallOnRenderThread(Callable.From(() =>
        {
            _compute = new FractalCompute(RenderingServer.GetRenderingDevice(), Size);
            _compute.SetOrbit(orbit);
            _texture.TextureRdRid = _compute.Texture;
        }));
    }

    private void BuildScene()
    {
        var material = new ShaderMaterial { Shader = GD.Load<Shader>("res://shaders/terrain.gdshader") };
        material.SetShaderParameter("field", _texture);
        material.SetShaderParameter("cell_size", WorldWidth / Size);
        AddChild(new MeshInstance3D
        {
            Mesh = new PlaneMesh { Size = new(WorldWidth, WorldWidth), SubdivideWidth = Size - 1, SubdivideDepth = Size - 1 },
            MaterialOverride = material,
            CustomAabb = new Aabb(-WorldWidth / 2, -1, -WorldWidth / 2, WorldWidth, WorldWidth, WorldWidth),
        });
        AddChild(new DirectionalLight3D { RotationDegrees = new(-35, 50, 0), LightEnergy = 0.9f, ShadowEnabled = true });
        var sky = new Sky { SkyMaterial = new ProceduralSkyMaterial() };
        AddChild(new WorldEnvironment
        {
            Environment = new Godot.Environment
            {
                BackgroundMode = Godot.Environment.BGMode.Sky,
                Sky = sky,
                TonemapMode = Godot.Environment.ToneMapper.Aces,
                AmbientLightSource = Godot.Environment.AmbientSource.Color,
                AmbientLightColor = new Color(0.55f, 0.65f, 0.8f),
                AmbientLightEnergy = 0.35f,
                FogEnabled = true,
                FogDensity = 0.002f,
                FogLightColor = new Color(0.65f, 0.75f, 0.87f),
            },
        });
        var camera = new Camera3D { Position = new(0, 17, 42), Fov = 65 };
        AddChild(camera);
        camera.LookAt(new(0, 0, 0));
        AddChild(_label);
        _label.Position = new(12, 8);
        _label.AddThemeFontSizeOverride("font_size", 20);
    }

    public override void _Process(double delta)
    {
        if (_compute == null) return;
        _frame++;
        double lo = Math.Log10(EndWidth), hi = Math.Log10(StartWidth);
        if (_shotFolder != null)
            _exponent = -1 - 9 * (_frame / 120); // hold four depths for 120 frames each
        else
            _exponent = _exponent < lo ? hi : _exponent - 0.22 * delta;

        double cell = Math.Pow(10, _exponent) / Size;
        RenderingServer.CallOnRenderThread(Callable.From(() =>
            _compute.Dispatch(Kernel.Perturb, Complex.Zero, cell, MaxIterations, 0, Size)));
        _label.Text = $"view width 10^{_exponent:0.0}   {Engine.GetFramesPerSecond()} fps   Esc: quit";

        if (_shotFolder == null) return;
        if (_frame % 120 > 40) _frameTimes.Add(delta * 1000);
        if (_frame % 120 == 119)
        {
            _frameTimes.Sort();
            GD.Print($"width 1e{_exponent:0}: median frame {_frameTimes[_frameTimes.Count / 2]:0.00} ms, worst {_frameTimes[^1]:0.00} ms");
            _frameTimes.Clear();
            GetViewport().GetTexture().GetImage().SavePng($"{_shotFolder}/depth{-_exponent:00}.png");
            if (_frame >= 479) GetTree().Quit();
        }
    }

    public override void _ExitTree()
    {
        if (_compute is not { } compute) return;
        _compute = null;
        _texture.TextureRdRid = new Rid();
        RenderingServer.CallOnRenderThread(Callable.From(compute.Free));
    }

    public override void _UnhandledInput(InputEvent e)
    {
        if (e.IsActionPressed("ui_cancel")) GetTree().Quit();
    }
}
