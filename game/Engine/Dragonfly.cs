using Godot;
using Mandel.Engine;

namespace MandelbrotFlyer.Engine;

/// <summary>
/// A mechanical dragonfly of white ceramic, wood and wings of solar cells; see <see cref="DragonflyShape"/> for the small and the
/// large one. Everything that moves is calculated from the state of the drone. Front is -z. Design: docs/VEHICLES.md.
/// </summary>
public partial class Dragonfly : Node3D
{
    private static readonly Color Leaf = new("2f9a50");

    /// <summary>Colour of the tail, to tell players apart.</summary>
    public Color Accent { get; init; } = Leaf;

    /// <summary>Index into <see cref="Craft.All"/>.</summary>
    public byte CraftId { get; init; }

    /// <summary>Whether the camera is in the cockpit. Without one to look out of, the whole dragonfly disappears.</summary>
    public bool Inside { get; set; }

    /// <summary>Eyes of the pilot in the scene, if there is a cockpit.</summary>
    public Vector3? Eye { get; private set; }

    public bool HasCockpit => _shape.Cockpit != null;

    /// <summary>Where the pilot looks when sitting down, in radians.</summary>
    public float SeatPitch => _shape.Cockpit?.Pitch ?? 0;

    /// <summary>Only for the craft of the local player, whose instruments work.</summary>
    public CockpitFit? Fit { get; init; }

    /// <summary>Direction in which the light of sun or moon travels.</summary>
    public Vector3 Light { get; set; } = Vector3.Down;

    private readonly MeshInstance3D[] _wingShadows = new MeshInstance3D[4];
    private bool _shifted;
    private Node3D? _console, _stalk;

    private MeshInstance3D? _frames, _slimFrames;
    private Node3D? _stick;
    private Instruments? _instruments;
    private StandardMaterial3D? _panel;

    private DragonflyShape _shape = null!;
    private MeshInstance3D _bulbs = null!;
    private MeshInstance3D? _pilot;
    private OmniLight3D? _cabin;
    private readonly Node3D _craft = new(), _head = new();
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
    public Vector3 Lamp(int side) => _shape.Lamp * new Vector3(side, 1, 1) * _shape.Size;

    public override void _Ready()
    {
        AddChild(_craft);
        var parts = _shape = DragonflyShape.Of(CraftId);
        _craft.Scale = Vector3.One * parts.Size;
        _head.Position = parts.HeadPivot;
        _bulb = new StandardMaterial3D { AlbedoColor = Colors.White, EmissionEnabled = true, Emission = new Color("ffe7b8"), Roughness = 0.4f };
        _dish = new StandardMaterial3D { AlbedoColor = new Color("f0f0ea"), Metallic = 1, Roughness = 0.18f, EmissionEnabled = true, Emission = new Color("ffdca0") };
        Add(_craft, parts.Body);
        _craft.AddChild(_head);
        Add(_head, parts.Head);
        _bulbs = Add(_head, parts.Bulbs);
        _bulbs.MaterialOverride = _bulb;
        Add(_head, parts.Dishes).MaterialOverride = _dish;
        Add(_head, parts.Glass).CastShadow = GeometryInstance3D.ShadowCastingSetting.Off;
        if (parts.Cockpit is { } cockpit)
        {
            _pilot = Add(_head, parts.Pilot);
            _cabin = new OmniLight3D { Position = cockpit.Light, OmniRange = cockpit.Reach * parts.Size, LightColor = new Color("ffcf94"), Visible = false };
            _head.AddChild(_cabin);
            _frames = Add(_head, parts.Frames);
            _slimFrames = Add(_head, parts.SlimFrames);
            _slimFrames.CastShadow = GeometryInstance3D.ShadowCastingSetting.Off; // seen from so close, soft shadows show as a fine pattern
            _stick = Add(_head, parts.Stick);
            _stick.Position = cockpit.Stick;
            _console = Add(_head, parts.Console);
            _stalk = Add(_head, parts.Stalk);
            PlaceConsole(cockpit);
            var panel = Add(_console, parts.Panel);
            if (Fit != null)
            {
                AddChild(_instruments = new Instruments());
                // Like a lit screen: the same in sun and shade, but darker at night.
                panel.MaterialOverride = _panel = new StandardMaterial3D
                {
                    ShadingMode = BaseMaterial3D.ShadingModeEnum.Unshaded, AlbedoTexture = _instruments.GetTexture(), DisableFog = true,
                };
            }
        }

        Node3D before = _craft;
        for (int i = 0; i < parts.Tail.Length; i++)
        {
            var joint = new Node3D { Position = i == 0 ? parts.TailStart : new Vector3(0, 0, parts.TailStep) };
            before.AddChild(joint);
            Add(joint, parts.Tail[i]);
            _tail.Add(before = joint);
        }
        var fin = Add(before, parts.Fin);
        fin.Position = new Vector3(0, 0, parts.TailStep);
        fin.Scale = Vector3.One * parts.FinSize;
        fin.SetSurfaceOverrideMaterial(0, new StandardMaterial3D
        {
            AlbedoColor = Accent, Roughness = 0.35f, CullMode = BaseMaterial3D.CullModeEnum.Disabled, BacklightEnabled = true, Backlight = Accent * 0.5f,
        });

        for (int i = 0; i < 4; i++)
        {
            int side = i % 2 == 0 ? 1 : -1;
            var node = Add(_craft, parts.Wings[i]);
            node.Position = parts.WingRoots[i / 2] * new Vector3(side, 1, 1);
            _wings[i] = new Wing(node, side, i / 2 == 1);
            _wingShadows[i] = Add(_craft, parts.Wings[i]);
            _wingShadows[i].CastShadow = GeometryInstance3D.ShadowCastingSetting.ShadowsOnly;
            _wingShadows[i].Visible = false;
        }
        for (int i = 0; i < 6; i++)
        {
            int side = i % 2 == 0 ? 1 : -1, pair = i / 2;
            _legs[i] = new Leg(parts.Legs[pair], parts.Hang, parts.Ankle, side, pair, Add(_craft, parts.Thighs[pair]), Add(_craft, parts.Shins[pair]), Add(_craft, parts.Feet[pair]));
        }
    }

    private void PlaceConsole(DragonflyShape.Seat seat)
    {
        var at = Fit?.Panel(seat.Panel, _shape.Size) ?? seat.Panel;
        _console!.Transform = at;
        var top = at * new Vector3(0, 0, -0.03f);
        var way = seat.Foot - top;
        _stalk!.Transform = new Transform3D(Basis.LookingAt(way, Vector3.Forward) * Basis.FromScale(new Vector3(1, 1, way.Length())), top);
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
    /// <param name="clock">Time of day for the instruments.</param>
    public void Pose(in DroneState s, Func<float, float, float>? ground, float lamps, string clock, double delta)
    {
        float dt = (float)Math.Min(delta, 0.05);
        float Follow(float rate) => 1 - MathF.Exp(-rate * dt);
        _time += dt;
        bool still = s.Phase == FlightPhase.Landed;
        float down = Math.Clamp(s.Sunk / (s.Craft.Clearance - s.Craft.Stand), 0, 1); // 1 standing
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

        float tilt = FlightStyle.All[s.Style].MaxTilt * _shape.Tilt;
        var up = new Vector3(-s.Slope.X, 1, -s.Slope.Y).Normalized();
        var lean = up.DistanceSquaredTo(Vector3.Up) < 1e-8f ? Basis.Identity : new Basis(new Quaternion(Vector3.Up, up));
        // Standing, the head is a little lower than the tail.
        var basis = lean * Basis.FromEuler(new Vector3(-s.Tilt.Y * tilt - 0.10f * down, body, -s.Lean * tilt));
        _craft.Transform = new Transform3D(basis.Scaled(Vector3.One * _shape.Size), new Vector3(0, offset, 0));

        // The head turns towards what the pilot looks at, and stays level when the body tilts.
        var look = new Vector2(Math.Clamp(-Mathf.Wrap(s.Twist, -Mathf.Pi, Mathf.Pi), -_shape.HeadTurn, _shape.HeadTurn),
            _shape.HeadNod * Math.Clamp(s.Pitch * 0.6f, -0.5f, 0.35f) + 0.6f * s.Tilt.Y * tilt + 0.10f * down);
        _look = _look.Lerp(look, Follow(9));
        _head.Rotation = new Vector3(_look.Y, _look.X, 0);
        _bulb.EmissionEnergyMultiplier = 0.7f + 7 * lamps;
        _dish.EmissionEnergyMultiplier = 0.05f + 1.6f * lamps;
        if (_shape.Cockpit is { } cockpit)
        {
            Eye = Position + _craft.Transform * (_head.Transform * (cockpit.Eye + (Fit?.EyeShift ?? Vector3.Zero) / _shape.Size));
            _pilot!.Visible = _bulbs.Visible = _frames!.Visible = !Inside; // the position lamps would dazzle the pilot
            _slimFrames!.Visible = Inside;
            _cabin!.Visible = lamps > 0.001f;
            _cabin.LightEnergy = (Inside ? 0.15f : 0.7f) * lamps; // from inside, a bright frame would hide the night
            // From outside, the stick stays in the hand of the pilot.
            var held = s.Phase == FlightPhase.Landed ? Vector2.Zero : new Vector2(s.Tilt.Y, s.Lean) * (Inside ? 0.16f : 0.03f);
            _stick!.Rotation = new Vector3(-held.X, 0, -held.Y);
            if (Inside && _instruments != null)
            {
                PlaceConsole(cockpit);
                _panel!.AlbedoColor = Colors.White.Darkened(Mathf.Lerp(0.15f, 0.5f, lamps));
                _instruments.Show(s, s.Y - (ground?.Invoke(0, 0) ?? 0), new Vector2(-s.Tilt.Y, s.Lean) * tilt, clock, delta);
            }
        }

        // The tail bends against turns and lags behind when climbing. Resting, it points up.
        _bend = Mathf.Lerp(_bend, 0.030f - 0.055f * down + 0.05f * _rise + 0.02f * s.Tilt.Y, Follow(5));
        for (int i = 0; i < _tail.Count; i++)
        {
            float breath = 0.006f * (float)Math.Sin(_time * 1.4 - i * 0.5);
            _tail[i].Rotation = new Vector3(_bend + breath, -0.045f * _turn, 0);
        }

        MoveWings(s, down, still, speed, dt);
        ShiftWingShadows();

        // Legs: folded in flight, half out when slow and close to the ground.
        float below = ground?.Invoke(0, 0) ?? s.Y - s.Craft.Clearance + s.Sunk;
        bool near = FlightStyle.All[s.Style].Hover <= 0 && s.Y - below < s.Craft.Clearance + 1.6f && speed < 5 && s.Tilt.Length() < 0.5f;
        float goal = s.Phase != FlightPhase.Flying || down > 0.5f ? 1 : near ? 0.6f : 0;
        _unfold = Mathf.MoveToward(_unfold, goal, dt * (goal > _unfold ? 1.9f : 1.3f));
        var inverse = basis.Transposed();
        var yaw = lean * new Basis(Vector3.Up, body);
        FootGap = 0;
        foreach (var leg in _legs)
        {
            var at = yaw * leg.Foot;
            float land = ground != null ? ground(at.X * _shape.Size, at.Z * _shape.Size) : below + (s.Slope.X * at.X + s.Slope.Y * at.Z) * _shape.Size;
            at.Y = (land - s.Y - offset) / _shape.Size;
            float gap = leg.Move(at, up, yaw, inverse, _unfold);
            if (still) FootGap = Math.Max(FootGap, gap * _shape.Size);
        }
    }

    /// <summary>
    /// Shadows of the beating wings would flicker on the whole cockpit. Seen from inside, copies of the wings cast them instead, which are
    /// moved along the light until they are past the craft: the shadow on the ground stays the same, and none falls on the craft.
    /// </summary>
    private void ShiftWingShadows()
    {
        const float past = 3.5f;
        bool shift = Inside && _stroke > 0.05f;
        for (int i = 0; i < _wings.Length; i++)
        {
            if (shift != _shifted)
            {
                _wings[i].Node.CastShadow = shift ? GeometryInstance3D.ShadowCastingSetting.Off : GeometryInstance3D.ShadowCastingSetting.On;
                _wingShadows[i].Visible = shift;
            }
            if (!shift) continue;
            var at = _wings[i].Node.GlobalTransform;
            _wingShadows[i].GlobalTransform = at with { Origin = at.Origin + Light * past };
        }
        _shifted = shift;
    }

    private void MoveWings(in DroneState s, float down, bool still, float speed, float dt)
    {
        // Strong strokes when hovering, climbing and speeding up; weak ones when gliding.
        float effort = Math.Clamp(0.6f + 0.5f * s.Tilt.Length() + 0.5f * Math.Max(0, _rise) - 0.35f * Math.Min(1, speed / 20), 0.25f, 1.2f);
        float goal = still ? 0 : effort;
        _stroke = Mathf.Lerp(_stroke, goal, 1 - MathF.Exp(-(still ? 3.5f : 7) * dt));
        _beat = (_beat + dt * Mathf.Tau * _shape.Beat * Mathf.Lerp(7, 13, Math.Min(1, _stroke))) % Mathf.Tau;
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

    private readonly record struct Wing(MeshInstance3D Node, int Side, bool Hind);

    /// <summary>
    /// One leg with three parts, like those of a real dragonfly. All hips sit close together behind the head. In flight the
    /// thigh points backwards and the shin forwards again below it. Standing, knees are high, the front feet stand before the
    /// head, the middle ones to the side, and the long hind legs reach back.
    /// </summary>
    private sealed class Leg(DragonflyShape.LegPair pair, float hang, float sole, int side, int index, Node3D thigh, Node3D shin, Node3D foot)
    {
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
            var below = ground + up * sole;
            below += up * Math.Max(0, -below.Dot(up) - hang);
            var stand = inverse * below;
            var ankle = (hip + Mirror(pair.Folded)).Lerp(stand, t) + new Vector3(side * 0.28f * pair.Thigh, 0, 0) * MathF.Sin(t * Mathf.Pi);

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
            return ankle.DistanceTo(inverse * (ground + up * sole));
        }

        private Vector3 Mirror(Vector3 v) => new(side * v.X, v.Y, v.Z);

        private static void Place(Node3D part, Vector3 from, Vector3 to)
        {
            var way = (to - from).Normalized();
            part.Transform = new Transform3D(Basis.LookingAt(way, Math.Abs(way.Y) < 0.95f ? Vector3.Up : Vector3.Right), from);
        }
    }
}
