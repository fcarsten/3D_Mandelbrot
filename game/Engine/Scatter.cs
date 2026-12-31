using Godot;
using Mandel.Core;
using Mandel.Engine;

namespace MandelbrotFlyer.Engine;

/// <summary>
/// Trees, stones and grass. They stand at fixed places in the plane, on lattices of every size; while zooming in, a lattice
/// grows out of the ground as the one before it becomes sparse. The shader finds the height of each one, so they
/// cost no time on the CPU. Decoration only: nothing collides with them.
/// </summary>
public partial class Scatter : Node3D
{
    /// <param name="Spacing">Least distance in units between lattice points.</param>
    /// <param name="Side">Points along each side of the area around the viewer.</param>
    private sealed record Kind(Mesh Mesh, float Spacing, int Side, float Size, bool Shadow);

    private const int Lattices = 2, Bits = Places.Bits;
    private readonly List<(Kind Kind, int Index, int Offset, ShaderMaterial Material, MultiMeshInstance3D Node)> _all = [];
    private int _amount = -1;

    /// <summary>Materials that need the grids and colours of the terrain.</summary>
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
                material.SetShaderParameter("size", kind.Size);
                material.SetShaderParameter("side", kind.Side);
                var many = new MultiMesh { TransformFormat = MultiMesh.TransformFormatEnum.Transform3D, Mesh = kind.Mesh, InstanceCount = kind.Side * kind.Side };
                for (int k = 0; k < many.InstanceCount; k++) many.SetInstanceTransform(k, Transform3D.Identity);
                var node = new MultiMeshInstance3D
                {
                    Multimesh = many, MaterialOverride = material, CustomAabb = new Aabb(-1e4f, -1e4f, -1e4f, 2e4f, 2e4f, 2e4f),
                    CastShadow = kind.Shadow ? GeometryInstance3D.ShadowCastingSetting.On : GeometryInstance3D.ShadowCastingSetting.Off,
                };
                AddChild(node);
                _all.Add((kind, i, j, material, node));
            }
        }
    }

    /// <param name="amount">0 none, 1 all.</param>
    public void Show(Viewpoint view, Terrain terrain, float amount)
    {
        Visible = amount > 0 && terrain.HasGround;
        if (!Visible) return;
        terrain.FillGrids(Materials);
        foreach (var (kind, index, offset, material, node) in _all)
        {
            double exact = Math.Log2(kind.Spacing * view.Unit);
            int level = (int)Math.Floor(exact) + offset;
            float x = (float)(level - exact); // the lattice grows from -1 to 0, and is replaced from 0 to 1
            float presence = Mathf.SmoothStep(-1, 0, x) * (1 - Mathf.SmoothStep(0, 1, x)) * amount;
            node.Visible = presence > 0.01f;
            if (!node.Visible) continue;
            double u = Lattice.Modulo(view.Point.Re, Bits, level, 1024), w = Lattice.Modulo(view.Point.Im, Bits, level, 1024);
            material.SetShaderParameter("lattice", new Vector2I((int)u, (int)w));
            material.SetShaderParameter("inside_cell", new Vector2((float)(u - Math.Floor(u)), (float)(w - Math.Floor(w))));
            material.SetShaderParameter("spacing", (float)(Math.ScaleB(1, level) / view.Unit));
            material.SetShaderParameter("seed", (level & 255) * 4 + index);
            material.SetShaderParameter("presence", presence);
        }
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
