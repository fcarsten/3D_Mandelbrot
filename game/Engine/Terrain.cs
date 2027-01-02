using System.Numerics;
using Godot;
using Mandel.Core;
using Mandel.Engine;

namespace MandelbrotFlyer.Engine;

/// <summary>
/// Nested square grids that follow the viewer, who is always at x = z = 0. Level k has cells of 2^k in the
/// complex plane. Its data stays valid while the scale changes: zooming only stretches the grids, adds a
/// finer level or drops one. Textures wrap around, so moving computes just the newly exposed strips.
/// </summary>
public partial class Terrain : Node3D, IGround
{
    public const int Levels = 9;

    /// <summary>Render layer of the land, for decals that must not cover what stands on it.</summary>
    public const uint DecalLayer = 2;
    public const int Cells = 512, Half = Cells / 2;
    private const int Size = Cells + 16;        // texture size; the margin serves normals and movement
    private const int Snap = 8;                 // grids move in steps of the compute group size
    private const int Chunk = 64;
    private const float FinestCell = (float)Viewpoint.ViewUnits / Cells; // render units, at normal height
    private const double FadeSeconds = 0.35;

    // Worst-case iterations per frame. The upper limit keeps a frame far below the ~2 s after which
    // Windows resets the graphics driver, even on much slower GPUs.
    private const double MinBudget = 3e8, MaxBudget = 8e9;
    private const int RowStep = 48;

    private sealed class Level
    {
        public int K = int.MinValue;            // exponent of the cell size
        public BigInteger X, Y;                 // grid centre in cells, a multiple of Snap
        public bool Valid;                      // all samples present for the centre
        public int Row;                         // progress of a full computation
        public double Fade;                     // 0: looks like the next coarser level, 1: full detail
        public bool Shown;
        public float Cell, PosX, PosZ, Blend, Reach, BoundsCell;
        public Rid Field, Shape, Tint;
        public readonly (float D, float Nu)[] Samples = new (float, float)[Size * Size]; // CPU cache, D < 0: unknown
        public bool BoundsDue;
        public readonly Texture2Drd ShapeTexture = new(), TintTexture = new();
        public readonly ShaderMaterial Material = new();
        public readonly Node3D Root = new();
        public readonly List<(MeshInstance3D Node, int X, int Z)> Chunks = [];
        public double PlaneCell => Math.ScaleB(1, K);
        public int MaxIterations => Reference.IterationsFor(PlaneCell * Cells);
    }

    private readonly Level[] _slots = [.. Enumerable.Range(0, Levels).Select(_ => new Level())];
    private FractalCompute? _fractal;
    private ShapeCompute? _shaper;
    private volatile bool _ready;
    private ReferenceTracker? _tracker;
    private Reference? _reference;
    private Viewpoint _view = new(BigComplex.Zero(Places.Bits), 1);
    private double _budget = 2e9;
    private int _finest = int.MinValue;
    private double _detail;                 // extra grids for flying low, 0 to 2
    private int _top = int.MinValue;        // outermost level shown
    private bool _reshape;
    private Rules _rules = Rules.Default;

    /// <summary>Settings of the world that affect heights.</summary>
    public Rules Rules
    {
        get => _rules;
        set
        {
            _reshape |= _rules.Shape != value.Shape;
            _rules = value;
            SetParameter("water_level", value.Water);
            SetParameter("flatten", value.Flatten);
            SetParameter("plateau", value.Plateau);
            SetParameter("cave", value.Cave);
            SetParameter("solid", value.Solid);
            SetParameter("tunnel", value.TunnelWidth * (float)value.Shape.Steepness);
            _floor.Visible = value.Cave > 0;
            SetParameter("ridge", value.Shape.Ridge);
        }
    }

    private double Unit => _view.Unit;

    /// <summary>True while any grid level is missing or still blending in.</summary>
    public bool Busy { get; private set; } = true;

    /// <summary>True once there is ground to stand on.</summary>
    public bool HasGround => _top != int.MinValue;

    /// <summary>Number of levels the finest grids lag behind, for performance tests.</summary>
    public int Missing { get; private set; }

    public void SetParameter(string name, Variant value)
    {
        var known = ShaderNames.Of(name);
        foreach (var s in _slots) s.Material.SetShaderParameter(known, value);
        _floorMaterial.SetShaderParameter(known, value);
        foreach (var m in Guests) m.SetShaderParameter(known, value);
    }

    /// <summary>Materials of things on the land, which get the same parameters. Add them before the first parameter is set.</summary>
    public List<ShaderMaterial> Guests { get; } = [];

    /// <summary>Gives a map the grids of all levels and the rules of the heights.</summary>
    /// <returns>Distance up to which there is data.</returns>
    public float FillMap(ShaderMaterial m)
    {
        var levels = ShownLevels();
        var grids = new Godot.Collections.Array();
        var places = new Godot.Vector4[Levels];
        for (int i = 0; i < Levels; i++)
        {
            var s = levels[Math.Min(i, levels.Length - 1)];
            grids.Add(s.ShapeTexture);
            places[i] = Place(s);
        }
        m.SetParameter("grids", grids);
        m.SetParameter("places", places);
        m.SetParameter("count", levels.Length);
        m.SetParameter("half_cells", (float)Half);
        m.SetParameter("cell", levels[0].Cell);
        m.SetParameter("cave", _rules.Cave);
        m.SetParameter("tunnel", _rules.TunnelWidth * (float)_rules.Shape.Steepness);
        m.SetParameter("solid", _rules.Solid);
        m.SetParameter("ridge", _rules.Shape.Ridge);
        m.SetParameter("water_level", _rules.Water);
        return 0.9f * Half * levels[^1].Cell;
    }

    /// <summary>For compute shaders: position, texel and blending of all grids, as in scatter.glsl, and their textures.</summary>
    /// <returns>Number of grids, and cell size of the finest.</returns>
    public (int Count, float Cell) CopyGrids(float[] target, Rid[] shapes, Rid[] tints)
    {
        var levels = ShownLevels();
        for (int i = 0; i < Levels; i++)
        {
            var s = levels[Math.Min(i, levels.Length - 1)];
            var p = Place(s);
            (target[i * 4], target[i * 4 + 1], target[i * 4 + 2], target[i * 4 + 3]) = (p.X, p.Y, p.Z, p.W);
            target[(Levels + i) * 4] = s.Blend;
            (shapes[i], tints[i]) = (s.Shape, s.Tint);
        }
        return (levels.Length, levels[0].Cell);
    }

    /// <summary>From fine to coarse. Only if <see cref="HasGround"/>.</summary>
    private Level[] ShownLevels()
    {
        int first = _finest;
        while (!Slot(first).Shown || Slot(first).K != first) first++; // the last one is there, see HasGround
        return [.. Enumerable.Range(first, _top + 1 - first).Select(Slot)];
    }

    /// <summary>Position of a grid in the scene, and the texel there.</summary>
    private static Godot.Vector4 Place(Level s) => new(s.PosX, s.PosZ, Lattice.Mod(s.X, Size), Lattice.Mod(s.Y, Size));

    /// <summary>Switches between the shader with and without mist, so that no mist costs nothing.</summary>
    public void SetMist(float amount, float height, float hazeDensity)
    {
        bool on = amount > 0;
        if (on && _mistShader == null)
        {
            _mistShader = new Shader { Code = _shader!.Code.Replace("shader_type spatial;", "shader_type spatial;\n#define MIST") };
        }
        bool cave = _rules.Cave > 0;
        if (cave) _caveShader ??= new Shader { Code = _shader!.Code.Replace("shader_type spatial;", "shader_type spatial;\nrender_mode cull_front;\n#define CAVE") };
        foreach (var s in _slots) s.Material.Shader = cave ? _caveShader : on ? _mistShader : _shader;
        SetParameter("mist_amount", amount);
        SetParameter("mist_height", height);
        SetParameter("haze_density", hazeDensity);
    }

    private Shader? _shader, _mistShader, _caveShader;
    private readonly ShaderMaterial _floorMaterial = new();
    private readonly MeshInstance3D _floor = new() { Visible = false, Mesh = new PlaneMesh { Size = Godot.Vector2.One * 6000 } };

    private static PlaneMesh ChunkMesh(int parts) => new() { Size = Godot.Vector2.One * Chunk, SubdivideWidth = parts - 1, SubdivideDepth = parts - 1 };
    private readonly PlaneMesh _fineMesh = ChunkMesh(Chunk), _coarseMesh = ChunkMesh(Chunk / 2);
    private bool _coarse;

    /// <summary>Draws only every second point of the grids, for slower graphics cards. Colours and light keep their detail.</summary>
    public bool Coarse
    {
        get => _coarse;
        set
        {
            if (value == _coarse) return;
            _coarse = value;
            foreach (var (node, _, _) in _slots.SelectMany(s => s.Chunks)) node.Mesh = value ? _coarseMesh : _fineMesh;
        }
    }

    /// <summary>Seconds per frame from which on less land is computed at once.</summary>
    public double SlowFrame { get; set; } = 0.012;

    private Level Slot(int k) => _slots[((k % Levels) + Levels) % Levels];

    public override void _Ready()
    {
        _shader = GD.Load<Shader>("res://shaders/terrain.gdshader");
        _floorMaterial.Shader = GD.Load<Shader>("res://shaders/floor.gdshader");
        _floor.MaterialOverride = _floorMaterial;
        AddChild(_floor);
        for (int i = 0; i < Levels; i++)
        {
            var level = _slots[i];
            var next = _slots[(i + 1) % Levels];
            var m = level.Material;
            m.Shader = _shader;
            m.SetParameter("shape_fine", level.ShapeTexture);
            m.SetParameter("tint_fine", level.TintTexture);
            m.SetParameter("shape_coarse", next.ShapeTexture);
            m.SetParameter("tint_coarse", next.TintTexture);
            m.SetParameter("half_cells", Half);
            AddChild(level.Root);
            level.Root.Visible = false;
            for (int cz = -Half; cz < Half; cz += Chunk)
            {
                for (int cx = -Half; cx < Half; cx += Chunk)
                {
                    var node = new MeshInstance3D
                    {
                        Layers = 1 | DecalLayer,
                        Mesh = _fineMesh, MaterialOverride = m, Position = new Godot.Vector3(cx + Chunk / 2, 0, cz + Chunk / 2),
                    };
                    level.Root.AddChild(node);
                    level.Chunks.Add((node, cx, cz));
                }
            }
        }
        RenderingServer.CallOnRenderThread(Callable.From(() =>
        {
            var rd = RenderingServer.GetRenderingDevice();
            _fractal = new FractalCompute(rd);
            _shaper = new ShapeCompute(rd);
            foreach (var s in _slots)
            {
                s.Field = _fractal.CreateTexture(Size);
                s.Shape = _fractal.CreateTexture(Size);
                s.Tint = _fractal.CreateTexture(Size);
                s.ShapeTexture.TextureRdRid = s.Shape;
                s.TintTexture.TextureRdRid = s.Tint;
            }
            _ready = true;
        }));
    }

    /// <summary>Call after a jump to another place.</summary>
    public void Reset(Viewpoint view)
    {
        if (_tracker == null) _tracker = new ReferenceTracker(view);
        else _tracker.Reset(view);
    }

    /// <summary>Updates all grids for this frame.</summary>
    /// <param name="clearance">Height above ground; skimming low adds finer grids.</param>
    public void Follow(Viewpoint view, float clearance, double delta)
    {
        if (!_ready || _tracker == null) return;
        _view = view;
        _tracker.Update(view);
        if (!ReferenceEquals(_reference, _tracker.Reference))
        {
            var orbit = (_reference = _tracker.Reference).Orbit;
            RenderingServer.CallOnRenderThread(Callable.From(() => _fractal!.SetOrbit(orbit)));
        }

        // Flying low over hills, the height changes all the time. Finer grids stay for a while, or the land would keep changing.
        _detail = Math.Max(Math.Clamp(Math.Log2(7 / Math.Max(clearance, 0.1)), 0, 2), _detail - 0.1 * delta);
        double detail = _detail;
        double wanted = Math.Log2(FinestCell * Unit) - detail;
        // The margin stops a level from being added and dropped in turn.
        if (Math.Ceiling(wanted) < _finest || Math.Ceiling(wanted - 0.2) > _finest) _finest = (int)Math.Ceiling(wanted);

        Compute(delta);
        if (_reshape)
        {
            _reshape = false;
            foreach (var s in _slots)
            {
                s.BoundsDue = true;
                if (s.Valid) ShapeRegion(s, -Size / 2, -Size / 2, Size, Size);
            }
        }
        Arrange(wanted, delta);
    }

    private void Compute(double delta)
    {
        _budget = Math.Clamp(_budget * (delta > SlowFrame ? 0.7 : 1.15), MinBudget, MaxBudget);
        double left = _budget;
        for (int k = _finest + Levels - 1; k >= _finest; k--) // coarse to fine, so there is always ground
        {
            var s = Slot(k);
            if (s.K != k) (s.K, s.Valid, s.Row, s.Fade) = (k, false, 0, 0);
            var x = SnapCenter(_view.Point.Re, k);
            var y = SnapCenter(_view.Point.Im, k);
            if (s.Valid)
            {
                var (dx, dy) = (x - s.X, y - s.Y);
                if (dx.IsZero && dy.IsZero) continue;
                if (BigInteger.Abs(dx) < Cells / 4 && BigInteger.Abs(dy) < Cells / 4)
                {
                    left -= Shift(s, (int)dx, (int)dy);
                    continue;
                }
                (s.Valid, s.Row, s.Fade) = (false, 0, 0); // moved too far, start again
            }
            if (s.Row > 0 && (BigInteger.Abs(x - s.X) > Cells / 4 || BigInteger.Abs(y - s.Y) > Cells / 4)) s.Row = 0;
            if (s.Row == 0) (s.X, s.Y) = (x, y);
            while (left > 0 && s.Row < Size)
            {
                int rows = Math.Min(RowStep, Size - s.Row);
                left -= Region(s, -Size / 2, s.Row - Size / 2, Size, rows);
                s.Row += rows;
            }
            if (s.Row < Size) break; // out of budget
            s.Valid = true;
            ShapeRegion(s, -Size / 2, -Size / 2, Size, Size);
        }
    }

    private static BigInteger SnapCenter(BigInteger v, int k) =>
        Lattice.Floor(v + (BigInteger.One << (Bits + k + 2)), Bits, k + 3) * Snap;

    private const int Bits = 256;

    /// <summary>Moves a complete grid and computes the strips that come into range.</summary>
    private double Shift(Level s, int dx, int dy)
    {
        s.X += dx;
        s.Y += dy;
        const int h = Size / 2;
        double cost = 0;
        // Shaping looks at neighbours, so it also redoes one step of the adjoining old area.
        if (dx != 0)
        {
            int w = Math.Abs(dx), x = dx > 0 ? h - w : -h;
            cost += Region(s, x, -h, w, Size);
            if (dy == 0) ShapeRegion(s, dx > 0 ? x - Snap : x, -h, w + Snap, Size);
        }
        if (dy != 0)
        {
            int w = Math.Abs(dy), y = dy > 0 ? h - w : -h;
            cost += Region(s, -h, y, Size, w);
            ShapeRegion(s, -h, dy > 0 ? y - Snap : y, Size, w + Snap);
            if (dx != 0) ShapeRegion(s, dx > 0 ? h - dx - Snap : -h, -h, Math.Abs(dx) + Snap, Size);
        }
        return cost;
    }

    /// <summary>Splits a region, given relative to the grid centre, where it wraps around the texture.</summary>
    private static IEnumerable<(int X, int Y, Vector2I Texel, Vector2I Count)> Pieces(Level s, int x, int y, int w, int h)
    {
        int tx = Lattice.Mod(s.X + x, Size), ty = Lattice.Mod(s.Y + y, Size);
        int w1 = Math.Min(w, Size - tx), h1 = Math.Min(h, Size - ty);
        foreach (var (oy, py, ch) in new[] { (0, ty, h1), (h1, 0, h - h1) })
            foreach (var (ox, px, cw) in new[] { (0, tx, w1), (w1, 0, w - w1) })
                if (cw > 0 && ch > 0) yield return (x + ox, y + oy, new Vector2I(px, py), new Vector2I(cw, ch));
    }

    private double Region(Level s, int x, int y, int w, int h)
    {
        var reference = _reference!;
        var point = reference.Point.ToComplex();
        var field = s.Field;
        double cell = s.PlaneCell;
        int max = s.MaxIterations;
        s.BoundsDue = true;
        foreach (var p in Pieces(s, x, y, w, h))
        {
            for (int row = 0; row < p.Count.Y; row++)
                Array.Fill(s.Samples, (-1, 0), (p.Texel.Y + row) * Size + p.Texel.X, p.Count.X);
            var first = Lattice.OffsetFrom(s.X + p.X, s.Y + p.Y, s.K, reference.Point);
            RenderingServer.CallOnRenderThread(Callable.From(() =>
                _fractal!.Dispatch(Kernel.Perturb, field, p.Texel, p.Count, first, point, cell, max)));
        }
        return (double)w * h * max;
    }

    private void ShapeRegion(Level s, int x, int y, int w, int h)
    {
        var (field, shape, tint, settings, cell) = (s.Field, s.Shape, s.Tint, _rules.Shape, s.PlaneCell);
        foreach (var p in Pieces(s, x, y, w, h))
        {
            var spot = Spot.Of(s.X + p.X, s.Y + p.Y, s.K);
            RenderingServer.CallOnRenderThread(Callable.From(() =>
                _shaper!.Dispatch(field, shape, tint, p.Texel, p.Count, settings, cell, spot)));
        }
    }

    private static void Hide(Level s) => s.Shown = s.Root.Visible = false;

    /// <summary>Places the grids and sets what the shader needs to know about them.</summary>
    private void Arrange(double wanted, double delta)
    {
        // A grid needs the next coarser one to blend into. While a new outermost one is still being computed, which may take
        // several frames, the next ones do without it.
        bool Usable(int k) => Slot(k) is { Valid: true } s && s.K == k
            && BigInteger.Abs(SnapCenter(_view.Point.Re, k) - s.X) < Half && BigInteger.Abs(SnapCenter(_view.Point.Im, k) - s.Y) < Half;
        int last = _finest + Levels - 1, top = last;
        while (top >= _finest && !Usable(top)) Hide(Slot(top--));
        bool chain = true, settled = top == last;
        _top = top >= _finest ? top : int.MinValue;
        Missing = top >= _finest ? 0 : Levels;
        for (int k = top; k >= _finest; k--)
        {
            var s = Slot(k);
            chain &= Usable(k);
            s.Shown = s.Root.Visible = chain;
            if (!chain)
            {
                Missing++;
                settled = false;
                continue;
            }
            // Only blend in once the coarser grid is complete itself, or the edges would not match.
            if (k == top) s.Fade = 1;
            else if (Slot(k + 1).Fade >= 1) s.Fade = Math.Min(1, s.Fade + delta / FadeSeconds);
            settled &= s.Fade >= 1;
            // The finest grid blends out before it is dropped again.
            double size = k == _finest ? Math.Clamp((k - wanted) / 0.3, 0, 1) : 1;
            s.Blend = (float)(Mathf.SmoothStep(0, 1, s.Fade) * size);
            s.Cell = (float)(s.PlaneCell / Unit);
            var center = Lattice.OffsetFrom(s.X, s.Y, k, _view.Point) / Unit;
            (s.PosX, s.PosZ) = ((float)center.Real, (float)center.Imaginary);
            s.Root.Position = new Godot.Vector3(s.PosX, 0, s.PosZ);
            s.Root.Scale = new Godot.Vector3(s.Cell, 1, s.Cell);
        }
        Busy = !settled || _reshape;

        for (int k = top; k >= _finest; k--)
        {
            var s = Slot(k);
            if (!s.Shown) break;
            var m = s.Material;
            m.SetParameter("cell_size", s.Cell);
            m.SetParameter("level_position", new Godot.Vector2(s.PosX, s.PosZ));
            m.SetParameter("base_fine", new Godot.Vector2(Lattice.Mod(s.X, Size), Lattice.Mod(s.Y, Size)));
            m.SetParameter("base_coarse", new Godot.Vector2(Lattice.Mod(s.X / 2, Size), Lattice.Mod(s.Y / 2, Size)));
            m.SetParameter("fade", s.Blend);
            m.SetParameter("outermost", k == top);

            // The part covered by the next finer grid is cut out.
            var hole = new Rect2();
            if (k > _finest && Slot(k - 1) is { Shown: true } fine)
            {
                float half = (Half - 3) * fine.Cell; // overlap where both look the same, so no gaps show
                hole = new Rect2(fine.PosX - half, fine.PosZ - half, 2 * half, 2 * half);
            }
            m.SetParameter("hole", new Godot.Vector4(hole.Position.X, hole.Position.Y, hole.End.X, hole.End.Y));
            foreach (var (node, x, z) in s.Chunks)
            {
                var area = new Rect2(s.PosX + x * s.Cell, s.PosZ + z * s.Cell, Chunk * s.Cell, Chunk * s.Cell);
                node.Visible = !hole.Encloses(area);
            }
            if (s.BoundsDue || s.Cell > s.BoundsCell * 1.1f) UpdateBounds(s);
        }
        SetNoise();
        SetRock();
    }

    /// <summary>
    /// Keeps the culling bounds around the terrain. Heights change by a bounded amount per distance,
    /// so the height at the centre limits the height everywhere else.
    /// </summary>
    private void UpdateBounds(Level s)
    {
        (s.BoundsDue, s.BoundsCell) = (false, s.Cell);
        float reach = Math.Abs(GridHeight(s, 0, 0).X) + 8 * (float)_rules.Shape.Steepness * Cells * s.Cell;
        if (reach < s.Reach && reach > s.Reach / 2) return; // avoid needless updates
        s.Reach = reach * 1.2f;
        var bounds = new Aabb(-Chunk / 2f, -s.Reach, -Chunk / 2f, Chunk, 2 * s.Reach, Chunk);
        foreach (var (node, _, _) in s.Chunks) node.CustomAabb = bounds;
    }

    /// <summary>Surface texture: noise octaves tied to the plane, faded in and out as the scale changes.</summary>
    private void SetNoise()
    {
        const int octaves = 9, wrap = 1024;
        const float smallest = 0.0375f;
        double exact = Math.Log2(smallest * Unit);
        int first = (int)Math.Floor(exact);
        var bases = new Godot.Vector2[octaves];
        var sizes = new float[octaves];
        var weights = new float[octaves];
        for (int i = 0; i < octaves; i++)
        {
            double x = first + i - exact; // octaves above the smallest size, from -1 to octaves - 1
            sizes[i] = smallest * MathF.Pow(2, (float)x);
            weights[i] = Mathf.SmoothStep(-1, 0, (float)x) * (1 - Mathf.SmoothStep(octaves - 2, octaves - 1, (float)x)) * 0.2f;
            bases[i] = new Godot.Vector2((float)Lattice.Modulo(_view.Point.Re, Bits, first + i, wrap),
                (float)Lattice.Modulo(_view.Point.Im, Bits, first + i, wrap));
        }
        SetParameter("noise_base", bases);
        SetParameter("noise_size", sizes);
        SetParameter("noise_weight", weights);
        SetParameter("octave_shift", (float)(first - exact));
        SetCloseNoise(first, exact, smallest, weights[0]);
        SetClouds();
    }

    /// <summary>
    /// Finer octaves for ground seen from close by. The last one is the smallest of the others again, with the weight that it
    /// lacks there, as it fades out while growing smaller.
    /// </summary>
    private void SetCloseNoise(int first, double exact, float smallest, float given)
    {
        const int octaves = 4, wrap = 1024;
        var bases = new Godot.Vector2[octaves];
        float[] sizes = new float[octaves], weights = new float[octaves];
        for (int i = 0; i < octaves; i++)
        {
            int index = first + i - (octaves - 1);
            float x = (float)(index - exact);
            sizes[i] = smallest * MathF.Pow(2, x);
            weights[i] = i == octaves - 1 ? 0.2f - given : Mathf.SmoothStep(-octaves, 1 - octaves, x) * 0.2f;
            bases[i] = new Godot.Vector2((float)Lattice.Modulo(_view.Point.Re, Bits, index, wrap), (float)Lattice.Modulo(_view.Point.Im, Bits, index, wrap));
        }
        SetParameter("close_base", bases);
        SetParameter("close_size", sizes);
        SetParameter("close_weight", weights);
    }

    /// <summary>Noise octaves of the clouds, see clouds.gdshaderinc.</summary>
    private void SetClouds()
    {
        const int octaves = 8, wrap = 1024;
        const float smallest = 6.25f;
        double exact = Math.Log2(smallest * Unit);
        int first = (int)Math.Floor(exact);
        var bases = new Godot.Vector2[octaves];
        float[] sizes = new float[octaves], weights = new float[octaves], detail = new float[octaves];
        for (int i = 0; i < octaves; i++)
        {
            float x = (float)(first + i - exact); // octaves above the smallest size, from -1 to octaves - 1
            sizes[i] = smallest * MathF.Pow(2, x);
            weights[i] = Mathf.SmoothStep(2.5f, 5.5f, x) * (1 - Mathf.SmoothStep(octaves - 2, octaves - 1, x));
            detail[i] = Mathf.SmoothStep(-1, 0, x) * (1 - Mathf.SmoothStep(3, 5, x)) * (0.4f + 0.2f * x);
            bases[i] = new Godot.Vector2((float)Lattice.Modulo(_view.Point.Re, Bits, first + i, wrap),
                (float)Lattice.Modulo(_view.Point.Im, Bits, first + i, wrap));
        }
        SetParameter("cloud_base", bases);
        SetParameter("cloud_size", sizes);
        SetParameter("cloud_weight", Share(weights));
        SetParameter("cloud_detail", Share(detail));

        static float[] Share(float[] w)
        {
            float sum = w.Sum();
            return [.. w.Select(v => v / sum)];
        }
    }

    /// <summary>A random number for each cell of a cube of 64, which repeats.</summary>
    public static ImageTexture3D CloudTexture()
    {
        const int side = 64;
        var random = new Random(1);
        var layers = new Godot.Collections.Array<Image>();
        for (int i = 0; i < side; i++)
        {
            var bytes = new byte[side * side];
            random.NextBytes(bytes);
            layers.Add(Image.CreateFromData(side, side, false, Image.Format.R8, bytes));
        }
        var texture = new ImageTexture3D();
        texture.Create(Image.Format.R8, side, side, side, false, layers);
        return texture;
    }

    /// <summary>
    /// Ground height at a render position, evaluated on the CPU. Follows the drawn surface: same grid
    /// level, same grid vertices and same blending as terrain.gdshader.
    /// </summary>
    public float GroundHeight(float x, float z) => BlendedHeight(x, z) is var h ? _rules.Flattened(h.X, h.Y, Inside(x, z, InsideShare)) : 0;

    // Heights for the simulation. Its ticks fall between the frames, so its position and scale differ a
    // little from those of the grids.

    public bool Covers(Viewpoint view) => HasGround && view.OffsetTo(_view.Point).Magnitude < 5000 && view.Unit / Unit is > 0.25 and < 4;

    public float Height(Viewpoint view, float x, float z)
    {
        var (gx, gz, scale) = ToGrids(view, x, z);
        var h = BlendedHeight(gx, gz);
        return _rules.Flattened(h.X / scale, h.Y, Inside(gx, gz, InsideShare));
    }

    /// <summary>The height on a coarse grid, about 3 units per cell.</summary>
    public float Land(Viewpoint view, float x, float z)
    {
        var (gx, gz, scale) = ToGrids(view, x, z);
        for (int k = _finest; k < _finest + Levels; k++)
        {
            var s = Slot(k);
            if (s.K != k || !s.Shown || s.Cell < 2) continue;
            float u = (gx - s.PosX) / s.Cell, w = (gz - s.PosZ) / s.Cell;
            if (Math.Max(Math.Abs(u), Math.Abs(w)) >= Half) continue; // just after a jump, only coarser grids reach this far
            var h = GridHeight(s, u, w);
            return _rules.Flattened(h.X / scale, h.Y, Inside(gx, gz, InsideShare));
        }
        return 0;
    }

    public bool CoastInReach(Viewpoint view) => _tracker!.CoastInReach(view);

    private (float X, float Z, float Scale) ToGrids(Viewpoint view, float x, float z)
    {
        var o = _view.OffsetTo(view.Point);
        double scale = view.Unit / Unit;
        return ((float)(o.Real + x * scale), (float)(o.Imaginary + z * scale), (float)scale);
    }

    /// <summary>x = height before flattening, y = iteration count.</summary>
    private Godot.Vector2 BlendedHeight(float x, float z)
    {
        for (int k = _finest; k < _finest + Levels; k++)
        {
            var s = Slot(k);
            if (s.K != k || !s.Shown) continue;
            float u = (x - s.PosX) / s.Cell, w = (z - s.PosZ) / s.Cell, r = Math.Max(Math.Abs(u), Math.Abs(w)) / Half;
            if (r >= 1) continue;
            var h = GridHeight(s, u, w);
            if (k == _top) return h;
            float t = Math.Max(Mathf.SmoothStep(0.75f, 0.98f, r), 1 - s.Blend);
            if (t <= 0) return h;
            var c = Slot(k + 1);
            return h.Lerp(GridHeight(c, (x - c.PosX) / c.Cell, (z - c.PosZ) / c.Cell), t);
        }
        return Godot.Vector2.Zero;
    }

    private Godot.Vector2 GridHeight(Level s, float u, float w)
    {
        double cell = s.PlaneCell;
        var fetch = Samples(s);
        var spot = Spot.Of(s.X, s.Y, s.K);
        int iu = (int)MathF.Floor(u), iw = (int)MathF.Floor(w);
        Godot.Vector2 At(int a, int b) =>
            new((float)_rules.Shape.SmoothedHeight((i, j) => fetch(a + i, b + j), cell, spot.Move(a, b)) * s.Cell, (float)fetch(a, b).Nu);
        return At(iu, iw).Lerp(At(iu + 1, iw), u - iu).Lerp(At(iu, iw + 1).Lerp(At(iu + 1, iw + 1), u - iu), w - iw);
    }

    /// <summary>The two grids used for <see cref="Rules.Solid"/>, and the share of the coarser one.</summary>
    private (Level Fine, Level Coarse, float Mix) RockGrids()
    {
        int k = _finest;
        while (k < _top && (Slot(k).K != k || !Slot(k).Shown || Slot(k).Cell < Rules.RockCell / 2)) k++;
        // While zooming in, the finer grid takes over until its cells reach the nominal size, when the next one appears.
        return (Slot(k), Slot(Math.Min(k + 1, _top)), Math.Clamp(1 - MathF.Log2(Slot(k).Cell / (Rules.RockCell / 2)), 0, 1));
    }

    /// <param name="shares">For a grid, the share of the inside at its vertices.</param>
    private float Inside(float x, float z, Func<Level, Func<int, int, float>> shares)
    {
        if (!_rules.Solid || !HasGround) return 0;
        var (fine, coarse, mix) = RockGrids();
        float At(Level s, float u, float w)
        {
            var share = shares(s);
            int a = (int)MathF.Floor(u), b = (int)MathF.Floor(w);
            return Mathf.Lerp(Mathf.Lerp(share(a, b), share(a + 1, b), u - a), Mathf.Lerp(share(a, b + 1), share(a + 1, b + 1), u - a), w - b);
        }
        float u = (x - fine.PosX) / fine.Cell, w = (z - fine.PosZ) / fine.Cell, v = (x - coarse.PosX) / coarse.Cell, y = (z - coarse.PosZ) / coarse.Cell;
        if (Math.Max(Math.Abs(v), Math.Abs(y)) > 0.95f * Half) return 0;
        mix = Math.Max(mix, Mathf.SmoothStep(0.75f, 0.95f, Math.Max(Math.Abs(u), Math.Abs(w)) / Half));
        return Mathf.Lerp(mix < 1 ? At(fine, u, w) : 0, mix > 0 ? At(coarse, v, y) : 0, mix);
    }

    private Func<int, int, float> InsideShare(Level s)
    {
        var fetch = Samples(s);
        return (a, b) => (float)TerrainShape.Inside((i, j) => fetch(a + i, b + j));
    }

    /// <summary>Samples of a grid by vertex, computed when first needed.</summary>
    private Func<int, int, Sample> Samples(Level s)
    {
        var center = Lattice.OffsetFrom(s.X, s.Y, s.K, _reference!.Point);
        int baseX = Lattice.Mod(s.X, Size) + Size, baseY = Lattice.Mod(s.Y, Size) + Size;
        return (a, b) =>
        {
            ref var cached = ref s.Samples[(baseY + b) % Size * Size + (baseX + a) % Size];
            if (cached.D < 0)
            {
                var q = _reference.Sample(center + new Complex(a, b) * s.PlaneCell, s.PlaneCell, s.MaxIterations);
                cached = ((float)q.D, (float)q.Nu);
            }
            return new Sample(cached.D, cached.Nu, 0);
        };
    }

    private void SetRock()
    {
        if (!_rules.Solid || !HasGround) return;
        var (fine, coarse, mix) = RockGrids();
        foreach (var m in _slots.Select(s => s.Material))
        {
            m.SetParameter("rock_a", fine.ShapeTexture);
            m.SetParameter("rock_b", coarse.ShapeTexture);
            m.SetParameter("rock_place_a", Place(fine));
            m.SetParameter("rock_place_b", Place(coarse));
            m.SetParameter("rock_cell", fine.Cell);
            m.SetParameter("rock_cell_b", coarse.Cell); // the same grid twice if there is only one, just after a jump
            m.SetParameter("rock_mix", mix);
        }
    }

    /// <summary>Test only: state of all levels.</summary>
    public string Describe() => string.Join("; ", Enumerable.Range(_finest, Levels).Select(k => Slot(k)).Select(s =>
        $"k {s.K} valid {s.Valid} row {s.Row} fade {s.Fade:0.00} limit {s.MaxIterations}")) + $"; budget {_budget:0.0e+0}";

    /// <summary>Test only: height before flattening and upward part of the normal that decides about materials at some places, read back from the GPU.</summary>
    public (float Height, float Level)[] Drawn(Godot.Vector2[] places)
    {
        var rd = RenderingServer.GetRenderingDevice();
        var shown = ShownLevels();
        var data = new Dictionary<Level, (float[] Shape, float[] Tint)>();
        float[] Read(Rid r) => System.Runtime.InteropServices.MemoryMarshal.Cast<byte, float>(rd.TextureGetData(r, 0)).ToArray();
        (float[] Shape, float[] Tint) Data(Level s) => data.TryGetValue(s, out var d) ? d : data[s] = (Read(s.Shape), Read(s.Tint));
        (float, float) At(Level s, Godot.Vector2 p)
        {
            var (d, tint) = Data(s);
            float u = (p.X - s.PosX) / s.Cell, w = (p.Y - s.PosZ) / s.Cell;
            int a = (int)MathF.Floor(u), b = (int)MathF.Floor(w);
            float Mix(float[] d, int channel)
            {
                float T(int i, int j) => d[((Lattice.Mod(s.Y, Size) + Size + b + j) % Size * Size + (Lattice.Mod(s.X, Size) + Size + a + i) % Size) * 4 + channel];
                return Mathf.Lerp(Mathf.Lerp(T(0, 0), T(1, 0), u - a), Mathf.Lerp(T(0, 1), T(1, 1), u - a), w - b);
            }
            return (Mix(d, 0) * s.Cell, Mix(tint, 2));
        }
        return [.. places.Select(p =>
        {
            int i = Array.FindIndex(shown, l => Math.Max(Math.Abs(p.X - l.PosX), Math.Abs(p.Y - l.PosZ)) < 0.98f * Half * l.Cell);
            if (i < 0) i = shown.Length - 1;
            var (h, n) = At(shown[i], p);
            if (i == shown.Length - 1) return (h, n);
            float r = Math.Max(Math.Abs(p.X - shown[i].PosX), Math.Abs(p.Y - shown[i].PosZ)) / (Half * shown[i].Cell);
            float t = Math.Max(Mathf.SmoothStep(0.75f, 0.98f, r), 1 - shown[i].Blend);
            if (t <= 0) return (h, n);
            var (h2, n2) = At(shown[i + 1], p);
            return (Mathf.Lerp(h, h2, t), Mathf.Lerp(n, n2, t));
        })];
    }

    /// <summary>Test only: compares drawn heights, read back from the GPU, with the collision heights.</summary>
    public (float Worst, int Invalid, bool OutOfBounds) CheckHeights(Random random, float waterLevel)
    {
        var rd = RenderingServer.GetRenderingDevice();
        if (_rules.Cave > 0) waterLevel = -3; // as in the shader: deeper inside the rock nothing is visible
        float worst = 0;
        int invalid = 0;
        bool outside = false;
        var shown = Enumerable.Range(_finest, Levels).Select(Slot).Where(s => s.Shown).ToArray();
        if (shown.Length == 0) return (0, 0, false); // just after a jump, before the first grid is ready
        var data = shown.ToDictionary(s => s, s =>
            System.Runtime.InteropServices.MemoryMarshal.Cast<byte, float>(rd.TextureGetData(s.Shape, 0)).ToArray());

        var bases = shown.ToDictionary(s => s, s => (X: Lattice.Mod(s.X, Size) + Size, Y: Lattice.Mod(s.Y, Size) + Size));
        float Texel(Level s, int a, int b, int channel = 0) =>
            data[s][((bases[s].Y + b) % Size * Size + (bases[s].X + a) % Size) * 4 + channel] * (channel == 0 ? s.Cell : 1);
        float Drawn(Level s, float x, float z)
        {
            float u = (x - s.PosX) / s.Cell, w = (z - s.PosZ) / s.Cell;
            int a = (int)MathF.Floor(u), b = (int)MathF.Floor(w);
            return Mathf.Lerp(Mathf.Lerp(Texel(s, a, b), Texel(s, a + 1, b), u - a),
                Mathf.Lerp(Texel(s, a, b + 1), Texel(s, a + 1, b + 1), u - a), w - b);
        }
        Parallel.ForEach(shown, s =>
        {
            int bad = 0;
            float highest = 0;
            for (int b = -Half; b <= Half; b++)
            {
                for (int a = -Half; a <= Half; a++)
                {
                    float h = Texel(s, a, b);
                    if (!float.IsFinite(h)) bad++;
                    else highest = Math.Max(highest, Math.Abs(h));
                }
            }
            lock (data)
            {
                invalid += bad;
                outside |= highest > s.Reach;
            }
        });
        for (int i = 0; i < 300; i++)
        {
            // Mostly near the viewer, some far away
            float range = 20 * MathF.Pow(2, random.Next(6));
            float x = (random.NextSingle() - .5f) * range, z = (random.NextSingle() - .5f) * range;
            var s = shown.First(l => Math.Max(Math.Abs(x - l.PosX), Math.Abs(z - l.PosZ)) < Half * l.Cell);
            float drawn = Drawn(s, x, z), nu = BlendedHeight(x, z).Y;
            if (s != shown[^1])
            {
                float r = Math.Max(Math.Abs(x - s.PosX), Math.Abs(z - s.PosZ)) / (Half * s.Cell);
                float t = Math.Max(Mathf.SmoothStep(0.75f, 0.98f, r), 1 - s.Blend);
                drawn = Mathf.Lerp(drawn, Drawn(shown[Array.IndexOf(shown, s) + 1], x, z), t);
            }
            // Relative to the cell size, as distant grids are coarse
            float inside = Inside(x, z, l => (c, d) => Texel(l, c, d, 3)), height = Math.Max(GroundHeight(x, z), waterLevel);
            float shownHeight = Math.Max(_rules.Flattened(drawn, nu, inside), waterLevel);
            if (_rules.Solid)
            {
                // At the very edge of the set, rounding decides whether a sample counts as inside. One sample may differ,
                // which is up to 9/81 of the share.
                shownHeight = Math.Clamp(height, Math.Max(_rules.Flattened(drawn, nu, inside + 0.112f), waterLevel),
                    Math.Max(_rules.Flattened(drawn, nu, inside - 0.112f), waterLevel));
            }
            float error = Math.Abs(shownHeight - height) / Math.Max(s.Cell / FinestCell, 1);
            if (!(error <= worst)) worst = error;
        }
        return (worst, invalid, outside);
    }

    public override void _ExitTree()
    {
        if (!_ready) return;
        _ready = false;
        foreach (var s in _slots) s.ShapeTexture.TextureRdRid = s.TintTexture.TextureRdRid = new Rid();
        RenderingServer.CallOnRenderThread(Callable.From(() =>
        {
            var rd = RenderingServer.GetRenderingDevice();
            foreach (var s in _slots)
                foreach (var t in new[] { s.Field, s.Shape, s.Tint }) rd.FreeRid(t);
            _fractal!.Free();
            _shaper!.Free();
        }));
    }
}
