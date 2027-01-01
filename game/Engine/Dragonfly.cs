using Godot;
using Mandel.Engine;

namespace MandelbrotFlyer.Engine;

/// <summary>
/// A mechanical dragonfly, about 2 units across: white ceramic, wood, wings of solar cells, and eyes that are its headlights.
/// Everything that moves is calculated from the state of the drone. Front is -z. Design: docs/VEHICLES.md.
/// </summary>
public partial class Dragonfly : Node3D
{
    /// <summary>Size of the model; all other measures here are in model units.</summary>
    private const float Size = 1.25f;

    private const float LampRadius = 0.060f;
    private static readonly Vector3 LampPlace = new(0.076f, 0.002f, -0.362f), HeadPivot = new(0, 0, -0.225f);

    private static readonly Color Leaf = new("2f9a50");

    /// <summary>Colour of the tail, to tell players apart.</summary>
    public Color Accent { get; init; } = Leaf;

    private readonly Node3D _craft = new() { Scale = Vector3.One * Size }, _head = new() { Position = HeadPivot };
    private readonly List<Node3D> _tail = [];
    private readonly Wing[] _wings = new Wing[4];
    private readonly Leg[] _legs = new Leg[6];
    private StandardMaterial3D _bulb = null!, _dish = null!;

    private double _time;
    private float _beat, _stroke, _unfold, _turn, _rise, _bend, _dip, _dipSpeed, _heading;
    private Vector2 _look;
    private bool _stood, _posed;

    /// <summary>Largest distance between a foot and the ground in the last pose, in units, if the drone stands.</summary>
    public float FootGap { get; private set; }

    /// <summary>Where the headlights are, for a drone looking along -z.</summary>
    public static Vector3 Lamp(int side) => new(side * LampPlace.X * Size, 0, (LampPlace.Z - 0.05f) * Size);

    public override void _Ready()
    {
        AddChild(_craft);
        var parts = Parts.Shared;
        _bulb = new StandardMaterial3D { AlbedoColor = Colors.White, EmissionEnabled = true, Emission = new Color("ffe7b8"), Roughness = 0.4f };
        _dish = new StandardMaterial3D { AlbedoColor = new Color("f0f0ea"), Metallic = 1, Roughness = 0.18f, EmissionEnabled = true, Emission = new Color("ffdca0") };
        Add(_craft, parts.Body);
        _craft.AddChild(_head);
        Add(_head, parts.Head);
        Add(_head, parts.Bulbs).MaterialOverride = _bulb;
        Add(_head, parts.Dishes).MaterialOverride = _dish;
        Add(_head, parts.Glass).CastShadow = GeometryInstance3D.ShadowCastingSetting.Off;

        Node3D before = _craft;
        for (int i = 0; i < parts.Tail.Length; i++)
        {
            var joint = new Node3D { Position = i == 0 ? Parts.TailStart : new Vector3(0, 0, Parts.TailStep) };
            before.AddChild(joint);
            Add(joint, parts.Tail[i]);
            _tail.Add(before = joint);
        }
        var fin = Add(before, parts.Fin);
        fin.Position = new Vector3(0, 0, Parts.TailStep);
        fin.SetSurfaceOverrideMaterial(0, new StandardMaterial3D
        {
            AlbedoColor = Accent, Roughness = 0.35f, CullMode = BaseMaterial3D.CullModeEnum.Disabled, BacklightEnabled = true, Backlight = Accent * 0.5f,
        });

        for (int i = 0; i < 4; i++)
        {
            int side = i % 2 == 0 ? 1 : -1;
            var node = Add(_craft, parts.Wings[i]);
            node.Position = Parts.WingRoots[i / 2] * new Vector3(side, 1, 1);
            _wings[i] = new Wing(node, side, i / 2 == 1);
        }
        for (int i = 0; i < 6; i++)
        {
            int side = i % 2 == 0 ? 1 : -1, pair = i / 2;
            _legs[i] = new Leg(Leg.Pairs[pair], side, pair, Add(_craft, parts.Thighs[pair]), Add(_craft, parts.Shins[pair]), Add(_craft, parts.Feet[pair]));
        }
    }

    private static MeshInstance3D Add(Node3D parent, Mesh mesh)
    {
        var node = new MeshInstance3D { Mesh = mesh };
        parent.AddChild(node);
        return node;
    }

    /// <summary>Moves all parts the way the drone flies or stands.</summary>
    /// <param name="ground">Surface around the drone, in the units and around the origin of <paramref name="s"/>; null for a drone far away.</param>
    /// <param name="lamps">Brightness of the headlights, 0 to 1.</param>
    public void Pose(in DroneState s, Func<float, float, float>? ground, float lamps, double delta)
    {
        float dt = (float)Math.Min(delta, 0.05);
        float Follow(float rate) => 1 - MathF.Exp(-rate * dt);
        _time += dt;
        bool still = s.Phase == FlightPhase.Landed;
        float down = Math.Clamp(s.Sunk / (Flight.Clearance - Flight.Stand), 0, 1); // 1 standing
        float body = s.Heading + s.Twist;
        if (!_posed) (_heading, _posed, _stood, _unfold) = (body, true, still, still ? 1 : 0);

        float speed = new Vector2(s.Velocity.X, s.Velocity.Z).Length();
        float turned = dt > 0 ? Mathf.AngleDifference(_heading, body) / dt : 0;
        _heading = body;
        _turn = Mathf.Lerp(_turn, Math.Clamp(turned, -3, 3), Follow(5));
        _rise = Mathf.Lerp(_rise, Math.Clamp(s.Velocity.Y / 8, -1, 1) * (1 - down), Follow(4));

        // The body sways a little in the air, and springs on its legs after touching down.
        if (still && !_stood) _dipSpeed = -0.45f;
        _stood = still;
        _dipSpeed += (-170 * _dip - 15 * _dipSpeed) * dt;
        _dip += _dipSpeed * dt;
        float sway = (float)Math.Sin(_time * 2.1) * 0.014f * (1 - down) / (1 + speed / 5) + (float)Math.Sin(_time * 1.4) * 0.0025f * down;
        float offset = _dip + sway;

        float tilt = FlightStyle.All[s.Style].MaxTilt;
        var up = new Vector3(-s.Slope.X, 1, -s.Slope.Y).Normalized();
        var lean = up.DistanceSquaredTo(Vector3.Up) < 1e-8f ? Basis.Identity : new Basis(new Quaternion(Vector3.Up, up));
        // Standing, the head is a little lower than the tail.
        var basis = lean * Basis.FromEuler(new Vector3(-s.Tilt.Y * tilt - 0.10f * down, body, -s.Lean * tilt));
        _craft.Transform = new Transform3D(basis.Scaled(Vector3.One * Size), new Vector3(0, offset, 0));

        // The head turns towards what the pilot looks at, and stays level when the body tilts.
        var look = new Vector2(Math.Clamp(-Mathf.Wrap(s.Twist, -Mathf.Pi, Mathf.Pi), -1.1f, 1.1f), Math.Clamp(s.Pitch * 0.6f, -0.5f, 0.35f) + 0.6f * s.Tilt.Y * tilt + 0.10f * down);
        _look = _look.Lerp(look, Follow(9));
        _head.Rotation = new Vector3(_look.Y, _look.X, 0);
        _bulb.EmissionEnergyMultiplier = 0.7f + 7 * lamps;
        _dish.EmissionEnergyMultiplier = 0.05f + 1.6f * lamps;

        // The tail bends against turns and lags behind when climbing. Resting, it points up.
        _bend = Mathf.Lerp(_bend, 0.030f - 0.055f * down + 0.05f * _rise + 0.02f * s.Tilt.Y, Follow(5));
        for (int i = 0; i < _tail.Count; i++)
        {
            float breath = 0.006f * (float)Math.Sin(_time * 1.4 - i * 0.5);
            _tail[i].Rotation = new Vector3(_bend + breath, -0.045f * _turn, 0);
        }

        MoveWings(s, down, still, speed, dt);

        // Legs: folded in flight, half out when slow and close to the ground.
        float below = ground?.Invoke(0, 0) ?? s.Y - Flight.Clearance + s.Sunk;
        bool near = FlightStyle.All[s.Style].Hover <= 0 && s.Y - below < 2.2f && speed < 5 && s.Tilt.Length() < 0.5f;
        float goal = s.Phase != FlightPhase.Flying || down > 0.5f ? 1 : near ? 0.6f : 0;
        _unfold = Mathf.MoveToward(_unfold, goal, dt * (goal > _unfold ? 1.9f : 1.3f));
        var inverse = basis.Transposed();
        var yaw = lean * new Basis(Vector3.Up, body);
        FootGap = 0;
        foreach (var leg in _legs)
        {
            var at = yaw * leg.Foot;
            float land = ground != null ? ground(at.X * Size, at.Z * Size) : below + (s.Slope.X * at.X + s.Slope.Y * at.Z) * Size;
            at.Y = (land - s.Y - offset) / Size;
            float gap = leg.Move(at, up, yaw, inverse, _unfold);
            if (still) FootGap = Math.Max(FootGap, gap * Size);
        }
    }

    private void MoveWings(in DroneState s, float down, bool still, float speed, float dt)
    {
        // Strong strokes when hovering, climbing and speeding up; weak ones when gliding.
        float effort = Math.Clamp(0.6f + 0.5f * s.Tilt.Length() + 0.5f * Math.Max(0, _rise) - 0.35f * Math.Min(1, speed / 20), 0.25f, 1.2f);
        float goal = still ? 0 : effort;
        _stroke = Mathf.Lerp(_stroke, goal, 1 - MathF.Exp(-(still ? 3.5f : 7) * dt));
        _beat = (_beat + dt * Mathf.Tau * Mathf.Lerp(7, 13, Math.Min(1, _stroke))) % Mathf.Tau;
        float rest = still ? 1 - Math.Min(1, _stroke * 2) : 0;
        foreach (var w in _wings)
        {
            // Hovering, the pairs beat against each other; with full power, nearly together.
            float phase = _beat - (w.Hind ? Mathf.Lerp(2.6f, 1.0f, s.Tilt.Length()) : 0);
            float lift = Mathf.Lerp(w.Hind ? 0.10f : 0.22f, w.Hind ? -0.07f : -0.04f, rest) + 0.40f * _stroke * MathF.Sin(phase) + w.Side * 0.12f * s.Lean * (1 - down);
            float sweep = Mathf.Lerp(w.Hind ? -0.26f : 0.20f, w.Hind ? -0.10f : 0.26f, rest);
            float twist = -0.35f * _stroke * MathF.Cos(phase) + 0.08f;
            w.Node.Basis = new Basis(Vector3.Up, w.Side * sweep) * new Basis(Vector3.Back, w.Side * lift) * new Basis(Vector3.Right, twist);
        }
    }

    private readonly record struct Wing(Node3D Node, int Side, bool Hind);

    /// <summary>
    /// One leg with three parts, like those of a real dragonfly. All hips sit close together behind the head. In flight the
    /// thigh points backwards and the shin forwards again below it. Standing, knees are high, the front feet stand before the
    /// head, the middle ones to the side, and the long hind legs reach back.
    /// </summary>
    private sealed class Leg(Leg.Pair pair, int side, int index, Node3D thigh, Node3D shin, Node3D foot)
    {
        /// <param name="Foot">Where the ankle stands, seen from the middle of the body.</param>
        /// <param name="Folded">Ankle in flight, from the hip.</param>
        public readonly record struct Pair(Vector3 Hip, Vector2 Foot, Vector3 Folded, Vector3 FoldedKnee, float Thigh, float Shin, float Sole, float Thickness);

        public static readonly Pair[] Pairs =
        [
            new(new Vector3(0.050f, -0.078f, -0.225f), new Vector2(0.185f, -0.440f), new Vector3(-0.012f, -0.062f, -0.030f), new Vector3(0.15f, -0.15f, 1), 0.175f, 0.180f, 0.050f, 0.0105f),
            new(new Vector3(0.064f, -0.086f, -0.180f), new Vector2(0.325f, -0.240f), new Vector3(-0.004f, -0.070f, -0.020f), new Vector3(0.20f, -0.20f, 1), 0.205f, 0.210f, 0.054f, 0.0110f),
            new(new Vector3(0.066f, -0.092f, -0.130f), new Vector2(0.300f, 0.135f), new Vector3(0.004f, -0.078f, -0.015f), new Vector3(0.22f, -0.22f, 1), 0.255f, 0.260f, 0.060f, 0.0115f),
        ];

        private const float Hang = 0.30f, Ankle = 0.012f; // lowest point of a hanging foot; ankle above the sole

        /// <summary>Standing place below the body, without its height.</summary>
        public Vector3 Foot { get; } = new(side * pair.Foot.X, 0, pair.Foot.Y);

        /// <param name="ground">Point on the ground at <see cref="Foot"/>, seen from the body but not tilted with it.</param>
        /// <param name="inverse">Into the frame of the body.</param>
        /// <param name="unfold">0 folded, 1 out.</param>
        /// <returns>Distance between foot and ground.</returns>
        public float Move(Vector3 ground, Vector3 up, Basis yaw, Basis inverse, float unfold)
        {
            // The front legs come out first.
            float t = Mathf.SmoothStep(0, 1, Math.Clamp(unfold * 1.3f - 0.15f * index, 0, 1));
            var hip = Mirror(pair.Hip);
            var below = ground + up * Ankle;
            below += up * Math.Max(0, -below.Dot(up) - Hang);
            var stand = inverse * below;
            var ankle = (hip + Mirror(pair.Folded)).Lerp(stand, t) + new Vector3(side * 0.05f, 0, 0) * MathF.Sin(t * Mathf.Pi);

            // The knee lies on a circle around the line from hip to ankle; the pole says on which side.
            var outwards = new Vector3(side * pair.Foot.X, 0, pair.Foot.Y - pair.Hip.Z).Normalized();
            var pole = Mirror(pair.FoldedKnee).Normalized().Lerp(inverse * up + outwards * 0.45f, t);
            var way = ankle - hip;
            float distance = Math.Clamp(way.Length(), Math.Abs(pair.Thigh - pair.Shin) + 0.002f, pair.Thigh + pair.Shin - 0.002f);
            way = way.Normalized();
            ankle = hip + way * distance;
            float along = (distance * distance + pair.Thigh * pair.Thigh - pair.Shin * pair.Shin) / (2 * distance);
            var aside = (pole - way * pole.Dot(way)).Normalized();
            var knee = hip + way * along + aside * MathF.Sqrt(Math.Max(0, pair.Thigh * pair.Thigh - along * along));

            // The foot lies flat on the ground, and hangs forwards in flight.
            var flat = yaw * outwards;
            flat = inverse * (flat - up * (flat.Dot(up) + 0.12f));
            var toes = new Vector3(0, -0.35f, -1).Normalized().Lerp(flat, t);
            Place(thigh, hip, knee);
            Place(shin, knee, ankle);
            Place(foot, ankle, ankle + toes);
            return ankle.DistanceTo(inverse * (ground + up * Ankle));
        }

        private Vector3 Mirror(Vector3 v) => new(side * v.X, v.Y, v.Z);

        private static void Place(Node3D part, Vector3 from, Vector3 to)
        {
            var way = (to - from).Normalized();
            part.Transform = new Transform3D(Basis.LookingAt(way, Math.Abs(way.Y) < 0.95f ? Vector3.Up : Vector3.Right), from);
        }
    }

    /// <summary>Meshes, the same for all dragonflies.</summary>
    private sealed class Parts
    {
        public static readonly Vector3 TailStart = new(0, 0.004f, 0.065f);
        public const float TailStep = 0.103f;
        public static readonly Vector3[] WingRoots = [new(0.060f, 0.090f, -0.160f), new(0.060f, 0.085f, -0.020f)];
        private static Parts? _shared;

        public static Parts Shared => _shared ??= new Parts();

        public readonly ArrayMesh Body = new(), Head = new(), Bulbs = new(), Dishes = new(), Glass = new(), Fin = new();
        public readonly ArrayMesh[] Tail = new ArrayMesh[7], Wings = new ArrayMesh[4], Thighs = new ArrayMesh[3], Shins = new ArrayMesh[3], Feet = new ArrayMesh[3];

        private readonly Material _white = new StandardMaterial3D
        {
            AlbedoColor = new Color("e9e9e2"), Roughness = 0.34f, ClearcoatEnabled = true, Clearcoat = 0.5f, ClearcoatRoughness = 0.12f,
        };
        private readonly Material _dark = new StandardMaterial3D { AlbedoColor = new Color("24262a"), Roughness = 0.65f };
        private readonly ShaderMaterial _wood = new() { Shader = GD.Load<Shader>("res://shaders/wood.gdshader") };
        private readonly ShaderMaterial _cells = new() { Shader = GD.Load<Shader>("res://shaders/wing.gdshader") };

        private Parts()
        {
            MakeBody();
            MakeHead();
            MakeTail();
            for (int i = 0; i < 4; i++) Wings[i] = MakeWing(i / 2 == 1, i % 2 == 1);
            for (int i = 0; i < 3; i++) MakeLeg(i);
        }

        private void MakeBody()
        {
            var center = new Vector3(0, 0, -0.10f);
            var radii = new Vector3(0.118f, 0.118f, 0.22f);
            float Radius(float z) => radii.X * MathF.Sqrt(Math.Max(0, 1 - MathF.Pow((z - center.Z) / radii.Z, 2)));
            new MeshMaker().Ellipsoid(center, radii, detail: 48)
                .Rod(new Vector3(0, 0, -0.27f), HeadPivot + new Vector3(0, 0, -0.03f), 0.050f, 0.046f, 20).AddTo(Body, _white);
            var wood = new MeshMaker();
            foreach (float z in (float[])[-0.205f, -0.01f])
                wood.Ring(new Transform3D(Basis.Identity, new Vector3(0, 0, z)), Vector2.One * (Radius(z) + 0.001f), 0.0095f, 48);
            wood.Tube(t => new Vector3(0, Radius(Mathf.Lerp(-0.205f, -0.01f, t)), Mathf.Lerp(-0.205f, -0.01f, t)), _ => 0.009f, Vector3.Right, 12);
            foreach (var root in WingRoots) wood.Ball(root, 0.020f).Ball(root * new Vector3(-1, 1, 1), 0.020f);
            wood.Ellipsoid(new Vector3(0, -0.066f, -0.178f), new Vector3(0.066f, 0.044f, 0.088f), detail: 24); // carries the legs
            wood.AddTo(Body, _wood);
        }

        private void MakeHead()
        {
            Vector3 O(float x, float y, float z) => new Vector3(x, y, z) - HeadPivot;
            new MeshMaker().Ellipsoid(O(0, 0.004f, -0.275f), new Vector3(0.070f, 0.066f, 0.064f), detail: 32).AddTo(Head, _white);
            MeshMaker white = new(), wood = new(), dark = new(), bulb = new(), dish = new(), glass = new();
            wood.Rod(O(-0.034f, -0.040f, -0.330f), O(0.034f, -0.040f, -0.330f), 0.011f, 0.011f);
            const float r = LampRadius;
            foreach (int side in (int[])[1, -1])
            {
                // The lamp looks along -z of its frame: outwards and slightly down.
                var at = new Transform3D(Basis.FromEuler(new Vector3(-0.08f, -side * 0.30f, 0)), O(side * LampPlace.X, LampPlace.Y, LampPlace.Z));
                MeshMaker Part(MeshMaker m, Vector3 center, Vector3 radii, float from, float to, bool inside = false) =>
                    m.Surface(32, 12, (u, v) =>
                    {
                        var (s, c) = MathF.SinCos(Mathf.Pi * Mathf.Lerp(from, to, v));
                        return at * (center + radii * new Vector3(s * MathF.Cos(u * Mathf.Tau), s * MathF.Sin(u * Mathf.Tau), -c));
                    }, _ => at * center, inside);
                Part(white, Vector3.Zero, new Vector3(r * 0.99f, r * 1.14f, r * 2.3f), 0.5f, 1);
                Part(dish, Vector3.Zero, new Vector3(r * 0.93f, r * 1.08f, r * 0.95f), 0.5f, 1, inside: true);
                wood.Ring(at, new Vector2(r * 0.99f, r * 1.15f), 0.0078f);
                Part(bulb, new Vector3(0, 0, r * 0.45f), Vector3.One * (r * 0.30f), 0, 1);
                bulb.Ring(at * new Transform3D(Basis.Identity, new Vector3(0, 0, r * 0.14f)), new Vector2(r * 0.77f, r * 0.91f), 0.0042f);
                dark.Rod(at * new Vector3(0, 0, r * 0.9f), at * new Vector3(0, 0, r * 0.6f), r * 0.2f, r * 0.17f);
                Part(glass, Vector3.Zero, new Vector3(r * 0.95f, r * 1.10f, r * 0.50f), 0, 0.5f);
            }
            white.AddTo(Head, _white);
            wood.AddTo(Head, _wood);
            dark.AddTo(Head, _dark);
            bulb.AddTo(Bulbs, _white);
            dish.AddTo(Dishes, _white);
            glass.AddTo(Glass, new StandardMaterial3D
            {
                AlbedoColor = new Color(0.9f, 1, 1, 0.10f), Transparency = BaseMaterial3D.TransparencyEnum.Alpha, Roughness = 0.03f, MetallicSpecular = 0.8f,
            });
        }

        private void MakeTail()
        {
            for (int i = 0; i < Tail.Length; i++)
            {
                float Radius(float t) => Mathf.Lerp(0.052f, 0.023f, MathF.Pow((i + t) / Tail.Length, 0.75f));
                Tail[i] = new ArrayMesh();
                // Overlaps with the next one, so that no gap opens when bending.
                new MeshMaker().Tube(t => new Vector3(0, 0, TailStep * t), t => Radius(t) * (1 + 0.07f * MathF.Sin(t * Mathf.Pi)), Vector3.Up, 8, 24)
                    .Ball(new Vector3(0, 0, TailStep), Radius(1) * 0.99f, 20).AddTo(Tail[i], _white);
                new MeshMaker().Ring(new Transform3D(Basis.Identity, Vector3.Zero), Vector2.One * (Radius(0) + 0.001f), 0.0068f, 24)
                    .Ball(Vector3.Zero, Radius(0) * 0.98f, 16).AddTo(Tail[i], _wood);
            }
            // Two fins shaped like leaves, one flat and one upright
            const float length = 0.21f;
            float Half(float t) => 0.066f * MathF.Pow(Math.Max(0, MathF.Sin(Mathf.Pi * MathF.Pow(Math.Clamp(t, 0, 1), 0.8f))), 0.8f);
            Vector3 Flat(float side, float t) => new(side * Half(t), 0.25f * Half(t) * Math.Abs(side), 0.01f + length * t);
            Vector3 Upright(float share, float t) => new(0, 1.55f * Half(t) * share, 0.01f + length * 0.85f * t + 0.45f * Half(t) * share);
            new MeshMaker().Surface(8, 20, (u, v) => Flat(u * 2 - 1, v)).Surface(6, 20, Upright).AddTo(Fin, _white);
            new MeshMaker().Tube(t => Flat(1, t), _ => 0.0048f, Vector3.Up, 24, 6).Tube(t => Flat(-1, t), _ => 0.0048f, Vector3.Up, 24, 6)
                .Tube(t => Upright(1, t), _ => 0.0048f, Vector3.Right, 24, 6)
                .Rod(Vector3.Zero, new Vector3(0, 0, 0.018f + length), 0.0095f, 0.0042f).AddTo(Fin, _wood);
        }

        private ArrayMesh MakeWing(bool hind, bool mirrored)
        {
            float half = hind ? 0.34f : 0.38f, chord = hind ? 0.125f : 0.095f;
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
            wood.AddTo(mesh, _wood);
            return mesh;
        }

        /// <summary>Each part starts at its joint and points along -z.</summary>
        private void MakeLeg(int i)
        {
            var p = Leg.Pairs[i];
            float w = p.Thickness;
            Vector3 Z(float z) => new(0, 0, -z);
            (Thighs[i], Shins[i], Feet[i]) = (new ArrayMesh(), new ArrayMesh(), new ArrayMesh());
            new MeshMaker().Tube(t => Z(p.Thigh * t), t => w * (0.85f + 0.45f * MathF.Sin(Mathf.Pi * MathF.Pow(t, 0.7f))), Vector3.Up, 10, 12).AddTo(Thighs[i], _white);
            new MeshMaker().Ball(Vector3.Zero, w * 1.5f).AddTo(Thighs[i], _wood);
            new MeshMaker().Ball(Vector3.Zero, w * 1.15f).Rod(Vector3.Zero, Z(p.Shin), w * 0.72f, w * 0.48f).AddTo(Shins[i], _wood);
            new MeshMaker().Ball(Vector3.Zero, w * 0.72f).Rod(Vector3.Zero, Z(p.Sole), w * 0.55f, w * 0.34f)
                .Ellipsoid(Z(p.Sole * 0.96f) + new Vector3(0, -w * 0.15f, 0), new Vector3(w * 0.85f, w * 0.42f, w * 1.1f), detail: 12).AddTo(Feet[i], _dark);
        }
    }
}
