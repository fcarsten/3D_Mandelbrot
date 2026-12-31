using System.Numerics;
using Godot;
using Mandel.Core;
using Mandel.Engine;
using Vector3 = Godot.Vector3;

namespace MandelbrotFlyer.Engine;

/// <summary>
/// Light in tunnels and canyons: a headlight on the local drone, and lamps below the ceiling. The lamps stand at fixed places in
/// the plane, on lattices of every size; while zooming, a lattice fades in when it is dense and out when it is sparse.
/// </summary>
public partial class CaveLights : Node3D
{
    private const int Bits = Places.Bits;
    private const float Densest = 20, Reach = 95, Full = 12;
    private static readonly Color[] Colors = [new("ffb469"), new("ffd9a0"), new("6fd0ff"), new("b79bff")];

    private readonly SpotLight3D _headlight = new() { SpotRange = 75, SpotAngle = 42, LightEnergy = 5, LightColor = new Color("fff3dd"), SpotAttenuation = 0.8f };
    private readonly OmniLight3D _around = new() { OmniRange = 16, LightEnergy = 0.9f, LightColor = new Color("fff3dd") };
    private readonly List<(OmniLight3D Light, MeshInstance3D Bulb, StandardMaterial3D Glass)> _lamps = [];
    private sealed class Spot
    {
        public float Floor, Top, Shown;
        public double Unit;
        public long Measured, Seen;
    }

    private const int MeasuredPerFrame = 5;
    private readonly Dictionary<(BigInteger X, BigInteger Y, int K), Spot> _spots = [];
    private readonly List<(Spot Spot, float X, float Z)> _near = [];
    private long _frame;
    private readonly List<(Vector3 At, float Strength, Color Color)> _wanted = [];

    public override void _Ready()
    {
        AddChild(_headlight);
        AddChild(_around);
        var mesh = new SphereMesh { Radius = 0.3f, Height = 0.6f, RadialSegments = 12, Rings = 6 };
        for (int i = 0; i < 28; i++)
        {
            var glass = new StandardMaterial3D { ShadingMode = BaseMaterial3D.ShadingModeEnum.Unshaded };
            var bulb = new MeshInstance3D { Mesh = mesh, MaterialOverride = glass, CastShadow = GeometryInstance3D.ShadowCastingSetting.Off };
            var light = new OmniLight3D { OmniRange = 28 };
            AddChild(bulb);
            AddChild(light);
            _lamps.Add((light, bulb, glass));
        }
    }

    /// <param name="space">Heights of floor and ceiling at a position in the scene.</param>
    /// <param name="trueToScale">Heights grow with the zoom, so lamps far below the ceiling hang on long ropes.</param>
    /// <param name="ghost">The drone may be inside the rock, where its own lights must stay on.</param>
    public void Show(in DroneState s, float heading, float pitch, Func<float, float, (float Floor, float Top)> space, bool ghost, bool trueToScale)
    {
        float y = s.Y;
        float Room(float x, float z) => space(x, z) is var at ? Math.Min(at.Top - y, y - at.Floor) : 0; // above and below the drone
        _headlight.Transform = new Transform3D(Basis.FromEuler(new Vector3(pitch * 0.5f, heading, 0)), new Vector3(0, s.Y, 0));
        _around.Position = new Vector3(0, ghost ? s.Y + 0.5f : Math.Min(s.Y + 0.5f, space(0, 0).Top - 1), 0);
        // Dimmed in front of a wall, which would be blinding otherwise.
        float free = ghost ? Full : 0, before = Room(0, 0);
        while (free < Full)
        {
            float room = Room(-MathF.Sin(heading) * (free + 1), -MathF.Cos(heading) * (free + 1));
            if (room <= 0)
            {
                free += Math.Clamp(before / (before - room), 0, 1);
                break;
            }
            before = room;
            free++;
        }
        float dim = Math.Min(free / Full, 1);
        _headlight.LightEnergy = 5 * Math.Max(dim * dim, 0.02f);

        _wanted.Clear();
        _near.Clear();
        _frame++;
        double unit = s.View.Unit;
        int first = (int)Math.Ceiling(Math.Log2(Densest * unit));
        for (int k = first; k < first + 2; k++)
        {
            float size = (float)(Math.ScaleB(1, k) / unit); // Densest to 4 times that
            float fade = Mathf.SmoothStep(Densest, Densest * 1.4f, size) * (1 - Mathf.SmoothStep(Densest * 3, Densest * 4, size));
            if (fade < 0.02f) continue;
            var (x, z) = (Lattice.Floor(s.View.Point.Re, Bits, k), Lattice.Floor(s.View.Point.Im, Bits, k));
            int n = (int)(Reach / size) + 1;
            for (int j = -n; j <= n; j++)
            {
                for (int i = -n; i <= n; i++)
                {
                    uint h = Hash(x + i, z + j, k);
                    var o = Lattice.OffsetFrom(x + i, z + j, k, s.View.Point) / unit + new Complex((h & 255) / 256.0, (h >> 8 & 255) / 256.0) * size;
                    float distance = (float)o.Magnitude;
                    if (distance > Reach) continue;
                    if (!_spots.TryGetValue((x + i, z + j, k), out var spot)) _spots[(x + i, z + j, k)] = spot = new Spot();
                    spot.Seen = _frame;
                    _near.Add((spot, (float)o.Real, (float)o.Imaginary));
                    if (spot.Measured == 0) continue;
                    spot.Shown = Math.Min(spot.Shown + 0.02f, 1);
                    float grown = trueToScale ? (float)(spot.Unit / unit) : 1; // since it was measured
                    float room = (spot.Top - spot.Floor) * grown, top = Math.Min(spot.Top * grown, spot.Floor * grown + (trueToScale ? 9 : float.PositiveInfinity));
                    float strength = fade * spot.Shown * Mathf.SmoothStep(2, 4, room) * (1 - Mathf.SmoothStep(Reach * 0.75f, Reach, distance));
                    if (strength > 0.02f) _wanted.Add((new Vector3((float)o.Real, top - 0.5f, (float)o.Imaginary), strength, Colors[(h >> 16) % Colors.Length]));
                }
            }
        }
        // Measuring the ceiling takes time at a new place, so only a few are done at once, those measured longest ago first.
        foreach (var (spot, sx, sz) in _near.OrderBy(n => n.Spot.Measured).Take(MeasuredPerFrame))
        {
            var (floor, top) = space(sx, sz);
            (spot.Floor, spot.Top, spot.Unit, spot.Measured) = (floor, top, unit, _frame);
        }
        if (_spots.Count > 500)
            foreach (var key in _spots.Where(p => p.Value.Seen < _frame).Select(p => p.Key).ToList()) _spots.Remove(key);

        if (_wanted.Count > _lamps.Count) _wanted.Sort((a, b) => a.At.LengthSquared().CompareTo(b.At.LengthSquared()));
        for (int i = 0; i < _lamps.Count; i++)
        {
            var (light, bulb, glass) = _lamps[i];
            light.Visible = bulb.Visible = i < _wanted.Count;
            if (!light.Visible) continue;
            var (at, strength, color) = _wanted[i];
            light.Position = at + new Vector3(0, -0.6f, 0);
            light.LightEnergy = 2.2f * strength;
            light.LightColor = glass.AlbedoColor = color;
            bulb.Position = at;
            bulb.Scale = Vector3.One * strength;
        }
    }

    private static uint Hash(BigInteger x, BigInteger y, int k)
    {
        uint h = 2166136261;
        foreach (uint v in (ReadOnlySpan<uint>)[(uint)(x & uint.MaxValue), (uint)(y & uint.MaxValue), (uint)k]) h = (h ^ v) * 16777619;
        h = (h ^ h >> 15) * 2246822519;
        h = (h ^ h >> 13) * 3266489917;
        return h ^ h >> 16;
    }
}
