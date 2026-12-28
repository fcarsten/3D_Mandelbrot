using System.Numerics;
using Mandel.Core;

namespace Mandel.Engine;

/// <summary>
/// Flight model. Tilt accelerates, drag limits the speed. It has no state of its own and depends only on
/// its arguments, so it can run on any computer, or run again to correct a prediction.
/// </summary>
public static class Flight
{
    public const float Clearance = 0.6f, Ceiling = 150;
    private const float HardImpact = 4;

    /// <param name="range">Scales allowed by the rules of the game.</param>
    /// <param name="impact">Speed of a collision in this tick, otherwise 0.</param>
    public static DroneState Step(DroneState s, in PilotInput input, IGround ground, in Rules rules, ZoomRange range, out float impact)
    {
        const float dt = World.TickSeconds;
        var style = FlightStyle.All[input.Style];
        bool covered = ground.Covers(s.View);
        impact = 0;
        float turned = MathF.IEEERemainder(input.Heading - s.Heading, MathF.Tau) / dt; // radians per second, left is positive
        (s.Heading, s.Pitch, s.Style) = (input.Heading, input.Pitch, input.Style);

        // Tilt and speed
        var stick = new Vector2(input.Right, input.Forward);
        if (stick.Length() > 1) stick = Vector2.Normalize(stick);
        s.Tilt = Vector2.Lerp(s.Tilt, stick, Follow(style.TiltRate));
        float speed = style.Speed * (1 + s.Chosen / 30) * ((input.Buttons & Buttons.Boost) != 0 ? 2.5f : 1);
        var level = (s.Right * s.Tilt.X + s.Forward * s.Tilt.Y) * speed;
        // Grip turns the path along with the nose, without losing speed. A flick of the mouse cannot turn it faster
        // than the stick could.
        float carve = Math.Clamp(turned, -style.TurnSpeed, style.TurnSpeed) * style.Grip * dt;
        var path = Vector2.Transform(new Vector2(s.Velocity.X, s.Velocity.Z), Matrix3x2.CreateRotation(-carve));
        var flat = Vector2.Lerp(path, level, Follow(style.Drag));
        s.Velocity = new Vector3(flat.X, s.Velocity.Y + ((style.Hover > 0 ? 0 : input.Climb) * 0.7f * speed - s.Velocity.Y) * Follow(5), flat.Y);

        // Leans into turns, more with speed. Flying backwards, the same turn needs the opposite lean.
        // The whole speed counts, as a coasting drone drifts sideways in a turn; from half speed on the lean is full.
        float pace = flat.Length(), along = pace < 0.01f ? 0 : Math.Clamp(3 * Vector2.Dot(flat, s.Forward) / pace, -1, 1);
        float bank = -turned / style.TurnSpeed * along * Math.Min(1, 2 * pace / style.Speed);
        s.Bank += (Math.Clamp(bank, -1, 1) - s.Bank) * Follow(6);

        s.View = s.View.Move(s.Velocity.X * dt, s.Velocity.Z * dt);

        // Zoom, with a soft start and stop
        s.ZoomSpeed += (input.Zoom * style.ZoomSpeed - s.ZoomSpeed) * Follow(6);
        s.ZoomStop = ZoomStop.None;
        float growth = 0;
        if (Math.Abs(s.ZoomSpeed) > 0.005f)
        {
            bool inwards = s.ZoomSpeed > 0;
            var next = s.View.Zoom(Math.Exp(-s.ZoomSpeed * dt));
            bool deepest = inwards && next == s.View;
            next = next with { Width = inwards ? Math.Max(next.Width, Math.Min(range.Min, s.View.Width)) : Math.Min(next.Width, Math.Max(range.Max, s.View.Width)) };
            if (deepest) s.ZoomStop = ZoomStop.Deepest;
            else if (next == s.View && s.View.Width < Viewpoint.MaxWidth)
            {
                s.ZoomSpeed = 0;
                if (input.Zoom != 0) s.ZoomStop = ZoomStop.NotAllowed;
            }
            else if (inwards && covered && !ground.CoastInReach(s.View)) s.ZoomStop = ZoomStop.NothingFiner;
            else if (covered)
            {
                growth = style.Hover > 0 ? rules.Surface(ground.Height(next, 0, 0)) - rules.Surface(ground.Height(s.View, 0, 0))
                    : rules.Surface(ground.Land(next, 0, 0)) - rules.Surface(ground.Land(s.View, 0, 0));
                s.View = next;
            }
        }

        if (!covered) // nothing known about the ground yet
        {
            s.Chosen = Math.Clamp(s.Chosen + s.Velocity.Y * dt, Clearance, Ceiling);
            return s;
        }

        // Height
        var r = rules;
        var view = s.View;
        float Surface(float x, float z) => r.Surface(ground.Height(view, x, z));
        float Land(Vector2 at) => r.Surface(ground.Land(view, at.X, at.Y));
        if (style.Hover > 0)
        {
            const float rate = 10, foot = 0.8f;
            var next = flat / rate; // looking ahead makes up for the smoothing, on slopes in both directions
            float under = (2 * Surface(next.X, next.Y) + Surface(next.X - foot, next.Y) + Surface(next.X + foot, next.Y)
                + Surface(next.X, next.Y - foot) + Surface(next.X, next.Y + foot)) / 6;
            s.Y = float.IsNaN(s.Land) ? under + style.Hover : s.Y + growth;
            s.Y = Math.Max(s.Y + (under + style.Hover - s.Y) * Follow(rate), Surface(0, 0) + Clearance);
            (s.Chosen, s.Lift, s.Land) = (style.Hover, 0, s.Y - style.Hover);
            return s;
        }
        var ahead = flat * 0.4f; // where the drone will be in 0.4 seconds
        float land = (Land(Vector2.Zero) + Land(ahead)) / 2, floor = Surface(0, 0) + Clearance;
        if (float.IsNaN(s.Land)) (s.Land, s.Lift, s.Y) = (land, 0, land + s.Chosen);

        // Land that grows or shrinks with the zoom takes the drone along. But where a hill shrinks into the sea,
        // the drone must not sink with it into the mist.
        if (growth < 0 && !rules.Shape.Ridge)
        {
            float kept = Math.Min(s.Y, rules.Water + rules.SafeHeight) - (s.Y + growth);
            if (kept > 0)
            {
                (s.Chosen, s.Lift) = (s.Chosen + s.Lift + kept, 0);
                s.Y += kept;
            }
        }
        s.Land += growth;
        s.Land += (land - s.Land) * Follow(3);

        if (style.FollowsLand)
        {
            // The height is held above the general lie of the land, so that ground growing with the zoom
            // does not feel like sinking. Small bumps are ignored unless they come too close.
            s.Chosen = Math.Clamp(s.Chosen + s.Velocity.Y * dt, Clearance, Ceiling);
            float lowest = Math.Max(floor, Surface(ahead.X, ahead.Y) + Clearance);
            s.Lift += (Math.Max(0, lowest - s.Land - s.Chosen) - s.Lift) * Follow(4);
            s.Y = Math.Max(s.Land + s.Chosen + s.Lift, floor);
        }
        else
        {
            // Level flight, but land that grows with the zoom lifts the drone along.
            s.Y = Math.Min(s.Y + s.Velocity.Y * dt + growth, s.Land + Ceiling);
            if (s.Y < floor)
            {
                const float e = 0.5f;
                var normal = Vector3.Normalize(new Vector3(Surface(-e, 0) - Surface(e, 0), 2 * e, Surface(0, -e) - Surface(0, e)));
                float into = -Vector3.Dot(s.Velocity, normal);
                if (into > 0) s.Velocity += normal * into * 1.3f; // slides along, with a slight bounce
                if (into > HardImpact) impact = into;
                s.Y = floor;
            }
            // Keeps the height hold up to date, so that the style can change in flight.
            s.Chosen = Math.Clamp(s.Y - s.Land, Clearance, Ceiling);
            s.Lift = s.Y - s.Land - s.Chosen;
        }
        return s;
    }

    /// <summary>Share of the way to a target covered in one tick.</summary>
    private static float Follow(float rate) => 1 - MathF.Exp(-rate * World.TickSeconds);
}
