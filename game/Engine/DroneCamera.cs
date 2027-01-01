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
    private float _rest;      // 1: closer to a drone that stands
    private float _size = 1;  // of the craft

    /// <param name="heading">Direction of the view; newer than the one in the state.</param>
    /// <param name="eye">Eyes of the pilot, if the craft has a cockpit.</param>
    /// <param name="surface">Drawn surface height at a position.</param>
    /// <param name="top">Height of the ceiling at a position.</param>
    public void Follow(in DroneState s, float heading, float pitch, bool cockpit, Vector3? eye, Func<float, float, float> surface, Func<float, float, float> top, double delta)
    {
        float dt = (float)Math.Min(delta, 0.05);
        var style = FlightStyle.All[s.Style];
        _roll = _roll.Lerp(new Vector2(s.Lean, s.Tilt.Y), 1 - MathF.Exp(-8 * dt));
        float along = new Vector3(s.Velocity.X, 0, s.Velocity.Z).Dot(Vector3.Forward.Rotated(Vector3.Up, heading));
        _lag = Mathf.Lerp(_lag, Math.Clamp(along / style.Speed, -1, 2), 1 - MathF.Exp(-4 * dt));
        _rest = Mathf.Lerp(_rest, s.Phase == FlightPhase.Flying ? 0 : 1, 1 - MathF.Exp(-1.8f * dt));
        _size = Mathf.Lerp(_size, s.Craft.CameraDistance, 1 - MathF.Exp(-4 * dt));
        float usual = style.CameraDistance * _size;
        var drone = new Vector3(0, s.Y, 0);

        // In the cockpit the horizon tilts, but less than the drone, which would be tiring.
        float roll = -_roll.X * style.MaxTilt * (cockpit ? 0.5f : 0.15f);
        var look = Basis.FromEuler(new Vector3(pitch - (cockpit ? _roll.Y * style.MaxTilt * 0.15f : 0), heading, roll));
        Vector3 at;
        if (cockpit)
        {
            at = eye ?? drone + look * new Vector3(0, 0.05f, -0.4f);
            _raise = 0;
        }
        else
        {
            var boom = look * new Vector3(0, Above, Distance + _lag * 0.8f) * (usual * (1 - 0.42f * _rest));
            // In a tunnel, the camera comes closer where it would be in the rock.
            float free = 1, clear = 1; // shares of the distance with room for the camera, and with a clear view of the drone
            if (!float.IsPositiveInfinity(top(0, 0)))
            {
                const int steps = 16;
                Span<float> tops = stackalloc float[steps + 1];
                var beside = new Vector3(boom.Z, 0, -boom.X).Normalized() * 0.4f; // cliffs next to the camera count, too
                float before = tops[0] = top(0, 0);
                int last = steps;
                for (int i = 1; i <= steps; i++)
                {
                    float room = tops[i] = Math.Min(top(boom.X * i / steps, boom.Z * i / steps), Math.Min(
                        top(boom.X * i / steps + beside.X, boom.Z * i / steps + beside.Z), top(boom.X * i / steps - beside.X, boom.Z * i / steps - beside.Z)));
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
                    float end = Math.Min(drone.Y + boom.Y * i / steps, tops[i] - 0.3f);
                    bool hidden = false;
                    for (int j = 1; j < i; j++) hidden |= Mathf.Lerp(drone.Y, end, (float)j / i) > tops[j] - 0.1f;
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
            look = Basis.FromEuler(new Vector3(pitch - MathF.Atan(_raise / (Distance * usual)), heading, roll));
        }
        at.Y = Math.Max(Math.Min(at.Y, top(at.X, at.Z) - 0.3f), surface(at.X, at.Z) + 0.2f);
        Transform = new Transform3D(look, at);
    }
}
