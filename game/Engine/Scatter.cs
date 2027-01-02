using System.Runtime.InteropServices;
using Godot;
using Mandel.Core;
using Mandel.Engine;

namespace MandelbrotFlyer.Engine;

/// <summary>
/// Trees, bushes, flowers, grass and stones. They stand at fixed places in the plane, on lattices of every size; while zooming in, a lattice
/// grows out of the ground as the one before it becomes sparse. A compute shader finds those in view and their heights,
/// so they cost no time on the CPU. Decoration only: nothing collides with them.
/// </summary>
public partial class Scatter : Node3D
{
    /// <param name="Spacing">Least distance in units between lattice points.</param>
    /// <param name="Side">Points along each side of the area around the viewer, a multiple of 8.</param>
    /// <param name="Simple">Shape with fewer corners for the distance. The detailed one starts out with the same look and unfolds on approach.</param>
    private sealed record Kind(Mesh Mesh, Mesh? Simple, float Spacing, int Side, float Size, bool Shadow);

    private sealed record Group(Kind Kind, int Index, int Offset, Shape Shape, ShaderMaterial Material, Rid Mesh, Rid Instance)
    {
        public Rid Buffer, Command, Params; // set on the render thread
        public bool Shown;

        /// <summary>Resources of the compute job for each choice of grids. Kept, as creating them in every frame gives .NET much to
        /// clean up. The graphics card's driver frees them together with the grids.</summary>
        public readonly Dictionary<(Rid, Rid), Rid> Sets = [];
    }

    private enum Shape { Only, Detailed, Simple } // numbers as in scatter.glsl

    /// <summary>Height in pixels below which the simple shape is used.</summary>
    private const float SimpleBelow = 60;

    private static readonly byte[] Zero = new byte[4];
    private const int Lattices = 2, Bits = Places.Bits;
    private readonly List<Group> _all = [];
    private readonly Rid[] _shapes = new Rid[Terrain.Levels], _tints = new Rid[Terrain.Levels];
    private Rid _shader, _pipeline, _sampler;

    /// <summary>Materials that need the colours of the terrain.</summary>
    public IEnumerable<ShaderMaterial> Materials => _all.Select(a => a.Material);

    public Scatter()
    {
        // In the order of the numbers in the shaders
        List<Corner> conifer = Conifer(), broadleaf = Broadleaf(), bush = Bush();
        Kind[] kinds =
        [
            new(Detailed(conifer), Simple(conifer), 4.5f, 96, 4.2f, true), new(Stone(), null, 2.6f, 64, 1, true), new(Grass(), null, 0.4f, 128, 0.55f, false),
            new(Detailed(broadleaf), Simple(broadleaf), 5.5f, 80, 4, true), new(Detailed(bush), Simple(bush), 1.9f, 96, 0.8f, true), new(Flowers(), null, 0.5f, 96, 0.4f, false),
        ];
        var shader = GD.Load<Shader>("res://shaders/scatter.gdshader");
        for (int i = 0; i < kinds.Length; i++)
        {
            var kind = kinds[i];
            Shape[] shapes = kind.Simple == null ? [Shape.Only] : [Shape.Detailed, Shape.Simple];
            foreach (var (j, shape) in Enumerable.Range(0, Lattices).SelectMany(j => shapes.Select(s => (j, s))))
            {
                var material = new ShaderMaterial { Shader = shader };
                material.SetShaderParameter("kind", i);
                var many = RenderingServer.MultimeshCreate();
                RenderingServer.MultimeshAllocateData(many, kind.Side * kind.Side, RenderingServer.MultimeshTransformFormat.Transform3D,
                    colorFormat: false, customDataFormat: true, useIndirect: true);
                RenderingServer.MultimeshSetMesh(many, (shape == Shape.Simple ? kind.Simple! : kind.Mesh).GetRid());
                var instance = RenderingServer.InstanceCreate();
                RenderingServer.InstanceSetBase(instance, many);
                RenderingServer.InstanceGeometrySetMaterialOverride(instance, material.GetRid());
                RenderingServer.InstanceSetCustomAabb(instance, new Aabb(-1e4f, -1e4f, -1e4f, 2e4f, 2e4f, 2e4f));
                RenderingServer.InstanceGeometrySetCastShadowsSetting(instance,
                    kind.Shadow ? RenderingServer.ShadowCastingSetting.On : RenderingServer.ShadowCastingSetting.Off);
                RenderingServer.InstanceSetVisible(instance, false);
                _all.Add(new Group(kind, i, j, shape, material, many, instance));
            }
        }
    }

    public override void _Ready()
    {
        foreach (var g in _all) RenderingServer.InstanceSetScenario(g.Instance, GetWorld3D().Scenario);
        RenderingServer.CallOnRenderThread(Callable.From(() =>
        {
            var rd = RenderingServer.GetRenderingDevice();
            var spirv = GD.Load<RDShaderFile>("res://shaders/scatter.glsl").GetSpirV();
            if (spirv.CompileErrorCompute != "") throw new InvalidOperationException(spirv.CompileErrorCompute);
            _shader = rd.ShaderCreateFromSpirV(spirv, "scatter");
            _pipeline = rd.ComputePipelineCreate(_shader);
            const RenderingDevice.SamplerFilter linear = RenderingDevice.SamplerFilter.Linear;
            const RenderingDevice.SamplerRepeatMode repeat = RenderingDevice.SamplerRepeatMode.Repeat;
            _sampler = rd.SamplerCreate(new RDSamplerState { MinFilter = linear, MagFilter = linear, RepeatU = repeat, RepeatV = repeat });
            foreach (var g in _all)
            {
                g.Buffer = RenderingServer.MultimeshGetBufferRdRid(g.Mesh);
                g.Command = RenderingServer.MultimeshGetCommandBufferRdRid(g.Mesh);
                g.Params = rd.UniformBufferCreate(ParamsSize);
            }
        }));
    }

    public override void _ExitTree()
    {
        RenderingServer.CallOnRenderThread(Callable.From(() =>
        {
            var rd = RenderingServer.GetRenderingDevice();
            foreach (var g in _all) rd.FreeRid(g.Params);
            rd.FreeRid(_sampler);
            rd.FreeRid(_shader);
        }));
        foreach (var g in _all)
        {
            RenderingServer.FreeRid(g.Instance);
            RenderingServer.FreeRid(g.Mesh);
        }
    }

    /// <summary>For tests: keeps plants that are out of view, too.</summary>
    public bool KeepAll { get; set; }

    /// <summary>For tests: 0 as usual; otherwise all look as from far away, drawn with 1 the simple, 2 the detailed shape.</summary>
    public int Far { get; set; }

    /// <summary>For tests: kind and position of everything placed in this frame. Waits for the graphics card.</summary>
    public List<(int Kind, Vector3 At, float Size)> ReadBack()
    {
        var found = new List<(int, Vector3, float)>();
        RenderingServer.CallOnRenderThread(Callable.From(() =>
        {
            var rd = RenderingServer.GetRenderingDevice();
            foreach (var g in _all.Where(g => g.Shown))
            {
                int count = BitConverter.ToInt32(rd.BufferGetData(g.Command, 4, 4));
                if (count == 0) continue;
                var f = MemoryMarshal.Cast<byte, float>(rd.BufferGetData(g.Buffer, 0, (uint)count * 64));
                for (int i = 0; i < count; i++)
                {
                    int at = i * 16;
                    found.Add((g.Index, new Vector3(f[at + 3], f[at + 7], f[at + 11]), new Vector3(f[at], f[at + 4], f[at + 8]).Length()));
                }
            }
        }));
        return found;
    }

    private const int MostClearings = 4;
    private const int ParamsSize = (Terrain.Levels * 2 + 6) * 16 + 112 + MostClearings * 16;

    /// <summary>Circles in the scene without trees, bushes and stones, at most four: x, z, radius, and the radius in which nothing at all grows. For what games build there.</summary>
    public List<Vector4> Clearings { get; } = [];

    /// <param name="amount">0 none, 1 all.</param>
    /// <param name="sunHeight">In degrees; a low sun casts shadows into the view from far outside.</param>
    public void Show(Viewpoint view, Terrain terrain, Camera3D camera, float amount, float snow, float colorPeriod, float sunHeight)
    {
        bool any = amount > 0 && terrain.HasGround;
        var shared = new float[(Terrain.Levels * 2 + 6) * 4];
        int count = 0;
        float cell = 0;
        if (any)
        {
            (count, cell) = terrain.CopyGrids(shared, _shapes, _tints);
            var planes = camera.GetFrustum();
            for (int i = 0; i < 6; i++)
            {
                int at = (Terrain.Levels * 2 + i) * 4;
                (shared[at], shared[at + 1], shared[at + 2], shared[at + 3]) = (planes[i].Normal.X, planes[i].Normal.Y, planes[i].Normal.Z, planes[i].D);
            }
        }
        var rules = terrain.Rules;
        var eye = camera.GlobalPosition;
        float pixels = camera.GetViewport().GetVisibleRect().Size.Y * camera.GetViewport().Scaling3DScale / (2 * MathF.Tan(Mathf.DegToRad(camera.Fov) / 2)); // of something of size 1 at a distance of 1
        float shadow = Math.Min(2.5f / MathF.Tan(Mathf.DegToRad(Math.Max(sunHeight, 1))), 30); // length for a height of 1, with room for slopes
        Rid[] shapes = [.. _shapes], tints = [.. _tints];
        var jobs = new List<(Group, byte[])>();
        var clearings = new float[MostClearings * 4];
        for (int i = 0; i < Math.Min(Clearings.Count, MostClearings); i++) (clearings[i * 4], clearings[i * 4 + 1], clearings[i * 4 + 2], clearings[i * 4 + 3]) = (Clearings[i].X, Clearings[i].Y, Clearings[i].Z, Clearings[i].W);
        foreach (var g in _all)
        {
            double exact = Math.Log2(g.Kind.Spacing * view.Unit);
            int level = (int)Math.Floor(exact) + g.Offset;
            float x = (float)(level - exact); // the lattice grows from -1 to 0, and is replaced from 0 to 1
            float presence = Mathf.SmoothStep(-1, 0, x) * (1 - Mathf.SmoothStep(0, 1, x)) * amount;
            bool visible = any && presence > 0.01f;
            RenderingServer.InstanceSetVisible(g.Instance, visible);
            g.Shown = visible;
            if (!visible) continue;
            double u = Lattice.Modulo(view.Point.Re, Bits, level, 1024), w = Lattice.Modulo(view.Point.Im, Bits, level, 1024);
            static float Bits32(int v) => BitConverter.Int32BitsToSingle(v);
            float[] own =
            [
                (float)(u - Math.Floor(u)), (float)(w - Math.Floor(w)), Bits32((int)u), Bits32((int)w),
                Bits32(count), Terrain.Half, cell, Bits32(g.Kind.Side),
                (float)(Math.ScaleB(1, level) / view.Unit), Bits32((level & 255) * 8 + g.Index), presence, Bits32(g.Index),
                g.Kind.Size, KeepAll ? 1e9f : g.Kind.Shadow ? g.Kind.Size * shadow : 0, rules.Water, rules.Shape.Ridge ? 1 : 0,
                rules.Flatten, rules.Plateau, snow, colorPeriod,
                eye.X, eye.Y, eye.Z, pixels / SimpleBelow,
                Bits32((int)g.Shape), Bits32(Far), 0, 0, .. clearings,
            ];
            var data = MemoryMarshal.AsBytes(new ReadOnlySpan<float>([.. shared, .. own])).ToArray();
            jobs.Add((g, data));
        }
        if (jobs.Count == 0) return;
        RenderingServer.CallOnRenderThread(Callable.From(() =>
        {
            foreach (var (g, data) in jobs) Place(g, data, shapes, tints);
        }));
    }

    private void Place(Group g, byte[] data, Rid[] shapes, Rid[] tints)
    {
        var rd = RenderingServer.GetRenderingDevice();
        rd.BufferUpdate(g.Params, 0, (uint)data.Length, data);
        rd.BufferUpdate(g.Command, 4, 4, Zero); // number of instances, counted by the shader
        // The first and the last grid say which ones are used.
        if (!g.Sets.TryGetValue((shapes[0], shapes[^1]), out var set) || !rd.UniformSetIsValid(set))
            g.Sets[(shapes[0], shapes[^1])] = set = Resources(rd, g, shapes, tints);
        long list = rd.ComputeListBegin();
        rd.ComputeListBindComputePipeline(list, _pipeline);
        rd.ComputeListBindUniformSet(list, set, 0);
        rd.ComputeListDispatch(list, (uint)g.Kind.Side / 8, (uint)g.Kind.Side / 8, 1);
        rd.ComputeListEnd();
    }

    private Rid Resources(RenderingDevice rd, Group g, Rid[] shapes, Rid[] tints)
    {
        RDUniform Buffer(int binding, RenderingDevice.UniformType type, Rid buffer)
        {
            var u = new RDUniform { UniformType = type, Binding = binding };
            u.AddId(buffer);
            return u;
        }
        RDUniform Textures(int binding, Rid[] textures)
        {
            var u = new RDUniform { UniformType = RenderingDevice.UniformType.SamplerWithTexture, Binding = binding };
            foreach (var t in textures)
            {
                u.AddId(_sampler);
                u.AddId(t);
            }
            return u;
        }
        return rd.UniformSetCreate(
        [
            Buffer(0, RenderingDevice.UniformType.StorageBuffer, g.Buffer), Buffer(1, RenderingDevice.UniformType.StorageBuffer, g.Command),
            Textures(2, shapes), Textures(3, tints), Buffer(4, RenderingDevice.UniformType.UniformBuffer, g.Params),
        ], _shader, 0);
    }

    // Vertex colours: r = brightness, g = share of the wind, b = 0 leaf, 0.5 petal, 1 wood, a = how much snow stays there.
    // Leaves have the normals of the whole crown, so that light falls softly on it. Only stones need clockwise faces.

    // Texture coordinates cut the outline of small leaves or needles out of a face, see scatter.gdshader; zero leaves it whole.

    /// <param name="Far">Where this corner is when seen from far away. Faces without an area there are left out of the simple shape.</param>
    /// <param name="FarLight">Brightness from far away.</param>
    private readonly record struct Corner(Vector3 At, Vector3 Normal, Color Color, Vector2 Uv, Vector3 Far, float FarLight);

    private static void Face(List<Corner> t, params ReadOnlySpan<(Vector3 At, Vector3 Normal, Color Color)> corners)
    {
        foreach (var (at, normal, color) in corners) t.Add(new(at, normal, color, default, at, color.R));
    }

    /// <summary>The shape for close by. CUSTOM0 holds the look from far away, see scatter.gdshader.</summary>
    private static Mesh Detailed(List<Corner> corners)
    {
        var t = new SurfaceTool();
        t.Begin(Mesh.PrimitiveType.Triangles);
        t.SetCustomFormat(0, SurfaceTool.CustomFormat.RgbaFloat);
        foreach (var c in corners)
        {
            t.SetCustom(0, new Color(c.Far.X, c.Far.Y, c.Far.Z, Math.Min(c.FarLight, 1))); // as colours are limited to 1
            Add(t, c);
        }
        return t.Commit();
    }

    /// <summary>The same as it looks from far away, without what cannot be seen.</summary>
    private static Mesh Simple(List<Corner> corners)
    {
        var t = new SurfaceTool();
        t.Begin(Mesh.PrimitiveType.Triangles);
        for (int i = 0; i < corners.Count; i += 3)
        {
            if ((corners[i + 1].Far - corners[i].Far).Cross(corners[i + 2].Far - corners[i].Far).LengthSquared() < 1e-14f) continue;
            for (int k = i; k < i + 3; k++) Add(t, corners[k] with { At = corners[k].Far, Color = corners[k].Color with { R = corners[k].FarLight } });
        }
        return t.Commit();
    }

    private static void Add(SurfaceTool t, Corner c)
    {
        t.SetUV(c.Uv);
        t.SetColor(c.Color);
        t.SetNormal(c.Normal);
        t.AddVertex(c.At);
    }

    private static Vector3 Around(float angle) => new(MathF.Cos(angle), 0, MathF.Sin(angle));

    /// <summary>A tapering limb between two points; without a width at the end, a cone.</summary>
    private static void Limb(List<Corner> t, Vector3 from, Vector3 to, float low, float high, int sides, Color bottom, Color top)
    {
        var along = (to - from).Normalized();
        var x = along.Cross(MathF.Abs(along.Y) > 0.9f ? Vector3.Right : Vector3.Up).Normalized();
        var y = along.Cross(x);
        Vector3 Way(int i) => x * MathF.Cos(MathF.Tau * i / sides) + y * MathF.Sin(MathF.Tau * i / sides);
        for (int i = 0; i < sides; i++)
        {
            Vector3 a = Way(i), b = Way(i + 1);
            Face(t, (from + a * low, a, bottom), (from + b * low, b, bottom), (to + a * high, a, top));
            if (high > 0) Face(t, (from + b * low, b, bottom), (to + b * high, b, top), (to + a * high, a, top));
        }
    }

    private static List<Corner> Conifer()
    {
        var t = new List<Corner>();
        var random = new Random(11);
        Limb(t, Vector3.Zero, Vector3.Up * 0.99f, 0.028f, 0.001f, 4, new Color(0.9f, 0, 1, 0), new Color(0.9f, 0.5f, 1, 0));
        Limb(t, Vector3.Up * 0.2f, Vector3.Up * 0.86f, 0.11f, 0, 6, new Color(0.35f, 0.1f, 0, 0), new Color(0.5f, 0.5f, 0, 0)); // dark inside
        const int whorls = 14;
        for (int w = 0; w < whorls; w++)
        {
            float share = w / (whorls - 1f), y = 0.17f + 0.81f * share, reach = 0.045f + 0.235f * MathF.Pow(1 - share, 0.85f);
            int branches = 7 - (int)(3 * share);
            float turn = random.NextSingle();
            for (int i = 0; i < branches; i++)
            {
                float angle = MathF.Tau * (i + turn + 0.35f * random.NextSingle()) / branches, length = reach * (0.8f + 0.35f * random.NextSingle());
                Vector3 way = Around(angle), across = new(-way.Z, 0, way.X);
                float sway = 0.15f + 0.6f * y;
                Vector3 At(float along, float side) => // branches hang, with their ends turned up a little
                    Vector3.Up * (y + length * (0.12f - 0.75f * along + 0.32f * along * along) - MathF.Abs(side) * 0.35f) + way * (length * along) + across * side;
                Color Shade(float along) => new(0.45f + 0.8f * along, sway * along, 0, 1 - 0.55f * along);
                Vector3 normal = (way * 0.8f + Vector3.Up * 0.6f).Normalized(), left = (normal - across * 0.5f).Normalized(), right = (normal + across * 0.5f).Normalized();
                // Twigs on both sides give the branch a jagged outline. From far away, those at the trunk cover all of it, and the others lie flat along it.
                for (int k = 0; k < 3; k++)
                {
                    float from = k * 0.25f, to = from + 0.45f + 0.05f * k, wide = length * (0.40f - 0.10f * k);
                    foreach (int side in (int[])[-1, 1])
                    {
                        t.Add(new(At(from, 0), normal, Shade(from), new(from + 0.01f, 0), k == 0 ? At(0, 0) : At(from, 0), Shade(k == 0 ? 0.1f : from).R));
                        t.Add(new(At(to, side * wide), side < 0 ? left : right, Shade(to) with { A = 0.35f }, new(to, 1), k == 0 ? At(0.62f, side * length * 0.38f) : At(from, 0), Shade(0.7f).R));
                        t.Add(new(At(from + 0.38f, 0), normal, Shade(from + 0.38f), new(from + 0.38f, 0), k == 0 ? At(1, 0) : At(from + 0.38f, 0), Shade(k == 0 ? 0.85f : from + 0.38f).R));
                    }
                }
            }
        }
        return t;
    }

    /// <summary>A ball of leaves around a dark inside. From far away, every sixth leaf is large and stands for its neighbours; six, as these are
    /// then spread evenly as well.</summary>
    private static void Leaves(List<Corner> t, Random random, Vector3 middle, float radius, int count, float size, Vector3 crown, float sway)
    {
        Color dark = new(0.4f, sway * 0.5f, 0, 0);
        for (int i = 0; i < 5; i++)
        {
            Vector3 a = Around(MathF.Tau * i / 5), b = Around(MathF.Tau * (i + 1) / 5);
            foreach (var pole in (Vector3[])[Vector3.Up, Vector3.Down])
                Face(t, (middle + a * radius * 0.8f, a, dark), (middle + b * radius * 0.8f, b, dark), (middle + pole * radius * 0.7f, pole, dark));
        }
        for (int i = 0; i < count; i++)
        {
            float y = 1 - 2 * (i + 0.5f) / count; // evenly spread over the ball
            var way = Around(i * 2.39996f) * MathF.Sqrt(1 - y * y) + Vector3.Up * y;
            var at = middle + way * radius * new Vector3(1, 0.85f, 1) * (0.85f + 0.25f * random.NextSingle());
            var loose = new Vector3(random.NextSingle() - 0.5f, random.NextSingle() - 0.5f, random.NextSingle() - 0.5f);
            var along = way.Cross(loose).Normalized();
            var across = (way + loose * 1.2f).Cross(along).Normalized();
            float s = size * (0.75f + 0.5f * random.NextSingle());
            var normal = (way + (at - crown).Normalized()).Normalized();
            float light = 0.72f + 0.3f * normal.Y + 0.22f * random.NextSingle();
            Color c = new(light, sway, 0, Math.Clamp(0.55f + 0.6f * way.Y, 0, 1));
            s *= 1.35f;
            Vector3 a = at - along * s, b = at + across * s, tip = at + along * s + way * s * 0.3f, d = at - across * s;
            float far = i % 6 == 2 ? 2.2f : 0;
            foreach (var (corner, uv) in ((Vector3, Vector2)[])[(a, new(-1, -1)), (b, new(1, -1)), (tip, new(1, 1)), (a, new(-1, -1)), (tip, new(1, 1)), (d, new(-1, 1))])
                t.Add(new(corner, normal, c, uv, at + (corner - at) * far, c.R));
        }
    }

    private static List<Corner> Broadleaf()
    {
        var t = new List<Corner>();
        var random = new Random(4);
        Color wood = new(1, 0, 1, 0), twig = new(0.9f, 0.3f, 1, 0);
        Vector3 fork = new(0.02f, 0.36f, -0.01f), crown = new(0, 0.6f, 0);
        Limb(t, Vector3.Zero, fork, 0.045f, 0.03f, 5, wood, wood);
        (Vector3 At, float Radius)[] balls =
        [
            (new(0, 0.82f, 0.02f), 0.17f), (new(0.2f, 0.62f, 0.05f), 0.17f), (new(-0.12f, 0.64f, 0.19f), 0.17f), (new(-0.17f, 0.58f, -0.12f), 0.18f),
            (new(0.08f, 0.66f, -0.19f), 0.16f), (new(0.12f, 0.5f, 0.2f), 0.12f), (new(0, 0.6f, 0), 0.2f),
        ];
        foreach (var (at, radius) in balls)
        {
            int first = t.Count;
            Limb(t, fork, at, 0.02f, 0.006f, 3, wood, twig);
            for (int i = first; i < t.Count; i++) t[i] = t[i] with { Far = fork }; // hidden from far away
            Leaves(t, random, at, radius, 66, 0.046f, crown, 0.3f + 0.6f * at.Y);
        }
        return t;
    }

    private static List<Corner> Bush()
    {
        var t = new List<Corner>();
        var random = new Random(9);
        (Vector3 At, float Radius)[] balls = [(new(0, 0.38f, 0), 0.4f), (new(0.36f, 0.24f, 0.1f), 0.3f), (new(-0.2f, 0.22f, 0.32f), 0.28f), (new(-0.15f, 0.26f, -0.33f), 0.27f)];
        foreach (var (at, radius) in balls) Leaves(t, random, at, radius, 46, 0.105f, new Vector3(0, 0.1f, 0), 0.5f);
        return t;
    }

    private static Mesh Flowers()
    {
        var t = new List<Corner>();
        var random = new Random(2);
        for (int i = 0; i < 4; i++)
        {
            var way = Around(MathF.Tau * (i + 0.6f * random.NextSingle()) / 4);
            var across = new Vector3(-way.Z, 0, way.X);
            float height = 0.65f + 0.35f * random.NextSingle();
            Vector3 foot = way * 0.12f, top = way * 0.42f + Vector3.Up * height;
            Color low = new(0.6f, 0, 0), high = new(1, 0.8f, 0), petal = new(1.1f, 0.8f, 0.5f), heart = new(0.7f, 0.8f, 0.5f);
            Face(t, (foot - across * 0.025f, Vector3.Up, low), (foot + across * 0.025f, Vector3.Up, low), (top, Vector3.Up, high));
            foreach (int side in (int[])[-1, 1])
                Face(t, (foot, Vector3.Up, low), (foot + across * side * 0.2f + Vector3.Up * 0.25f, Vector3.Up, high), (foot + way * 0.08f + Vector3.Up * 0.2f, Vector3.Up, high));
            const int petals = 5;
            var up = (Vector3.Up + way * 0.5f).Normalized();
            Vector3 x = up.Cross(across).Normalized();
            for (int k = 0; k < petals; k++)
            {
                Vector3 Rim(float turn) => top + (x * MathF.Cos(MathF.Tau * turn / petals) + across * MathF.Sin(MathF.Tau * turn / petals)) * 0.2f + up * 0.06f;
                Face(t, (top, up, heart), (Rim(k + 0.05f), up, petal), (Rim(k + 0.85f), up, petal));
            }
        }
        return Simple(t);
    }

    private static Mesh Stone()
    {
        // A ball cut off by random planes, with flat faces.
        var random = new Random(5);
        var cuts = Enumerable.Range(0, 11).Select(_ => (Way: new Vector3(random.NextSingle() - 0.5f, random.NextSingle() - 0.5f, random.NextSingle() - 0.5f).Normalized(),
            At: 0.32f + 0.12f * random.NextSingle())).ToArray();
        Vector3 Cut(Vector3 way) => way * cuts.Select(c => way.Dot(c.Way) is > 0.01f and var d ? c.At / d : 1f).Append(0.55f).Min();
        const int rings = 5, sides = 7;
        Vector3 At(int ring, int i)
        {
            var (s, c) = MathF.SinCos(MathF.PI * ring / rings);
            var (y, x) = MathF.SinCos(MathF.Tau * i / sides);
            return Cut(new Vector3(x * s, c, y * s));
        }
        var t = new SurfaceTool();
        t.Begin(Mesh.PrimitiveType.Triangles);
        t.SetColor(new Color(1, 0, 0));
        void Face(Vector3 a, Vector3 b, Vector3 c)
        {
            var n = (c - a).Cross(b - a);
            if (n.LengthSquared() < 1e-10f) return;
            if (n.Dot(a) < 0) (n, b, c) = (-n, c, b); // front faces are clockwise
            n = n.Normalized();
            foreach (var v in new[] { a, b, c })
            {
                t.SetNormal(n);
                t.AddVertex(v);
            }
        }
        for (int ring = 0; ring < rings; ring++)
            for (int i = 0; i < sides; i++)
            {
                Face(At(ring, i), At(ring, i + 1), At(ring + 1, i));
                Face(At(ring, i + 1), At(ring + 1, i + 1), At(ring + 1, i));
            }
        return t.Commit();
    }

    private static Mesh Grass()
    {
        var t = new SurfaceTool();
        t.Begin(Mesh.PrimitiveType.Triangles);
        var random = new Random(3);
        for (int i = 0; i < 5; i++)
        {
            float angle = MathF.Tau * (i + random.NextSingle()) / 5, height = 0.55f + 0.45f * random.NextSingle();
            var way = new Vector3(MathF.Cos(angle), 0, MathF.Sin(angle));
            var across = new Vector3(-way.Z, 0, way.X) * 0.045f;
            Vector3 foot = way * 0.12f, middle = foot + way * 0.1f + Vector3.Up * height * 0.55f, tip = foot + way * 0.34f + Vector3.Up * height;
            void Add(Vector3 at, float up)
            {
                t.SetColor(new Color(0.75f + 0.7f * up, up * up, 0));
                t.SetNormal(Vector3.Up);
                t.AddVertex(at);
            }
            Add(foot - across, 0); Add(middle - across * 0.7f, 0.5f); Add(foot + across, 0);
            Add(foot + across, 0); Add(middle - across * 0.7f, 0.5f); Add(middle + across * 0.7f, 0.5f);
            Add(middle - across * 0.7f, 0.5f); Add(tip, 1); Add(middle + across * 0.7f, 0.5f);
        }
        return t.Commit();
    }
}
