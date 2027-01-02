using System.Numerics;
using Mandel.Core;

namespace Mandel.Engine;

/// <summary>
/// Flight model. Tilt accelerates, drag limits the speed. It has no state of its own and depends only on
/// its arguments, so it can run on any computer, or run again to correct a prediction.
/// </summary>
public static partial class Flight
{
    public const float Ceiling = 150;
    private const float HardImpact = 4;

    /// <param name="range">Scales allowed by the rules of the game.</param>
    /// <param name="impact">Speed of a collision in this tick, otherwise 0.</param>
    /// <param name="wind">Carries the drone along, in units per second.</param>
    public static DroneState Step(DroneState s, in PilotInput input, IGround ground, in Rules rules, ZoomRange range, out float impact, Vector3 wind = default)
    {
        const float dt = World.TickSeconds;
        var style = FlightStyle.All[input.Style];
        var craft = Craft.All[input.CraftId];
        var start = s.View;
        bool covered = ground.Covers(s.View);
        impact = 0;
        float turned = MathF.IEEERemainder(input.Heading - s.Heading, MathF.Tau) / dt; // radians per second, left is positive
        (s.Heading, s.Pitch, s.Style) = (input.Heading, input.Pitch, input.Style);

        // The body of a standing drone stays as it is when the pilot looks around, and follows after taking off.
        if (s.Phase == FlightPhase.Landed) s.Twist = MathF.IEEERemainder(s.Twist - turned * dt, MathF.Tau);
        else s.Twist -= s.Twist * Follow(3);

        // Tilt and speed
        var stick = new Vector2(input.Right, input.Forward);
        if (stick.Length() > 1) stick = Vector2.Normalize(stick);
        if (s.Phase != FlightPhase.Flying && WantsOff(input, stick, style)) s.Phase = FlightPhase.Flying;
        bool settling = s.Phase != FlightPhase.Flying;
        if (settling) stick = Vector2.Zero;
        s.Tilt = Vector2.Lerp(s.Tilt, stick, Follow(style.TiltRate * craft.Agility));
        float speed = style.Speed * (1 + s.Chosen / 30) * ((input.Buttons & Buttons.Boost) != 0 ? 2.5f : 1);
        var level = (s.Right * s.Tilt.X + s.Forward * s.Tilt.Y) * speed;
        if (settling) wind = Vector3.Zero;
        level += new Vector2(wind.X, wind.Z);
        // Grip turns the path along with the nose, without losing speed. A flick of the mouse cannot turn it faster
        // than the stick could.
        float carve = Math.Clamp(turned, -style.TurnSpeed, style.TurnSpeed) * style.Grip * dt;
        var path = Vector2.Transform(new Vector2(s.Velocity.X, s.Velocity.Z), Matrix3x2.CreateRotation(-carve));
        var flat = Vector2.Lerp(path, level, Follow(settling ? 8 : style.Drag * craft.Agility));
        if (s.Phase == FlightPhase.Landed) flat = Vector2.Zero;
        s.Velocity = new Vector3(flat.X, s.Velocity.Y + ((style.Hover > 0 ? 0 : input.Climb * 0.7f * speed + wind.Y) - s.Velocity.Y) * Follow(5), flat.Y);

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
            else if (inwards && covered && s.View.Width <= range.Open && !ground.CoastInReach(s.View)) s.ZoomStop = ZoomStop.NothingFiner;
            else if (covered)
            {
                growth = style.Hover > 0 ? rules.Surface(ground.Height(next, 0, 0)) - rules.Surface(ground.Height(s.View, 0, 0))
                    : rules.Surface(ground.Land(next, 0, 0)) - rules.Surface(ground.Land(s.View, 0, 0));
                s.View = next;
            }
        }

        if (!covered) // nothing known about the ground yet
        {
            if (!settling) s.Chosen = Math.Clamp(s.Chosen + s.Velocity.Y * dt, craft.Clearance, Ceiling);
            s.CraftId = input.CraftId;
            return s;
        }

        if (input.CraftId != s.CraftId) Change(ref s, craft, rules.Surface(ground.Height(s.View, 0, 0)));

        bool ghost = rules.Cave > 0 && (input.Buttons & Buttons.Ghost) != 0;
        if (rules.Cave > 0 && !ghost)
        {
            KeepInTunnel(ref s, start, style, craft, ground, ref impact);
            flat = new Vector2(s.Velocity.X, s.Velocity.Z);
        }

        // Standing or about to, or just taken off and still lower than usual
        s.LandingStop = LandingStop.None;
        if (settling && Settle(ref s, growth, craft, ground, rules)) return s;
        s.Sunk = Math.Max(0, s.Sunk - Rise * dt);
        s.Slope -= s.Slope * Follow(4);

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
            s.Y = Math.Max(s.Y + (under + style.Hover - s.Y) * Follow(rate), Surface(0, 0) + craft.Clearance);
            (s.Chosen, s.Lift, s.Land) = (style.Hover, 0, s.Y - style.Hover);
            return s;
        }
        var ahead = flat * 0.4f; // where the drone will be in 0.4 seconds
        float land = (Land(Vector2.Zero) + Land(ahead)) / 2, floor = Surface(0, 0) + craft.Clearance - s.Sunk;
        float Top(Vector2 at) => ghost ? float.PositiveInfinity : r.Top(ground.Height(view, at.X, at.Y)) - craft.Clearance;
        float top = Top(Vector2.Zero), topAhead = Top(ahead);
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
            s.Chosen = Math.Clamp(s.Chosen + s.Velocity.Y * dt, craft.Clearance, r.Cave > 0 && !ghost ? r.Cave : Ceiling);
            float lowest = Math.Max(floor, Surface(ahead.X, ahead.Y) + craft.Clearance);
            float change = Math.Max(0, lowest - s.Land - s.Chosen) + Math.Min(0, Math.Min(top, topAhead) - s.Land - s.Chosen);
            s.Lift += (change - s.Lift) * Follow(4);
            s.Y = Math.Max(Math.Min(s.Land + s.Chosen + s.Lift, top), floor);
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
                // Someone who wants to land must not slide down a gentle slope.
                bool landing = input.Climb < -0.5f && !WantsOff(input, stick, style) && normal.Y > GentleNormal;
                if (landing) s.Velocity.Y = Math.Max(s.Velocity.Y, 0);
                else if (into > 0) s.Velocity += normal * into * 1.3f; // slides along, with a slight bounce
                if (into > HardImpact) impact = into;
                s.Y = floor;
            }
            else if (s.Y > top)
            {
                s.Velocity.Y = Math.Min(s.Velocity.Y, 0);
                s.Y = top;
            }
            // Keeps the height hold up to date, so that the style can change in flight.
            s.Chosen = Math.Clamp(s.Y - s.Land, craft.Clearance, Ceiling);
            s.Lift = s.Y - s.Land - s.Chosen;
        }
        TryLanding(ref s, input, stick, style, craft, ground, rules);
        return s;
    }

    /// <summary>A larger craft needs more room below it, and rises to it instead of leaping up.</summary>
    private static void Change(ref DroneState s, Craft craft, float surface)
    {
        s.CraftId = (byte)Array.IndexOf(Craft.All, craft);
        if (float.IsNaN(s.Land)) return;
        if (s.Chosen < craft.Clearance) (s.Chosen, s.Lift) = (craft.Clearance, s.Lift + s.Chosen - craft.Clearance);
        s.Sunk = Math.Clamp(surface + craft.Clearance - s.Y, 0, craft.Clearance);
    }

    /// <summary>
    /// Where the ceiling comes too low, moves the drone back towards the middle of the tunnel. This also carries it along
    /// with the tunnel when zooming in would leave it inside the rock.
    /// </summary>
    private static void KeepInTunnel(ref DroneState s, Viewpoint start, FlightStyle style, Craft craft, IGround ground, ref float impact)
    {
        bool jumped = float.IsNaN(s.Land); // may have ended far inside the rock
        bool buried = !jumped && ground.Height(start, 0, 0) < craft.Headroom - 1; // walls were off until now
        var wall = Vector2.Zero;
        for (int i = 0; i < (jumped ? 300 : 8); i++)
        {
            float missing = craft.Headroom - ground.Height(s.View, 0, 0);
            if (missing <= 0) break;
            const float e = 0.5f;
            var up = new Vector2(ground.Height(s.View, e, 0) - ground.Height(s.View, -e, 0),
                ground.Height(s.View, 0, e) - ground.Height(s.View, 0, -e)) / (2 * e);
            float steep = up.Length();
            if (!(steep > 1e-4f)) break;
            wall = up / steep;
            var step = wall * Math.Min(missing / steep + 0.01f, jumped ? 5 : 2);
            s.View = s.View.Move(step.X, step.Y);
        }
        // The rock inside the set ends in cliffs, which have no slope to follow.
        if (ground.Height(s.View, 0, 0) < craft.Headroom - 0.1f && Nearest(s.View, craft, ground, jumped || buried ? 300 : Math.Abs(s.ZoomSpeed) > 0.005f ? 12 : 3) is { } room)
        {
            wall = Vector2.Normalize(room);
            s.View = s.View.Move(room.X, room.Y);
        }
        if (Beside(s.View, craft, ground) is { } side)
        {
            var aside = s.View.Move(side.X, side.Y);
            if (ground.Height(aside, 0, 0) >= craft.Headroom - 0.3f) (s.View, wall) = (aside, Vector2.Normalize(side));
        }
        if (wall == Vector2.Zero) return;
        if (!jumped && ground.Height(s.View, 0, 0) < craft.Headroom - 0.3f) // no way out, so rather not move at all
        {
            (s.View, s.Velocity, s.ZoomSpeed) = (start, Vector3.Zero, 0);
            return;
        }
        float into = -(s.Velocity.X * wall.X + s.Velocity.Z * wall.Y);
        if (into <= 0) return;
        float push = into * (style.FollowsLand ? 1 : 1.3f); // slides along, in sport with a slight bounce
        s.Velocity += new Vector3(wall.X * push, 0, wall.Y * push);
        if (into > HardImpact && !jumped && !buried) impact = into;
    }

    /// <summary>Way to the nearest place with headroom.</summary>
    private static Vector2? Nearest(Viewpoint view, Craft craft, IGround ground, float limit)
    {
        for (float distance = 0.2f; distance < limit; distance *= 1.4f)
        {
            var best = Vector2.Zero;
            float highest = craft.Headroom;
            for (int i = 0; i < 16; i++)
            {
                var at = Around(i, 16) * distance;
                float height = ground.Height(view, at.X, at.Y);
                if (height > highest) (highest, best) = (height, at);
            }
            if (highest > craft.Headroom) return best;
        }
        return null;
    }

    /// <summary>Way that keeps the body of the drone out of the walls around it, if one is too near.</summary>
    private static Vector2? Beside(Viewpoint view, Craft craft, IGround ground)
    {
        const float low = 1;
        var sum = Vector2.Zero;
        float most = 0;
        for (int i = 0; i < 12; i++)
        {
            var way = Around(i, 12);
            if (ground.Height(view, way.X * craft.Body, way.Y * craft.Body) >= low) continue;
            float near = 0, far = craft.Body;
            for (int j = 0; j < 5; j++)
            {
                float middle = (near + far) / 2;
                if (ground.Height(view, way.X * middle, way.Y * middle) < low) far = middle;
                else near = middle;
            }
            sum -= way * (craft.Body - far);
            most = Math.Max(most, craft.Body - far);
        }
        float length = sum.Length();
        return length > 0.01f && most > 0.01f ? sum / length * most : null; // null also between two walls
    }

    private static Vector2 Around(int i, int count) => new(MathF.Cos(MathF.Tau * i / count), MathF.Sin(MathF.Tau * i / count));

    /// <summary>Share of the way to a target covered in one tick.</summary>
    private static float Follow(float rate) => 1 - MathF.Exp(-rate * World.TickSeconds);
}
