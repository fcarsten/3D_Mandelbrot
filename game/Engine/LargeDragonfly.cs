using Godot;

namespace MandelbrotFlyer.Engine;

/// <summary>
/// The large dragonfly for a crew of two. Its head is the cockpit, the compound eyes are domes of six-sided windows, and the
/// chest is the cargo hold. Head and chest are smooth blends of ellipsoids, given by their distance functions.
/// </summary>
public sealed class LargeDragonfly : DragonflyShape
{
    // All positions in this file are as in the sketch, with the neck at zero; the model is moved so that it turns around its chest.
    private static readonly Vector3 Middle = new(0, 0, 0.20f), Neck = new(0, -0.005f, -0.02f);
    private static readonly Vector3 EyeCenter = new(0.072f, 0.030f, -0.225f), EyeRadii = new(0.204f, 0.190f, 0.190f);
    private static readonly Vector3 LampPlace = new(0.062f, -0.118f, -0.448f), Crew = new(0.128f, 0.006f, -0.150f);
    private static readonly Vector3 StickFoot = new(-0.128f, -0.118f, -0.262f), StalkFoot = new(-0.030f, -0.120f, -0.305f);

    public override float Size => 2.5f;
    public override Vector3 HeadPivot => Neck - Middle;
    public override Vector3 TailStart => new Vector3(0, 0.045f, 0.47f) - Middle;
    public override float TailStep => 0.099f;
    public override Vector3[] WingRoots { get; } = [new Vector3(0.115f, 0.225f, 0.18f) - Middle, new Vector3(0.120f, 0.215f, 0.35f) - Middle];
    public override float Hang => 0.52f;
    public override float Ankle => 0.018f;
    public override Vector3 Lamp => LampPlace - Middle - new Vector3(0, 0, 0.05f);
    public override float FinSize => 1.5f;
    public override float Tilt => 0.65f;
    public override float Beat => 0.6f;
    public override float HeadTurn => 0.35f;
    public override float HeadNod => 0.4f;
    public override Seat Cockpit { get; } = new(new Vector3(-0.140f, 0.128f, -0.225f) - Neck, new Vector3(0, 0.12f, -0.20f) - Neck, 0.55f, StickFoot - Neck,
        new Transform3D(Basis.FromEuler(new Vector3(-0.60f, -0.10f, 0)) * new Basis(Vector3.Right, 0.1745f) * Basis.FromScale(Vector3.One * 0.5f), new Vector3(-0.066f, 0.048f, -0.304f) - Neck), StalkFoot - Neck, -0.47f);

    public override LegPair[] Legs { get; } =
    [
        new(new Vector3(0.105f, -0.190f, -0.170f), new Vector2(0.375f, -0.530f), new Vector3(-0.015f, -0.130f, 0.000f), new Vector3(0.15f, -0.15f, 1), 0.275f, 0.365f, 0.097f, 0.0200f),
        new(new Vector3(0.125f, -0.190f, -0.100f), new Vector2(0.520f, -0.115f), new Vector3(0.000f, -0.128f, -0.010f), new Vector3(0.20f, -0.20f, 1), 0.300f, 0.355f, 0.090f, 0.0205f),
        new(new Vector3(0.120f, -0.190f, -0.025f), new Vector2(0.460f, 0.500f), new Vector3(0.035f, -0.115f, -0.015f), new Vector3(0.22f, -0.15f, 1), 0.424f, 0.420f, 0.105f, 0.0210f),
    ];

    public LargeDragonfly()
    {
        MakeChest();
        MakeHead();
        MakeCrew();
        MakeLamps(LampPlace - Middle, 0.040f, 0.16f, 1.1f); // must not reach into the cockpit
        // Thick at the chest, slim, and a little thicker again near the end
        MakeTail(10, t => 0.049f + 0.062f * MathF.Exp(-9 * t) + 0.013f * MathF.Exp(-MathF.Pow((t - 0.77f) / 0.09f, 2)) - 0.018f * Mathf.SmoothStep(0.88f, 1, t));
        MakeWings(new WingPlan(false, 0.53f, 0.116f, 0.85f), new WingPlan(true, 0.49f, 0.150f, 0.85f));
        for (int i = 0; i < 3; i++) MakeLeg(i);
    }

    private static float Ellipsoid(Vector3 p, Vector3 r)
    {
        float a = (p / r).Length(), b = (p / (r * r)).Length();
        return b < 1e-5f ? -Math.Min(r.X, Math.Min(r.Y, r.Z)) : a * (a - 1) / b;
    }

    /// <summary>The smaller one, with a smooth transition of width k.</summary>
    private static float Blend(float a, float b, float k)
    {
        float h = Math.Max(k - Math.Abs(a - b), 0) / k;
        return Math.Min(a, b) - h * h * k * 0.25f;
    }

    /// <summary>Lower part of the head, which carries the lamps.</summary>
    private static float Face(Vector3 p) => Blend(Ellipsoid(p - new Vector3(0, -0.100f, -0.290f), new Vector3(0.135f, 0.090f, 0.135f)),
        Ellipsoid(p - new Vector3(0, -0.055f, -0.345f), new Vector3(0.055f, 0.060f, 0.070f)), 0.03f);

    /// <summary>Right half of the head.</summary>
    private static float HeadAt(Vector3 p) => Blend(Blend(Ellipsoid(p - EyeCenter, EyeRadii),
        Ellipsoid(p - new Vector3(0, 0, -0.165f), new Vector3(0.205f, 0.200f, 0.165f)), 0.012f), Face(p), 0.018f);

    private static float Chest(Vector3 p) => Blend(Ellipsoid(p - new Vector3(0, 0.005f, 0.20f), new Vector3(0.205f, 0.225f, 0.245f)),
        Ellipsoid(p - new Vector3(0, 0.060f, 0.29f), new Vector3(0.165f, 0.180f, 0.245f)), 0.07f);

    /// <summary>Largest parameter up to the limit for which a condition still holds.</summary>
    private static float Last(float limit, Func<float, bool> holds)
    {
        float from = 0, to = limit;
        for (int i = 0; i < 24; i++)
        {
            float middle = (from + to) / 2;
            if (holds(middle)) from = middle;
            else to = middle;
        }
        return from;
    }

    private static Vector3 Around(Vector3 center, Vector3 way, Func<Vector3, float> distance) => center + way * Last(1, t => distance(center + way * t) < 0);

    // Places on an eye are given by the angle from the middle of its window, and the direction around it.
    private static readonly Vector3 Axis = new Vector3(0.60f, 0.30f, -0.74f).Normalized(), Across = Axis.Cross(Vector3.Up).Normalized(), Upwards = Across.Cross(Axis);

    /// <summary>Right half of the head, seen from the middle of the eye; ends at the plane between both halves.</summary>
    private static Vector3 OnHead(float turn, float angle)
    {
        var way = (Axis * MathF.Cos(angle) + (Across * MathF.Cos(turn) + Upwards * MathF.Sin(turn)) * MathF.Sin(angle)) * EyeRadii;
        var p = EyeCenter + way * Last(3, t => EyeCenter.X + way.X * t > 0 && HeadAt(EyeCenter + way * t) < 0);
        return p.X < 1e-5f ? p with { X = 0 } : p;
    }

    /// <summary>Values for all directions around an eye, as they take long to calculate.</summary>
    private sealed class Table(Func<float, float> f)
    {
        private const int Count = 512;
        private readonly float[] _values = [.. Enumerable.Range(0, Count).Select(i => f(i * Mathf.Tau / Count))];

        public float At(float turn)
        {
            float x = Mathf.PosMod(turn / Mathf.Tau, 1) * Count;
            int i = (int)x;
            return Mathf.Lerp(_values[i % Count], _values[(i + 1) % Count], x - i);
        }
    }

    /// <summary>First angle at which something becomes true.</summary>
    private static float First(float turn, Func<Vector3, float, bool> f)
    {
        const float step = 0.05f;
        for (float angle = step; angle < Mathf.Pi; angle += step)
        {
            if (!f(OnHead(turn, angle), angle)) continue;
            return angle - step + Last(step, t => !f(OnHead(turn, angle - step + t), angle - step + t));
        }
        return Mathf.Pi;
    }

    private void MakeHead()
    {
        const float middle = 0.0026f; // half the width of the post between the eyes
        Table Window(float side) => new(turn => First(turn, (p, angle) => p.X <= side || angle > 1.30f || Face(p) < 0.012f));
        Table window = Window(middle), toPost = Window(0);
        var seam = new Table(turn => First(turn, (p, _) => p.X <= 0));
        var inside = new Vector3(0, 0, -0.20f);

        MeshMaker shell = new() { Offset = -Neck }, left = new() { Offset = -Neck, Mirrored = true };
        MeshMaker lining = new() { Offset = -Neck }, wood = new() { Offset = -Neck }, glass = new() { Offset = -Neck }, woodLeft = new() { Offset = -Neck, Mirrored = true },
            glassLeft = new() { Offset = -Neck, Mirrored = true }, liningLeft = new() { Offset = -Neck, Mirrored = true };

        Vector3 Hull(float u, float v)
        {
            float turn = u * Mathf.Tau, from = window.At(turn);
            return OnHead(turn, Mathf.Lerp(from, Math.Max(from, seam.At(turn)), v));
        }
        Vector2 Cell(float turn, float angle) => new Vector2(MathF.Cos(turn), MathF.Sin(turn)) * angle * CellsPerRadian;
        foreach (var m in (MeshMaker[])[shell, left]) m.Surface(128, 40, Hull, _ => EyeCenter);
        foreach (var m in (MeshMaker[])[lining, liningLeft]) m.Surface(64, 20, (u, v) =>
        {
            // As thin as the post where the hull is only a narrow strip, which would block the view otherwise
            float turn = u * Mathf.Tau, strip = Mathf.SmoothStep(0.05f, 0.4f, seam.At(turn) - window.At(turn));
            return inside + (Hull(u, v) - inside) * Mathf.Lerp(0.995f, 0.955f, strip);
        }, _ => inside, inside: true);
        foreach (var m in (MeshMaker[])[glass, glassLeft])
        {
            m.Surface(64, 20, (u, v) => OnHead(u * Mathf.Tau, v * window.At(u * Mathf.Tau)) - Axis * 0.003f, _ => EyeCenter,
                uv: (u, v) => Cell(u * Mathf.Tau, v * window.At(u * Mathf.Tau)));
        }
        foreach (var m in (MeshMaker[])[wood, woodLeft])
        {
            // The rim is strong all around, but slim at the post, which the pilot looks past.
            Vector3 Rim(float t) => OnHead(t * Mathf.Tau, window.At(t * Mathf.Tau));
            m.Tube(Rim, t => Mathf.Lerp(0.0012f, 0.0085f, Mathf.SmoothStep(0.01f, 0.08f, Rim(t).X)), Axis, 192, 8);
        }

        foreach (bool mirrored in (bool[])[false, true])
        {
            foreach (var (mesh, thickness) in ((ArrayMesh, float)[])[(Frames, 0.0030f), (SlimFrames, 0.0010f)])
            {
                var frames = new MeshMaker { Offset = -Neck, Mirrored = mirrored };
                AddFrames(frames, toPost, thickness); // into the middle of the post, as a gap shows when looking past it
                frames.AddTo(mesh, Wood);
            }
        }

        // Post between the eyes, along the windows from the back over the top until it vanishes in the face
        Vector3 Ridge(float t)
        {
            float angle = Mathf.Lerp(1.05f, 3.35f, t);
            return Around(inside, new Vector3(0, MathF.Sin(angle), MathF.Cos(angle)), HeadAt);
        }
        var post = new MeshMaker { Offset = -Neck }.Tube(Ridge, _ => 0.0028f, Vector3.Right, 40, 10).Ball(Ridge(0), 0.0028f).Ball(Ridge(1), 0.0028f);
        post.AddTo(Frames, Wood);
        post.AddTo(SlimFrames, Wood);

        wood.Ellipsoid(new Vector3(0, -0.125f, -0.20f), new Vector3(0.165f, 0.008f, 0.155f)); // floor

        shell.AddTo(Head, White);
        left.AddTo(Head, White);
        var cream = new StandardMaterial3D { AlbedoColor = new Color("c9b795"), Roughness = 0.8f };
        lining.AddTo(Head, cream);
        liningLeft.AddTo(Head, cream);
        wood.AddTo(Head, Wood);
        woodLeft.AddTo(Head, Wood);
        var eye = new ShaderMaterial { Shader = GD.Load<Shader>("res://shaders/glass.gdshader") };
        glass.AddTo(Glass, eye);
        glassLeft.AddTo(Glass, eye);

        // Feelers, and the three small eyes of the insect as position lamps
        var feelers = new MeshMaker { Offset = -Neck };
        foreach (int side in (int[])[1, -1]) feelers.Rod(new Vector3(side * 0.040f, -0.045f, -0.400f), new Vector3(side * 0.105f, -0.033f, -0.520f), 0.0055f, 0.0022f);
        feelers.AddTo(Frames, Dark); // the pilot does not see them
        var lamps = new MeshMaker { Offset = -Neck };
        for (int i = -1; i <= 1; i++)
        {
            var way = new Vector3(0, MathF.Sin(2.35f), MathF.Cos(2.35f));
            lamps.Ball(Around(inside, way, HeadAt) + new Vector3(0.024f * i, 0.012f - 0.004f * Math.Abs(i), -0.008f), 0.0085f);
        }
        lamps.AddTo(Bulbs, White);
    }

    private const float CellsPerRadian = 1.6f;

    /// <summary>Frames between the six-sided panes. Each cell adds three of its sides, its neighbours the others.</summary>
    private static void AddFrames(MeshMaker wood, Table window, float thickness)
    {
        const int reach = 4;
        float row = MathF.Sqrt(3) / 2;
        for (int j = -reach; j <= reach; j++)
        {
            for (int i = -reach; i <= reach; i++)
            {
                var center = new Vector2(i + (j % 2 == 0 ? 0 : 0.5f), j * row);
                for (int k = 0; k < 3; k++)
                {
                    Vector2 Corner(int n) => center + Vector2.FromAngle((n + 0.5f) * Mathf.Pi / 3) / MathF.Sqrt(3);
                    Vector2 a = Corner(k), b = Corner(k + 1);
                    bool Open(float t)
                    {
                        var p = a.Lerp(b, t);
                        return p.Length() / CellsPerRadian < window.At(p.Angle());
                    }
                    Vector3 Point(float t)
                    {
                        var p = a.Lerp(b, t);
                        var on = OnHead(p.Angle(), p.Length() / CellsPerRadian);
                        return on + (EyeCenter - on).Normalized() * 0.002f;
                    }
                    // The part of the side that lies in the window
                    const int steps = 24;
                    int first = Enumerable.Range(0, steps + 1).Where(n => Open((float)n / steps)).DefaultIfEmpty(-1).First();
                    if (first < 0) continue;
                    int last = first;
                    while (last < steps && Open((last + 1f) / steps)) last++;
                    // Exactly to the edge, as rim and post are too slim to hide a gap
                    float from = (float)first / steps, to = (float)last / steps;
                    if (first > 0) from -= Last(1f / steps, t => Open((float)first / steps - t));
                    if (last < steps) to += Last(1f / steps, t => Open((float)last / steps + t));
                    if (to - from < 1e-3f) continue;
                    wood.Tube(t => Point(Mathf.Lerp(from, to, t)), _ => thickness, Point((from + to) / 2) - EyeCenter, 4, 6);
                }
            }
        }
    }

    private void MakeCrew()
    {
        var skin = new StandardMaterial3D { AlbedoColor = new Color("d9a27e"), Roughness = 0.7f };
        var seats = new MeshMaker { Offset = -Neck };
        foreach (int side in (int[])[-1, 1]) // the pilot sits on the left
        {
            var seat = Crew * new Vector3(side, 1, 1);
            seats.Ellipsoid(seat + new Vector3(0, 0.040f, 0.062f), new Vector3(0.056f, 0.098f, 0.016f)).Ellipsoid(seat + new Vector3(0, -0.085f, -0.005f), new Vector3(0.056f, 0.018f, 0.068f));
            var mesh = side < 0 ? Pilot : Head;
            MeshMaker Part() => new() { Offset = seat - Neck };
            MeshMaker shirt = Part(), body = Part(), trousers = Part(), hair = Part();
            shirt.Rod(new Vector3(0, 0.040f, 0.004f), new Vector3(0, -0.045f, 0.012f), 0.036f, 0.040f);
            body.Ball(new Vector3(0, 0.118f, -0.004f), 0.033f, 20).Rod(new Vector3(0, 0.070f, 0.002f), new Vector3(0, 0.100f, 0), 0.013f, 0.013f);
            hair.Ellipsoid(new Vector3(0, 0.129f, 0.006f), new Vector3(0.036f, 0.031f, 0.036f));
            foreach (int arm in (int[])[-1, 1])
            {
                Vector3 shoulder = new(arm * 0.042f, 0.052f, 0.002f), elbow = new(arm * 0.058f, 0.000f, -0.030f);
                // The pilot holds stick and lever, the passenger rests the hands on the knees.
                var hand = side > 0 ? new Vector3(arm * 0.028f, -0.026f, -0.082f) : arm > 0 ? new Vector3(0.006f, -0.006f, -0.112f) : Lever - seat;
                shirt.Rod(shoulder, elbow, 0.017f, 0.014f).Rod(elbow, elbow.Lerp(hand, 0.55f), 0.014f, 0.012f);
                body.Rod(elbow.Lerp(hand, 0.5f), hand, 0.009f, 0.010f);
                Vector3 hip = new(arm * 0.022f, -0.058f, 0.005f), knee = new(arm * 0.028f, -0.050f, -0.085f);
                trousers.Rod(hip, knee, 0.022f, 0.018f).Rod(knee, new Vector3(arm * 0.028f, -0.110f, -0.100f), 0.016f, 0.012f);
            }
            shirt.AddTo(mesh, Cloth(side < 0 ? "d9a520" : "4a72b0"));
            body.AddTo(mesh, skin);
            trousers.AddTo(mesh, Cloth("3c4653"));
            hair.AddTo(mesh, Cloth(side < 0 ? "3a2415" : "6e4a26"));
        }
        seats.AddTo(Head, Cloth("2f6b62"));

        // Stick of a helicopter between the knees of the pilot, bent towards the hand, and the lever at the side of the seat
        var metal = new StandardMaterial3D { AlbedoColor = new Color("b9bcc0"), Metallic = 0.7f, Roughness = 0.35f };
        Vector3 bend = new(0, 0.050f, -0.022f), neck = new(0, 0.092f, -0.006f), grip = new(0, 0.130f, 0.002f);
        new MeshMaker().Rod(Vector3.Zero, bend, 0.0042f, 0.0038f).Rod(bend, neck, 0.0038f, 0.0038f).AddTo(Stick, metal);
        new MeshMaker().Rod(neck, grip, 0.0070f, 0.0085f).Ellipsoid(grip + new Vector3(0, 0.004f, -0.002f), new Vector3(0.0100f, 0.0095f, 0.0120f), detail: 16)
            .Rod(grip + new Vector3(0, -0.010f, -0.008f), grip + new Vector3(0, -0.018f, -0.013f), 0.0025f, 0.0025f).AddTo(Stick, Dark);
        new MeshMaker().Ball(grip + new Vector3(0, 0.012f, 0.004f), 0.0036f, 10).AddTo(Stick, Cloth("c8452e"));
        new MeshMaker { Offset = -Neck }.Ellipsoid(StickFoot, new Vector3(0.018f, 0.012f, 0.018f), detail: 16).AddTo(Head, Dark);
        var lever = Lever + new Vector3(0, 0.002f, -0.012f);
        new MeshMaker { Offset = -Neck }.Rod(new Vector3(lever.X, -0.110f, -0.130f), lever, 0.0042f, 0.0042f).AddTo(Head, metal);
        new MeshMaker { Offset = -Neck }.Rod(Lever + new Vector3(0, -0.010f, 0.010f), lever, 0.0070f, 0.0080f).AddTo(Head, Dark);
        MakePanel();
    }

    /// <summary>Where the left hand of the pilot holds the lever.</summary>
    private static readonly Vector3 Lever = Crew * new Vector3(-1, 1, 1) + new Vector3(-0.066f, -0.050f, -0.070f);

    /// <summary>Instrument panel on a slim stalk in the middle, turned towards the pilot, whose view down on the left stays free. Its middle is at zero.</summary>
    private void MakePanel()
    {
        const float part = 0.0385f; // size of one dial
        var half = new Vector2(Instruments.Parts * part / 2, part / 2);
        new MeshMaker().Surface(1, 1, (u, v) => new Vector3((2 * u - 1) * half.X, (2 * v - 1) * half.Y, 0), _ => Vector3.Forward, uv: (u, v) => new Vector2(u, 1 - v)).AddTo(Panel, Dark);

        var box = new MeshMaker();
        Vector3 Edge(float t, float grow, float z)
        {
            var q = RoundedBox(t, half + Vector2.One * grow, 0.010f);
            return new Vector3(q.X, q.Y, z);
        }
        var back = new Vector3(0, 0, -0.03f);
        box.Surface(96, 1, (u, v) => Edge(u, 0.0045f * v, -0.0006f), _ => back); // around the picture
        box.Surface(96, 10, (u, v) => Edge(u, 0.0045f - 0.012f * v * v, -0.030f * v), v => new Vector3(0, 0, -0.030f * v));
        box.Surface(96, 1, (u, v) => (new Vector3(0, 0, -0.030f)).Lerp(Edge(u, -0.0075f, -0.030f), v), _ => Vector3.Zero);
        // A hood keeps the sun off the dials.
        float Brim(float u) => 0.010f * (1 - MathF.Pow(Math.Abs(2 * u - 1), 8));
        box.Surface(24, 4, (u, v) => new Vector3((2 * u - 1) * (half.X + 0.004f), half.Y + 0.0045f + 0.002f * MathF.Sin(v * Mathf.Pi), Mathf.Lerp(-0.020f, Brim(u), v)));
        box.Surface(24, 1, (u, v) => new Vector3((2 * u - 1) * (half.X + 0.004f), half.Y + 0.0030f + 0.0015f * v, Brim(u)), _ => back);
        box.Surface(24, 1, (u, v) => new Vector3((2 * u - 1) * (half.X + 0.004f), half.Y + 0.0030f, Mathf.Lerp(-0.001f, Brim(u), v)), _ => Vector3.Up);
        box.Ball(back, 0.0090f, 20);
        box.AddTo(Console, new StandardMaterial3D { AlbedoColor = new Color("2b2d31"), Roughness = 0.85f });

        var rings = new MeshMaker();
        for (int i = 0; i < 3; i++)
            rings.Ring(new Transform3D(Basis.Identity, new Vector3((i - 1.5f) * part, 0, 0.0006f)), Vector2.One * (part * 0.445f), 0.0013f, 40);
        var metal = new StandardMaterial3D { AlbedoColor = new Color("8d9094"), Metallic = 0.8f, Roughness = 0.35f };
        rings.AddTo(Console, metal);
        new MeshMaker().Tube(t => new Vector3(0, 0, -t), t => 0.0042f + 0.0014f * t, Vector3.Up, 1, 16).AddTo(Stalk, metal);
        new MeshMaker { Offset = -Neck }.Ellipsoid(StalkFoot, new Vector3(0.016f, 0.008f, 0.016f), detail: 20).AddTo(Head, Dark);
    }

    private static StandardMaterial3D Cloth(string color) => new() { AlbedoColor = new Color(color), Roughness = 0.9f };

    private void MakeChest()
    {
        var center = new Vector3(0, 0.03f, 0.23f);
        new MeshMaker { Offset = -Middle }.Surface(64, 40, (u, v) =>
        {
            var (s, c) = MathF.SinCos(v * Mathf.Pi);
            return Around(center, new Vector3(s * MathF.Cos(u * Mathf.Tau), s * MathF.Sin(u * Mathf.Tau), -c), Chest);
        }, _ => center).AddTo(Body, White);

        var dark = new MeshMaker { Offset = -Middle };
        var green = new MeshMaker { Offset = -Middle };
        var wood = new MeshMaker { Offset = -Middle };
        dark.Tube(t => new Vector3(0, -0.005f, Mathf.Lerp(-0.055f, 0.03f, t)), _ => 0.125f, Vector3.Up, 2, 40);
        wood.Ring(new Transform3D(Basis.Identity, new Vector3(0, -0.005f, -0.005f)), Vector2.One * 0.135f, 0.013f, 48);

        // The plates of the chest lean backwards, as does the cargo door on each side.
        Vector3 Side(int side, float along, float y)
        {
            float z = 0.185f + 0.30f * y + along;
            return new Vector3(side * Last(0.5f, x => Chest(new Vector3(x, y, z)) < 0), y, z);
        }
        foreach (int side in (int[])[1, -1])
        {
            Vector3 Seam(float along, float t) => Side(side, along, Mathf.Lerp(0.185f, -0.150f, t));
            dark.Tube(t => Seam(-0.135f, t), _ => 0.0026f, Vector3.Right, 24, 6).Tube(t => Seam(0.135f, t), _ => 0.0026f, Vector3.Right, 24, 6);
            green.Tube(t => Seam(0.158f, t), _ => 0.0065f, Vector3.Right, 24, 8);
            dark.Tube(t =>
            {
                var q = RoundedBox(t, new Vector2(0.095f, 0.110f), 0.035f);
                return Side(side, q.X, q.Y - 0.005f);
            }, _ => 0.0030f, Vector3.Right, 72, 6);
            var handle = Side(side, -0.065f, 0.0f);
            wood.Rod(handle, Side(side, -0.065f, -0.035f), 0.006f, 0.006f);
            foreach (var root in WingRoots) wood.Ball((root + Middle) * new Vector3(side, 1, 1), 0.030f, 20);
        }
        wood.Tube(t =>
        {
            float angle = Mathf.Lerp(2.45f, 0.55f, t);
            return Around(center, new Vector3(0, MathF.Sin(angle), MathF.Cos(angle)), Chest);
        }, _ => 0.0115f, Vector3.Right, 32, 10);
        wood.Ellipsoid(new Vector3(0, -0.150f, 0.115f), new Vector3(0.135f, 0.085f, 0.145f), detail: 32); // carries the legs
        dark.AddTo(Body, Dark);
        green.AddTo(Body, new StandardMaterial3D { AlbedoColor = new Color("2c6a58"), Roughness = 0.4f });
        wood.AddTo(Body, Wood);
    }

    /// <summary>Outline of a rectangle with round corners.</summary>
    private static Vector2 RoundedBox(float t, Vector2 half, float corner)
    {
        var (s, c) = MathF.SinCos(t * Mathf.Tau);
        var way = new Vector2(c, s);
        return way * Last(1, r =>
        {
            var q = (way * r).Abs() - half + Vector2.One * corner;
            return q.Max(Vector2.Zero).Length() + Math.Min(Math.Max(q.X, q.Y), 0) - corner < 0;
        });
    }
}
