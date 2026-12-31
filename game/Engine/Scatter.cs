using System.Runtime.InteropServices;
using Godot;
using Mandel.Core;
using Mandel.Engine;

namespace MandelbrotFlyer.Engine;

/// <summary>
/// Trees, stones and grass. They stand at fixed places in the plane, on lattices of every size; while zooming in, a lattice
/// grows out of the ground as the one before it becomes sparse. A compute shader finds those in view and their heights,
/// so they cost no time on the CPU. Decoration only: nothing collides with them.
/// </summary>
public partial class Scatter : Node3D
{
    /// <param name="Spacing">Least distance in units between lattice points.</param>
    /// <param name="Side">Points along each side of the area around the viewer, a multiple of 8.</param>
    private sealed record Kind(Mesh Mesh, float Spacing, int Side, float Size, bool Shadow);

    private sealed record Group(Kind Kind, int Index, int Offset, ShaderMaterial Material, Rid Mesh, Rid Instance)
    {
        public Rid Buffer, Command, Params; // set on the render thread
    }

    private const int Lattices = 2, Bits = Places.Bits;
    private readonly List<Group> _all = [];
    private readonly Rid[] _shapes = new Rid[Terrain.Levels], _tints = new Rid[Terrain.Levels];
    private Rid _shader, _pipeline, _sampler;

    /// <summary>Materials that need the colours of the terrain.</summary>
    public IEnumerable<ShaderMaterial> Materials => _all.Select(a => a.Material);

    public Scatter()
    {
        Kind[] kinds = [new(Tree(), 4.5f, 96, 3.6f, true), new(Stone(), 2.6f, 64, 1, true), new(Grass(), 0.4f, 128, 0.55f, false)];
        var shader = GD.Load<Shader>("res://shaders/scatter.gdshader");
        for (int i = 0; i < kinds.Length; i++)
        {
            var kind = kinds[i];
            for (int j = 0; j < Lattices; j++)
            {
                var material = new ShaderMaterial { Shader = shader };
                material.SetShaderParameter("kind", i);
                var many = RenderingServer.MultimeshCreate();
                RenderingServer.MultimeshAllocateData(many, kind.Side * kind.Side, RenderingServer.MultimeshTransformFormat.Transform3D,
                    colorFormat: false, customDataFormat: true, useIndirect: true);
                RenderingServer.MultimeshSetMesh(many, kind.Mesh.GetRid());
                var instance = RenderingServer.InstanceCreate();
                RenderingServer.InstanceSetBase(instance, many);
                RenderingServer.InstanceGeometrySetMaterialOverride(instance, material.GetRid());
                RenderingServer.InstanceSetCustomAabb(instance, new Aabb(-1e4f, -1e4f, -1e4f, 2e4f, 2e4f, 2e4f));
                RenderingServer.InstanceGeometrySetCastShadowsSetting(instance,
                    kind.Shadow ? RenderingServer.ShadowCastingSetting.On : RenderingServer.ShadowCastingSetting.Off);
                RenderingServer.InstanceSetVisible(instance, false);
                _all.Add(new Group(kind, i, j, material, many, instance));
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

    private const int ParamsSize = (Terrain.Levels * 2 + 6) * 16 + 80;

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
        float shadow = Math.Min(2.5f / MathF.Tan(Mathf.DegToRad(Math.Max(sunHeight, 1))), 30); // length for a height of 1, with room for slopes
        Rid[] shapes = [.. _shapes], tints = [.. _tints];
        foreach (var g in _all)
        {
            double exact = Math.Log2(g.Kind.Spacing * view.Unit);
            int level = (int)Math.Floor(exact) + g.Offset;
            float x = (float)(level - exact); // the lattice grows from -1 to 0, and is replaced from 0 to 1
            float presence = Mathf.SmoothStep(-1, 0, x) * (1 - Mathf.SmoothStep(0, 1, x)) * amount;
            bool visible = any && presence > 0.01f;
            RenderingServer.InstanceSetVisible(g.Instance, visible);
            if (!visible) continue;
            double u = Lattice.Modulo(view.Point.Re, Bits, level, 1024), w = Lattice.Modulo(view.Point.Im, Bits, level, 1024);
            static float Bits32(int v) => BitConverter.Int32BitsToSingle(v);
            float[] own =
            [
                (float)(u - Math.Floor(u)), (float)(w - Math.Floor(w)), Bits32((int)u), Bits32((int)w),
                Bits32(count), Terrain.Half, cell, Bits32(g.Kind.Side),
                (float)(Math.ScaleB(1, level) / view.Unit), Bits32((level & 255) * 4 + g.Index), presence, Bits32(g.Index),
                g.Kind.Size, g.Kind.Shadow ? g.Kind.Size * shadow : 0, rules.Water, rules.Shape.Ridge ? 1 : 0,
                rules.Flatten, rules.Plateau, snow, colorPeriod,
            ];
            var data = MemoryMarshal.AsBytes(new ReadOnlySpan<float>([.. shared, .. own])).ToArray();
            RenderingServer.CallOnRenderThread(Callable.From(() => Place(g, data, shapes, tints)));
        }
    }

    private void Place(Group g, byte[] data, Rid[] shapes, Rid[] tints)
    {
        var rd = RenderingServer.GetRenderingDevice();
        rd.BufferUpdate(g.Params, 0, (uint)data.Length, data);
        rd.BufferUpdate(g.Command, 4, 4, new byte[4]); // number of instances, counted by the shader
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
        var set = rd.UniformSetCreate(
        [
            Buffer(0, RenderingDevice.UniformType.StorageBuffer, g.Buffer), Buffer(1, RenderingDevice.UniformType.StorageBuffer, g.Command),
            Textures(2, shapes), Textures(3, tints), Buffer(4, RenderingDevice.UniformType.UniformBuffer, g.Params),
        ], _shader, 0);
        long list = rd.ComputeListBegin();
        rd.ComputeListBindComputePipeline(list, _pipeline);
        rd.ComputeListBindUniformSet(list, set, 0);
        rd.ComputeListDispatch(list, (uint)g.Kind.Side / 8, (uint)g.Kind.Side / 8, 1);
        rd.ComputeListEnd();
        rd.FreeRid(set);
    }

    // Vertex colours: r = brightness, g = share of the wind, b = 1 for wood.

    private static Mesh Tree()
    {
        var t = new SurfaceTool();
        t.Begin(Mesh.PrimitiveType.Triangles);
        Cone(t, 0, 0.32f, 0.035f, 0.025f, 3, new Color(1, 0, 1), new Color(1, 0.1f, 1));
        (float From, float To, float Radius)[] layers = [(0.16f, 0.52f, 0.25f), (0.36f, 0.72f, 0.20f), (0.55f, 0.88f, 0.145f), (0.72f, 1.02f, 0.09f)];
        foreach (var (from, to, radius) in layers) Cone(t, from, to, radius, 0, 6, new Color(0.7f, from, 0), new Color(1.25f, to, 0));
        return t.Commit();
    }

    private static void Cone(SurfaceTool t, float from, float to, float low, float high, int sides, Color bottom, Color top)
    {
        for (int i = 0; i < sides; i++)
        {
            Vector3 Way(float k) => new(MathF.Cos(MathF.Tau * k / sides), 0, MathF.Sin(MathF.Tau * k / sides));
            // Branches: every other corner sticks out and hangs down.
            Vector3 Low(int k) => Way(k) * low * (high == 0 && k % 2 == 0 ? 0.72f : 1) + Vector3.Up * (from + (high == 0 && k % 2 == 0 ? 0.04f : 0));
            void Add(Vector3 at, float k, Color c)
            {
                t.SetColor(c);
                t.SetNormal((Way(k) + Vector3.Up * (low - high) / (to - from)).Normalized());
                t.AddVertex(at);
            }
            Add(Low(i + 1), i + 1, bottom);
            Add(Way(i) * high + Vector3.Up * to, i + 0.5f, top);
            Add(Low(i), i, bottom);
            if (high == 0) continue;
            Add(Low(i + 1), i + 1, bottom);
            Add(Way(i + 1) * high + Vector3.Up * to, i + 1, top);
            Add(Way(i) * high + Vector3.Up * to, i, top);
        }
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
