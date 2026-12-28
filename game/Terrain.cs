using System.Numerics;
using Godot;
using Mandel.Core;

namespace MandelbrotFlyer;

/// <summary>
/// Nested square grids around a fixed centre, each with twice the cell size of the one inside it.
/// Fractal samples are computed over several frames within a work budget, then shown all at once.
/// </summary>
public partial class Terrain : Node3D
{
    public const int Levels = 6;
    public const float InnerWidth = 100;       // render units across the finest grid
    private const int Cells = 512;             // per grid side
    private const int TextureSize = Cells + 16; // margin for normals and blending
    private const int Chunk = 128;
    private const float CellSize = InnerWidth / Cells;

    // Worst-case iterations per frame. The upper limit keeps a frame far below the ~2 s after which
    // Windows resets the graphics driver, even on much slower GPUs.
    private const double MinBudget = 3e8, MaxBudget = 8e9;
    private const int RowStep = 48;

    private sealed record View(BigComplex Center, double Width, int MaxIterations, Complex[] Orbit)
    {
        public double Cell => Width / Cells;
    }

    private readonly Rid[] _fields = new Rid[Levels], _shapes = new Rid[Levels], _tints = new Rid[Levels];
    private readonly Texture2Drd[] _shapeTextures = new Texture2Drd[Levels], _tintTextures = new Texture2Drd[Levels];
    private readonly ShaderMaterial[] _materials = new ShaderMaterial[Levels];
    private readonly List<MeshInstance3D>[] _chunks = [.. Enumerable.Range(0, Levels).Select(_ => new List<MeshInstance3D>())];
    private readonly float[] _reach = new float[Levels];
    private FractalCompute? _fractal;
    private ShapeCompute? _shaper;
    private volatile bool _ready;

    private (BigComplex Center, double Width)? _wanted;
    private View? _computing, _shown;
    private Complex[]? _uploaded;
    private int _level, _row;
    private bool _reshape;
    private double _budget = 2e9;
    private TerrainShape _shape = TerrainShape.Default;

    public TerrainShape Shape
    {
        get => _shape;
        set { _reshape |= _shape != value; _shape = value; }
    }

    public bool Busy => !_ready || _computing != null || _wanted != null || _reshape;

    /// <summary>Number of completed terrain updates, for performance tests.</summary>
    public int Updates { get; private set; }

    public void SetView(BigComplex center, double width) => _wanted = (center, width);

    public void SetParameter(string name, Variant value)
    {
        foreach (var m in _materials) m.SetShaderParameter(name, value);
    }

    public override void _Ready()
    {
        var shader = GD.Load<Shader>("res://shaders/terrain.gdshader");
        var mesh = new PlaneMesh { Size = Godot.Vector2.One * Chunk, SubdivideWidth = Chunk - 1, SubdivideDepth = Chunk - 1 };
        for (int i = 0; i < Levels; i++)
        {
            _shapeTextures[i] = new Texture2Drd();
            _tintTextures[i] = new Texture2Drd();
        }
        for (int i = 0; i < Levels; i++)
        {
            float cell = CellSize * (1 << i);
            int next = Math.Min(i + 1, Levels - 1);
            var m = _materials[i] = new ShaderMaterial { Shader = shader };
            m.SetShaderParameter("shape_fine", _shapeTextures[i]);
            m.SetShaderParameter("tint_fine", _tintTextures[i]);
            m.SetShaderParameter("shape_coarse", _shapeTextures[next]);
            m.SetShaderParameter("tint_coarse", _tintTextures[next]);
            m.SetShaderParameter("cell_size", cell);
            m.SetShaderParameter("half_cells", Cells / 2);
            m.SetShaderParameter("outermost", i == Levels - 1);
            for (int cz = -Cells / 2; cz < Cells / 2; cz += Chunk)
            {
                for (int cx = -Cells / 2; cx < Cells / 2; cx += Chunk)
                {
                    // The middle half is covered by the next finer grid.
                    bool inner = cx >= -Cells / 4 && cx < Cells / 4 && cz >= -Cells / 4 && cz < Cells / 4;
                    if (i > 0 && inner) continue;
                    var chunk = new MeshInstance3D
                    {
                        Mesh = mesh,
                        MaterialOverride = m,
                        Position = new Godot.Vector3((cx + Chunk / 2) * cell, 0, (cz + Chunk / 2) * cell),
                        Scale = new Godot.Vector3(cell, 1, cell),
                    };
                    AddChild(chunk);
                    _chunks[i].Add(chunk);
                }
            }
        }
        RenderingServer.CallOnRenderThread(Callable.From(() =>
        {
            var rd = RenderingServer.GetRenderingDevice();
            _fractal = new FractalCompute(rd);
            _shaper = new ShapeCompute(rd);
            for (int i = 0; i < Levels; i++)
            {
                _fields[i] = _fractal.CreateTexture(TextureSize);
                _shapes[i] = _fractal.CreateTexture(TextureSize);
                _tints[i] = _fractal.CreateTexture(TextureSize);
                _shapeTextures[i].TextureRdRid = _shapes[i];
                _tintTextures[i].TextureRdRid = _tints[i];
            }
            _ready = true;
        }));
    }

    public override void _Process(double delta)
    {
        if (!_ready) return;
        if (_computing == null && _wanted is { } w)
        {
            _wanted = null;
            Begin(w.Center, w.Width);
        }
        if (_computing != null) Advance(delta);
        else if (_reshape && _shown != null) ShapeAll(_shown);
    }

    private void Begin(BigComplex center, double width)
    {
        int max = Math.Clamp((int)(1500 + 550 * Math.Log10(3 / width)), 1500, 20000);
        // Reuse the orbit while the centre stays the same; it is computed with room to zoom further.
        var last = _computing ?? _shown;
        var orbit = last != null && last.Center == center && (last.Orbit.Length > max || last.Orbit[^1].Magnitude > 2)
            ? last.Orbit
            : Fractal.ReferenceOrbit(center, max + 3000);
        _computing = new View(center, width, max, orbit);
        (_level, _row) = (0, 0);
        if (ReferenceEquals(orbit, _uploaded)) return;
        _uploaded = orbit;
        RenderingServer.CallOnRenderThread(Callable.From(() => _fractal!.SetOrbit(orbit)));
    }

    private void Advance(double delta)
    {
        var view = _computing!;
        _budget = Math.Clamp(_budget * (delta > 0.012 ? 0.7 : 1.15), MinBudget, MaxBudget);
        double left = _budget;
        var center = view.Center.ToComplex();
        double rowCost = (double)TextureSize * view.MaxIterations;
        while (left > 0 && _level < Levels)
        {
            int rows = Math.Min(RowStep, TextureSize - _row), level = _level, row = _row;
            double cell = view.Cell * (1 << level);
            RenderingServer.CallOnRenderThread(Callable.From(() => _fractal!.Dispatch(
                Kernel.Perturb, _fields[level], TextureSize, center, cell, view.MaxIterations, row, rows)));
            left -= rows * rowCost;
            _row += rows;
            if (_row >= TextureSize) (_level, _row) = (_level + 1, 0);
        }
        if (_level < Levels) return;
        _shown = view;
        _computing = null;
        Updates++;
        ShapeAll(view);
    }

    private void ShapeAll(View view)
    {
        _reshape = false;
        UpdateBounds();
        var shape = _shape;
        RenderingServer.CallOnRenderThread(Callable.From(() =>
        {
            for (int i = 0; i < Levels; i++)
                _shaper!.Dispatch(_fields[i], _shapes[i], _tints[i], TextureSize, shape, view.Cell * (1 << i));
        }));
    }

    /// <summary>
    /// Ground height at a render position, evaluated on the CPU. Follows the drawn surface: same grid
    /// level, same grid vertices and same blending as terrain.gdshader.
    /// </summary>
    public float GroundHeight(float x, float z)
    {
        if (_shown is not { } v) return 0;
        float r = Math.Max(Math.Abs(x), Math.Abs(z));
        int level = 0;
        while (level < Levels - 1 && r >= CellSize * (1 << level) * Cells / 2) level++;
        float h = GridHeight(v, level, x, z);
        if (level == Levels - 1) return h;
        float t = Mathf.SmoothStep(0.75f, 0.98f, r / (CellSize * (1 << level) * Cells / 2));
        return t <= 0 ? h : Mathf.Lerp(h, GridHeight(v, level + 1, x, z), t);
    }

    private float GridHeight(View v, int level, float x, float z)
    {
        float size = CellSize * (1 << level);
        double cell = v.Cell * (1 << level);
        float u = x / size, w = z / size;
        int iu = (int)MathF.Floor(u), iw = (int)MathF.Floor(w);
        float At(int a, int b) => (float)_shape.SmoothedHeight(
            (i, j) => Fractal.Perturbed(v.Orbit, new Complex(a + i, b + j) * cell, cell, v.MaxIterations), cell);
        float near = Mathf.Lerp(At(iu, iw), At(iu + 1, iw), u - iu);
        float far = Mathf.Lerp(At(iu, iw + 1), At(iu + 1, iw + 1), u - iu);
        return Mathf.Lerp(near, far, w - iw) * size;
    }

    /// <summary>
    /// Keeps the culling bounds around the terrain. Heights change by a bounded amount per distance,
    /// so the height at the centre limits the height everywhere else.
    /// </summary>
    private void UpdateBounds()
    {
        float center = Math.Abs(GridHeight(_shown!, 0, 0, 0));
        for (int i = 0; i < Levels; i++)
        {
            float reach = center + 6 * (float)_shape.Steepness * Cells * CellSize * (1 << i);
            if (reach < _reach[i] && reach > _reach[i] / 2) continue; // avoid needless updates
            _reach[i] = reach * 1.2f;
            var bounds = new Aabb(-Chunk / 2f, -_reach[i], -Chunk / 2f, Chunk, 2 * _reach[i], Chunk);
            foreach (var chunk in _chunks[i]) chunk.CustomAabb = bounds;
        }
    }

    public float Reach(int level) => _reach[level];

    /// <summary>Test only: reads the drawn heights back from the GPU, one array per level, in render units.</summary>
    public float[][] ReadDrawnHeights()
    {
        var rd = RenderingServer.GetRenderingDevice();
        var result = new float[Levels][];
        for (int i = 0; i < Levels; i++)
        {
            var data = System.Runtime.InteropServices.MemoryMarshal.Cast<byte, float>(rd.TextureGetData(_shapes[i], 0));
            var h = result[i] = new float[TextureSize * TextureSize];
            for (int k = 0; k < h.Length; k++) h[k] = data[k * 4] * CellSize * (1 << i);
        }
        return result;
    }

    /// <summary>Test only: the height the vertex shader produces at a grid vertex of the visible level.</summary>
    public static float DrawnHeight(float[][] heights, float x, float z)
    {
        float Sample(int level, float px, float pz)
        {
            float cell = CellSize * (1 << level);
            float u = px / cell + TextureSize / 2, v = pz / cell + TextureSize / 2;
            int iu = (int)MathF.Floor(u), iv = (int)MathF.Floor(v);
            float fu = u - iu, fv = v - iv;
            float At(int a, int b) => heights[level][Math.Min(b, TextureSize - 1) * TextureSize + Math.Min(a, TextureSize - 1)];
            return Mathf.Lerp(Mathf.Lerp(At(iu, iv), At(iu + 1, iv), fu), Mathf.Lerp(At(iu, iv + 1), At(iu + 1, iv + 1), fu), fv);
        }
        float r = Math.Max(Math.Abs(x), Math.Abs(z));
        int l = 0;
        while (l < Levels - 1 && r >= CellSize * (1 << l) * Cells / 2) l++;
        float h = Sample(l, x, z);
        if (l == Levels - 1) return h;
        float t = Math.Clamp((r / (CellSize * (1 << l) * Cells / 2) - 0.75f) / 0.23f, 0, 1);
        return Mathf.Lerp(h, Sample(l + 1, x, z), t * t * (3 - 2 * t));
    }

    public override void _ExitTree()
    {
        if (!_ready) return;
        _ready = false;
        foreach (var t in _shapeTextures.Concat(_tintTextures)) t.TextureRdRid = new Rid();
        RenderingServer.CallOnRenderThread(Callable.From(() =>
        {
            var rd = RenderingServer.GetRenderingDevice();
            foreach (var t in _fields.Concat(_shapes).Concat(_tints)) rd.FreeRid(t);
            _fractal!.Free();
            _shaper!.Free();
        }));
    }
}
