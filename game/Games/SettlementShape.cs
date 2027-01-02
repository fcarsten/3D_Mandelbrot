using Godot;

namespace MandelbrotFlyer.Games;

/// <summary>Everything that settlements with roofs of the same colour share.</summary>
internal sealed class SettlementKit(Color color)
{
    public const float PadSize = 7;
    public const int Stones = 24;

    public Color Color { get; } = color;
    public Mesh[] Houses { get; } = SettlementShape.Houses(color);
    public Mesh Post { get; } = SettlementShape.Post();
    public Mesh Kerb { get; } = SettlementShape.Kerb(Mathf.Tau * PadSize / Stones * 0.94f);
    public Mesh Mast { get; } = SettlementShape.Mast();
    public Mesh Wheel { get; } = SettlementShape.Wheel();
    public (Texture2D Paint, Texture2D Glow) Pad { get; } = PadPaint.For(color);
    public Texture2D Smooth { get; } = PadPaint.Smooth();
}

/// <summary>
/// Simple buildings from basic shapes, in units at home scale. The floor is at y = 0, the front looks along +z, and walls reach into the
/// ground, as it is not level. Colours are those of the corners; their alpha is light of its own, see building.gdshader.
/// </summary>
internal sealed class SettlementShape
{
    private const float Below = 3;
    private static readonly Color Wall = new("dccfb4"), Wood = new("8a5f38"), Panel = new("1a1e28"), Lamp = new(1, 0.78f, 0.42f, 1), Metal = new("b9c0c4"), Stone = new("c9c6bd");

    private readonly SurfaceTool _tool = new();
    private int _count;

    private SettlementShape() => _tool.Begin(Mesh.PrimitiveType.Triangles);

    /// <summary>Different houses with roofs of the same colour.</summary>
    public static Mesh[] Houses(Color roof) => [Round(roof), Long(roof), Tower(roof)];

    private static ArrayMesh Round(Color roof)
    {
        var s = new SettlementShape()
            .Pillar(0, 0, 2.5f, -Below, 2.5f, Wall).Pillar(0, 0, 2.9f, 2.4f, 2.6f, Wood)
            .Add(new SphereMesh { Radius = 2.75f, Height = 2, IsHemisphere = true, RadialSegments = 28, Rings = 8 }, new Vector3(0, 2.6f, 0), roof)
            .Add(new SphereMesh { Radius = 0.6f, Height = 0.5f, IsHemisphere = true, RadialSegments = 14, Rings = 4 }, new Vector3(0, 4.5f, 0), Lamp);
        for (int i = 1; i < 7; i++) s.Box(Mathf.Tau * i / 7, 2.47f, 1.4f, new Vector3(0.9f, 0.9f, 0.12f), Lamp);
        return s.Box(0, 2.47f, 0.95f, new Vector3(1, 1.9f, 0.14f), Wood).Done();
    }

    private static ArrayMesh Long(Color roof)
    {
        const float width = 4, length = 6.4f, high = 2.4f, top = 1.9f, over = 0.4f;
        float slope = MathF.Atan(top / (width / 2 + over)), side = MathF.Sqrt(top * top + (width / 2 + over) * (width / 2 + over));
        var s = new SettlementShape()
            .Add(new BoxMesh { Size = new Vector3(width, high + Below, length) }, new Vector3(0, (high - Below) / 2, 0), Wall)
            .Add(new PrismMesh { Size = new Vector3(width + 2 * over, top, length + 2 * over) }, new Vector3(0, high + top / 2, 0), roof)
            .Add(new BoxMesh { Size = new Vector3(side * 0.75f, 0.08f, length * 0.8f) },
                new Transform3D(new Basis(Vector3.Back, -slope), new Vector3((width / 2 + over) / 2 + 0.04f, high + top / 2 + 0.05f, 0)), Panel)
            .Box(0, length / 2, 0.95f, new Vector3(1, 1.9f, 0.1f), Wood);
        for (int i = -1; i <= 1; i++)
            s.Add(new BoxMesh { Size = new Vector3(width + 0.1f, 0.9f, 1) }, new Vector3(0, 1.35f, i * 1.9f), Lamp);
        return s.Done();
    }

    private static ArrayMesh Tower(Color roof)
    {
        var s = new SettlementShape()
            .Pillar(0, 0, 1.7f, -Below, 5.2f, Wall).Pillar(0, 0, 1.85f, 2.6f, 2.8f, Wood)
            .Add(new CylinderMesh { TopRadius = 0, BottomRadius = 2.3f, Height = 2, RadialSegments = 24 }, new Vector3(0, 6.2f, 0), roof);
        for (int i = 0; i < 8; i++) s.Box(Mathf.Tau * (i + 0.5f) / 8, 1.68f, 4, new Vector3(0.6f, 1, 0.1f), Lamp);
        for (int i = 2; i < 7; i += 2) s.Box(Mathf.Tau * (i + 0.5f) / 8, 1.68f, 1.4f, new Vector3(0.6f, 0.9f, 0.1f), Lamp);
        return s.Box(0, 1.68f, 0.95f, new Vector3(0.95f, 1.9f, 0.12f), Wood).Done();
    }

    public const float MastHeight = 13;

    /// <summary>Carries the light that is seen from afar, and a wind wheel, see <see cref="Wheel"/>.</summary>
    public static Mesh Mast() => new SettlementShape()
        .Add(new CylinderMesh { TopRadius = 0.09f, BottomRadius = 0.2f, Height = MastHeight + Below, RadialSegments = 12 }, new Vector3(0, (MastHeight - Below) / 2, 0), Metal)
        .Add(new SphereMesh { Radius = 0.4f, Height = 0.8f, RadialSegments = 16, Rings = 8 }, new Vector3(0, MastHeight + 0.3f, 0), Lamp).Done();

    /// <summary>Turns around z, with its middle at the origin.</summary>
    public static Mesh Wheel()
    {
        var s = new SettlementShape().Add(new SphereMesh { Radius = 0.2f, Height = 0.4f, RadialSegments = 12, Rings = 6 }, Vector3.Zero, Metal);
        for (int i = 0; i < 3; i++)
        {
            var around = new Basis(Vector3.Back, Mathf.Tau * i / 3);
            s.Add(new BoxMesh { Size = new Vector3(0.24f, 2.4f, 0.04f) }, new Transform3D(around * new Basis(Vector3.Up, 0.4f), around * new Vector3(0, 1.3f, 0)), Wall);
        }
        return s.Done();
    }

    /// <summary>One of the lamps around the pad.</summary>
    public static Mesh Post() => new SettlementShape().Pillar(0, 0, 0.06f, -0.6f, 0.75f, Wood)
        .Add(new SphereMesh { Radius = 0.15f, Height = 0.3f, RadialSegments = 12, Rings = 6 }, new Vector3(0, 0.85f, 0), Lamp).Done();

    /// <summary>One of the stones around the pad. Its length runs along x.</summary>
    public static Mesh Kerb(float length) => new SettlementShape()
        .Add(new BoxMesh { Size = new Vector3(length, 1.3f, 0.55f) }, new Vector3(0, -0.42f, 0), Stone).Done();

    /// <summary>A tent, with a small fire in front of it.</summary>
    public static Mesh Tent() => new SettlementShape()
        .Add(new PrismMesh { Size = new Vector3(2.6f, 1.7f, 3.2f) }, new Vector3(0, 0.75f, 0), new Color("e8742c"))
        .Box(0, 1.56f, 0.5f, new Vector3(0.8f, 1, 0.1f), new Color("5a2c12"))
        .Add(new SphereMesh { Radius = 0.45f, Height = 0.4f, RadialSegments = 10, Rings = 4 }, new Vector3(0, 0.02f, 3.4f), Stone)
        .Add(new CylinderMesh { TopRadius = 0, BottomRadius = 0.24f, Height = 0.7f, RadialSegments = 8 }, new Vector3(0, 0.45f, 3.4f), Lamp).Done();

    /// <summary>Somebody who stands and looks along +z. The left arm is <see cref="Arm"/>.</summary>
    public static Mesh Person()
    {
        Color jacket = new("d8402f"), trousers = new("2f3f58"), skin = new("d9a679");
        return new SettlementShape().Pillar(-0.1f, 0, 0.09f, -0.2f, 0.85f, trousers).Pillar(0.1f, 0, 0.09f, -0.2f, 0.85f, trousers)
            .Add(new CapsuleMesh { Radius = 0.2f, Height = 0.75f, RadialSegments = 14, Rings = 4 }, new Vector3(0, 1.13f, 0), jacket)
            .Add(new CapsuleMesh { Radius = 0.065f, Height = 0.65f, RadialSegments = 8, Rings = 3 }, new Vector3(-0.25f, 1.1f, 0), jacket)
            .Add(new SphereMesh { Radius = 0.14f, Height = 0.3f, RadialSegments = 14, Rings = 8 }, new Vector3(0, 1.66f, 0), skin)
            .Add(new SphereMesh { Radius = 0.155f, Height = 0.16f, IsHemisphere = true, RadialSegments = 14, Rings = 4 }, new Vector3(0, 1.69f, 0), trousers).Done();
    }

    /// <summary>A raised arm, from the shoulder at the origin.</summary>
    public static Mesh Arm() => new SettlementShape()
        .Add(new CapsuleMesh { Radius = 0.065f, Height = 0.7f, RadialSegments = 8, Rings = 3 }, new Vector3(0, 0.3f, 0), new Color("d8402f")).Done();

    private SettlementShape Pillar(float x, float z, float radius, float from, float to, Color color) =>
        Add(new CylinderMesh { TopRadius = radius, BottomRadius = radius, Height = to - from, RadialSegments = 28 }, new Vector3(x, (from + to) / 2, z), color);

    /// <summary>A box on a wall, seen from the middle in this direction.</summary>
    private SettlementShape Box(float angle, float away, float y, Vector3 size, Color color)
    {
        var turned = new Basis(Vector3.Up, angle);
        return Add(new BoxMesh { Size = size }, new Transform3D(turned, turned * new Vector3(0, y, away)), color);
    }

    private SettlementShape Add(PrimitiveMesh shape, Vector3 at, Color color) => Add(shape, new Transform3D(Basis.Identity, at), color);

    private SettlementShape Add(PrimitiveMesh shape, Transform3D place, Color color)
    {
        var arrays = shape.GetMeshArrays();
        var points = arrays[(int)Mesh.ArrayType.Vertex].AsVector3Array();
        var normals = arrays[(int)Mesh.ArrayType.Normal].AsVector3Array();
        var linear = new Color(color.SrgbToLinear(), color == Lamp ? 1 : 0);
        for (int i = 0; i < points.Length; i++)
        {
            _tool.SetColor(linear);
            _tool.SetNormal(place.Basis * normals[i]);
            _tool.AddVertex(place * points[i]);
        }
        foreach (int i in arrays[(int)Mesh.ArrayType.Index].AsInt32Array()) _tool.AddIndex(_count + i);
        _count += points.Length;
        return this;
    }

    private ArrayMesh Done() => _tool.Commit();
}
