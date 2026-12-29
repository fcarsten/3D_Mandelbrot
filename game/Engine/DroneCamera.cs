using Godot;
using Mandel.Engine;

namespace MandelbrotFlyer.Engine;

/// <summary>Camera behind the drone, or in its cockpit. The drone is always at x = z = 0.</summary>
public partial class DroneCamera : Camera3D
{
    private const float Distance = 5.5f, Above = 1.1f, Clearance = 0.5f;
    private Vector2 _roll;    // smoothed tilt
    private float _lag;       // the camera falls behind a little when the drone speeds up
    private float _reach = 1; // share of the usual distance
    private float _raise;     // extra height above land behind the drone

    /// <param name="heading">Direction of the view; newer than the one in the state.</param>
    /// <param name="surface">Drawn surface height at a position.</param>
    /// <param name="top">Height of the ceiling at a position.</param>
    public void Follow(in DroneState s, float heading, float pitch, bool cockpit, Func<float, float, float> surface, Func<float, float, float> top, double delta)
    {
        float dt = (float)Math.Min(delta, 0.05);
        var style = FlightStyle.All[s.Style];
        _roll = _roll.Lerp(new Vector2(s.Lean, s.Tilt.Y), 1 - MathF.Exp(-8 * dt));
        float along = new Vector3(s.Velocity.X, 0, s.Velocity.Z).Dot(Vector3.Forward.Rotated(Vector3.Up, heading));
        _lag = Mathf.Lerp(_lag, Math.Clamp(along / style.Speed, -1, 2), 1 - MathF.Exp(-4 * dt));
        var drone = new Vector3(0, s.Y, 0);

        // In the cockpit the horizon tilts, but less than the drone, which would be tiring.
        float roll = -_roll.X * style.MaxTilt * (cockpit ? 0.5f : 0.15f);
        var look = Basis.FromEuler(new Vector3(pitch - (cockpit ? _roll.Y * style.MaxTilt * 0.15f : 0), heading, roll));
        Vector3 at;
        if (cockpit)
        {
            at = drone + look * new Vector3(0, 0.05f, -0.4f);
            _raise = 0;
        }
        else
        {
            var boom = look * new Vector3(0, Above, Distance + _lag * 0.8f) * style.CameraDistance;
            // Between walls, the camera comes closer where it would be in the rock.
            float free = 1, clear = 1; // shares of the distance with room for the camera, and with a clear view of the drone
            if (!float.IsPositiveInfinity(top(0, 0)))
            {
                const int steps = 16;
                Span<float> tops = stackalloc float[steps + 1], floors = stackalloc float[steps + 1];
                float Room(float x, float z) => top(x, z) - surface(x, z);
                var beside = new Vector3(boom.Z, 0, -boom.X).Normalized() * 0.4f; // cliffs next to the camera count, too
                float before = Room(0, 0);
                int last = steps;
                for (int i = 1; i <= steps; i++)
                {
                    float x = boom.X * i / steps, z = boom.Z * i / steps, left = Room(x + beside.X, z + beside.Z), right = Room(x - beside.X, z - beside.Z);
                    (floors[i], tops[i]) = (surface(x, z), top(x, z));
                    float room = Math.Min(tops[i] - floors[i], Math.Min(left, right));
                    if (room < 1.2f)
                    {
                        free = Math.Max((i - 1 + Math.Clamp((before - 1.2f) / (before - room), 0, 1)) / steps, 0.05f);
                        last = i - 1;
                        break;
                    }
                    before = room;
                }
                for (int i = last; i > 0; i--)
                {
                    float end = Math.Min(Math.Max(drone.Y + boom.Y * i / steps, floors[i] + Clearance), tops[i] - 0.3f);
                    bool hidden = false;
                    for (int j = 1; j < i; j++) hidden |= Mathf.Lerp(drone.Y, end, (float)j / i) is var line && (line > tops[j] - 0.1f || line < floors[j] + 0.1f);
                    if (!hidden) break;
                    clear = Math.Max((i - 1f) / steps, 0.05f);
                }
            }
            clear = Math.Min(clear, free);
            _reach = Math.Min(free, Mathf.Lerp(_reach, clear, 1 - MathF.Exp((clear < _reach ? -15 : -3) * dt)));
            at = drone + boom * _reach;
            float missing = Math.Max(0, surface(at.X, at.Z) + Clearance - at.Y);
            _raise = missing > _raise ? missing : Mathf.Lerp(_raise, missing, 1 - MathF.Exp(-3 * dt));
            at.Y += _raise;
            // Raised by land behind the drone, look down so that the drone stays in the picture.
            look = Basis.FromEuler(new Vector3(pitch - MathF.Atan(_raise / (Distance * style.CameraDistance)), heading, roll));
        }
        float under = surface(at.X, at.Z), over = top(at.X, at.Z);
        if (!float.IsPositiveInfinity(over)) // steep walls must not reach into the picture from the side either
        {
            const float side = 0.25f;
            float around = Math.Max(Math.Max(surface(at.X - side, at.Z), surface(at.X + side, at.Z)), Math.Max(surface(at.X, at.Z - side), surface(at.X, at.Z + side)));
            under = Math.Max(under, Math.Min(around, over - 0.5f));
        }
        at.Y = Math.Max(Math.Min(at.Y, over - 0.3f), under + 0.2f);
        Transform = new Transform3D(look, at);
    }
}
