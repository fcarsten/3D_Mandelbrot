using Godot;
using Mandel.Engine;

namespace MandelbrotFlyer.Engine;

/// <summary>
/// Measures and meshes of a dragonfly, the same for all of its kind. Measures are in units of the model. What the kinds have in
/// common, such as lamps, tail, wings and legs, is made here.
/// </summary>
public abstract class DragonflyShape
{
    /// <summary>One pair of legs.</summary>
    /// <param name="Foot">Where the ankle stands, seen from the middle of the body.</param>
    /// <param name="Folded">Ankle in flight, from the hip.</param>
    /// <param name="FoldedKnee">Direction of the knee in flight.</param>
    public readonly record struct LegPair(Vector3 Hip, Vector2 Foot, Vector3 Folded, Vector3 FoldedKnee, float Thigh, float Shin, float Sole, float Thickness);

    /// <summary>Seat of the pilot, in the frame of the head.</summary>
    /// <param name="Reach">Of the light inside.</param>
    /// <param name="Stick">Where the stick turns. Its mesh is <see cref="DragonflyShape.Stick"/>.</param>
    /// <param name="Panel">Middle of the instruments, which face along z.</param>
    /// <param name="Pitch">Where the pilot looks when sitting down, in radians.</param>
    /// <param name="Foot">Lower end of the stalk that carries them.</param>
    public sealed record Seat(Vector3 Eye, Vector3 Light, float Reach, Vector3 Stick, Transform3D Panel, Vector3 Foot, float Pitch);

    /// <param name="Half">Half the length.</param>
    /// <param name="Chord">Half the depth, roughly.</param>
    protected readonly record struct WingPlan(bool Hind, float Half, float Chord, float Spot = 0);

    /// <summary>Size of one model unit.</summary>
    public abstract float Size { get; }

    public abstract Vector3 HeadPivot { get; }
    public abstract Vector3 TailStart { get; }
    public abstract float TailStep { get; }
    public abstract Vector3[] WingRoots { get; }
    public abstract LegPair[] Legs { get; }

    /// <summary>Lowest point of a hanging foot.</summary>
    public abstract float Hang { get; }

    /// <summary>Height of the ankle above the ground.</summary>
    public abstract float Ankle { get; }

    /// <summary>Where the light of the right headlight starts, in front of the craft.</summary>
    public abstract Vector3 Lamp { get; }

    public virtual float FinSize => 1;

    /// <summary>How far the craft leans, compared with the small one, and how fast its wings beat.</summary>
    public virtual float Tilt => 1;
    public virtual float Beat => 1;

    /// <summary>How far the head turns sideways, in radians, and how much it follows the look up and down.</summary>
    public virtual float HeadTurn => 1.1f;
    public virtual float HeadNod => 1;

    public virtual Seat? Cockpit => null;

    public readonly ArrayMesh Body = new(), Head = new(), Bulbs = new(), Dishes = new(), Glass = new(), Fin = new(), Pilot = new(), Stick = new(), Panel = new(), Console = new(), Stalk = new();

    /// <summary>Frames of the windows and the post between them: strong ones to be seen from outside, together with the feelers, slim ones to look through.</summary>
    public readonly ArrayMesh Frames = new(), SlimFrames = new();
    public readonly ArrayMesh[] Wings = new ArrayMesh[4], Thighs = new ArrayMesh[3], Shins = new ArrayMesh[3], Feet = new ArrayMesh[3];
    public ArrayMesh[] Tail { get; private set; } = [];

    protected readonly Material White = new StandardMaterial3D
    {
        AlbedoColor = new Color("e9e9e2"), Roughness = 0.34f, ClearcoatEnabled = true, Clearcoat = 0.5f, ClearcoatRoughness = 0.12f,
    };
    protected readonly Material Dark = new StandardMaterial3D { AlbedoColor = new Color("24262a"), Roughness = 0.65f };
    protected readonly ShaderMaterial Wood = new() { Shader = GD.Load<Shader>("res://shaders/wood.gdshader") };
    private readonly ShaderMaterial _cells = new() { Shader = GD.Load<Shader>("res://shaders/wing.gdshader") };

    private readonly Material _spot = new StandardMaterial3D { AlbedoColor = new Color("0f4a3c"), Roughness = 0.4f, CullMode = BaseMaterial3D.CullModeEnum.Disabled };

    private static readonly DragonflyShape?[] Made = new DragonflyShape?[Craft.All.Length];

    /// <summary>Shape of a craft. The first call for each takes a moment.</summary>
    public static DragonflyShape Of(byte craft) => Made[craft] ??= craft == Craft.Large ? new LargeDragonfly() : new SmallDragonfly();

    /// <summary>Two headlights: oval housings with reflector, bulb, ring of light and glass lens.</summary>
    /// <param name="place">Of the right one.</param>
    /// <param name="outwards">Angle by which it looks to the side.</param>
    /// <param name="depth">Of the housing, compared with r.</param>
    protected void MakeLamps(Vector3 place, float r, float outwards, float depth = 2.3f)
    {
        MeshMaker white = new(), wood = new(), dark = new(), bulb = new(), dish = new(), glass = new();
        foreach (int side in (int[])[1, -1])
        {
            // The lamp looks along -z of its frame: outwards and slightly down.
            var at = new Transform3D(Basis.FromEuler(new Vector3(-0.08f, -side * outwards, 0)), new Vector3(side * place.X, place.Y, place.Z) - HeadPivot);
            MeshMaker Part(MeshMaker m, Vector3 center, Vector3 radii, float from, float to, bool inside = false) =>
                m.Surface(32, 12, (u, v) =>
                {
                    var (s, c) = MathF.SinCos(Mathf.Pi * Mathf.Lerp(from, to, v));
                    return at * (center + radii * new Vector3(s * MathF.Cos(u * Mathf.Tau), s * MathF.Sin(u * Mathf.Tau), -c));
                }, _ => at * center, inside);
            Part(white, Vector3.Zero, new Vector3(r * 0.99f, r * 1.14f, r * depth), 0.5f, 1);
            Part(dish, Vector3.Zero, new Vector3(r * 0.93f, r * 1.08f, r * 0.95f), 0.5f, 1, inside: true);
            wood.Ring(at, new Vector2(r * 0.99f, r * 1.15f), 0.0078f);
            Part(bulb, new Vector3(0, 0, r * 0.45f), Vector3.One * (r * 0.30f), 0, 1);
            bulb.Ring(at * new Transform3D(Basis.Identity, new Vector3(0, 0, r * 0.14f)), new Vector2(r * 0.77f, r * 0.91f), 0.0042f);
            dark.Rod(at * new Vector3(0, 0, r * 0.9f), at * new Vector3(0, 0, r * 0.6f), r * 0.2f, r * 0.17f);
            Part(glass, Vector3.Zero, new Vector3(r * 0.95f, r * 1.10f, r * 0.50f), 0, 0.5f);
        }
        white.AddTo(Head, White);
        wood.AddTo(Head, Wood);
        dark.AddTo(Head, Dark);
        bulb.AddTo(Bulbs, White);
        dish.AddTo(Dishes, White);
        glass.AddTo(Glass, new StandardMaterial3D
        {
            AlbedoColor = new Color(0.9f, 1, 1, 0.10f), Transparency = BaseMaterial3D.TransparencyEnum.Alpha, Roughness = 0.03f, MetallicSpecular = 0.8f,
        });
    }

    /// <param name="radius">Along the tail, from 0 to 1.</param>
    protected void MakeTail(int count, Func<float, float> radius)
    {
        Tail = new ArrayMesh[count];
        for (int i = 0; i < Tail.Length; i++)
        {
            float Radius(float t) => radius((i + t) / Tail.Length);
            Tail[i] = new ArrayMesh();
            // Overlaps with the next one, so that no gap opens when bending.
            new MeshMaker().Tube(t => new Vector3(0, 0, TailStep * t), t => Radius(t) * (1 + 0.07f * MathF.Sin(t * Mathf.Pi)), Vector3.Up, 8, 24)
                .Ball(new Vector3(0, 0, TailStep), Radius(1) * 0.99f, 20).AddTo(Tail[i], White);
            new MeshMaker().Ring(new Transform3D(Basis.Identity, Vector3.Zero), Vector2.One * (Radius(0) + 0.001f), 0.0068f, 24)
                .Ball(Vector3.Zero, Radius(0) * 0.98f, 16).AddTo(Tail[i], Wood);
        }
        // Two fins shaped like leaves, one flat and one upright
        const float length = 0.21f;
        float Half(float t) => 0.066f * MathF.Pow(Math.Max(0, MathF.Sin(Mathf.Pi * MathF.Pow(Math.Clamp(t, 0, 1), 0.8f))), 0.8f);
        Vector3 Flat(float side, float t) => new(side * Half(t), 0.25f * Half(t) * Math.Abs(side), 0.01f + length * t);
        Vector3 Upright(float share, float t) => new(0, 1.55f * Half(t) * share, 0.01f + length * 0.85f * t + 0.45f * Half(t) * share);
        new MeshMaker().Surface(8, 20, (u, v) => Flat(u * 2 - 1, v)).Surface(6, 20, Upright).AddTo(Fin, White);
        new MeshMaker().Tube(t => Flat(1, t), _ => 0.0048f, Vector3.Up, 24, 6).Tube(t => Flat(-1, t), _ => 0.0048f, Vector3.Up, 24, 6)
            .Tube(t => Upright(1, t), _ => 0.0048f, Vector3.Right, 24, 6)
            .Rod(Vector3.Zero, new Vector3(0, 0, 0.018f + length), 0.0095f, 0.0042f).AddTo(Fin, Wood);
    }

    protected void MakeWings(WingPlan front, WingPlan hind)
    {
        for (int i = 0; i < 4; i++) Wings[i] = MakeWing(i / 2 == 1 ? hind : front, i % 2 == 1);
    }

    private ArrayMesh MakeWing(WingPlan plan, bool mirrored)
    {
        var (hind, half, chord, spot) = plan;
        float Smooth(float x, float end) => Mathf.SmoothStep(0, 1, Math.Clamp(x / end, 0, 1));
        float Middle(float x) => hind ? 0.05f * Smooth(x, 0.4f) : -0.02f * Smooth(x, 0.15f);
        float Width(float x) => chord * (0.55f + 0.6f * Smooth(x, 0.5f)) * MathF.Sqrt(Math.Max(0, 1 - MathF.Pow((x - half) / half, 2)));
        Vector3 Point(float x, float z) => new(x, -0.10f * x * x, z);
        // Ends meet smoothly if the steps along the wing are small at both ends.
        float Along(float t) => half * (1 - MathF.Cos(Mathf.Pi * t));
        Vector3 Edge(float t) // all around, starting at the root
        {
            t -= MathF.Floor(t);
            float x = half * (1 - MathF.Cos(Mathf.Tau * t));
            return Point(x, Middle(x) + Width(x) * (t < 0.5f ? -1 : 1));
        }
        var mesh = new ArrayMesh();
        new MeshMaker { Mirrored = mirrored }.Surface(8, 40, (u, v) =>
        {
            float x = Along(v);
            return Point(x, Middle(x) + Width(x) * (2 * u - 1));
        }, uv: (u, v) => new Vector2(Along(v), Middle(Along(v)) + Width(Along(v)) * (2 * u - 1))).AddTo(mesh, _cells);

        var wood = new MeshMaker { Mirrored = mirrored };
        wood.Tube(Edge, _ => 0.0068f, Vector3.Up, 96, 8);
        wood.Tube(t => Point(2 * half * t, Middle(2 * half * t)), t => 0.0072f * (1 - 0.5f * t), Vector3.Up, 24, 8);
        for (float x = 0.07f; x < 2 * half - 0.05f; x += 0.11f)
        {
            foreach (int side in (int[])[-1, 1])
            {
                float end = 0; // follows the slanted rib until it meets the edge
                while (end < 0.3f && x + 0.8f * end < 2 * half && end < Width(x + 0.8f * end)) end += 0.004f;
                wood.Tube(t => Point(x + 0.8f * end * t, Middle(x + 0.8f * end * t) + side * end * t), _ => 0.0032f, Vector3.Up, 6, 6);
            }
        }
        wood.AddTo(mesh, Wood);
        if (spot > 0) // the dark cell near the tip that real dragonflies have
        {
            foreach (float y in (float[])[0.0025f, -0.0025f])
            {
                new MeshMaker { Mirrored = mirrored }.Surface(4, 8, (u, v) =>
                {
                    float x = 2 * half * (spot + 0.05f * (2 * v - 1));
                    return Point(x, Middle(x) - Width(x) + 0.030f * u) + new Vector3(0, y, 0);
                }).AddTo(mesh, _spot);
            }
        }
        return mesh;
    }

    /// <summary>Each part starts at its joint and points along -z.</summary>
    protected void MakeLeg(int i)
    {
        var p = Legs[i];
        float w = p.Thickness;
        Vector3 Z(float z) => new(0, 0, -z);
        (Thighs[i], Shins[i], Feet[i]) = (new ArrayMesh(), new ArrayMesh(), new ArrayMesh());
        new MeshMaker().Tube(t => Z(p.Thigh * t), t => w * (0.85f + 0.45f * MathF.Sin(Mathf.Pi * MathF.Pow(t, 0.7f))), Vector3.Up, 10, 12).AddTo(Thighs[i], White);
        new MeshMaker().Ball(Vector3.Zero, w * 1.5f).AddTo(Thighs[i], Wood);
        new MeshMaker().Ball(Vector3.Zero, w * 1.15f).Rod(Vector3.Zero, Z(p.Shin), w * 0.72f, w * 0.48f).AddTo(Shins[i], Wood);
        new MeshMaker().Ball(Vector3.Zero, w * 0.72f).Rod(Vector3.Zero, Z(p.Sole), w * 0.55f, w * 0.34f)
            .Ellipsoid(Z(p.Sole * 0.96f) + new Vector3(0, -w * 0.15f, 0), new Vector3(w * 0.85f, w * 0.42f, w * 1.1f), detail: 12).AddTo(Feet[i], Dark);
    }
}
