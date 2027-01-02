using System.Numerics;
using Mandel.Core;

namespace Mandel.Engine;

public enum FlightPhase : byte { Flying, Landing, Landed }

/// <summary>Why a pilot who wants to land cannot.</summary>
public enum LandingStop : byte { None, Water, TooSteep }

/// <summary>
/// Landing, as a part of <see cref="Flight"/>. Keeping "down" pressed at the lowest height lands; climbing or flying off
/// takes off again. Standing, the pilot only looks around: the body keeps its direction, see <see cref="DroneState.Twist"/>.
/// </summary>
public static partial class Flight
{
    private const float SteepestLanding = 0.7f, SteepestStand = 1; // slopes, as height per distance
    private const float GentleNormal = 0.82f; // upward part of the normal at the steepest landing
    private const float SlowEnough = 3, TakeOffStick = 0.25f, Rise = 0.9f;

    /// <summary>Ground below the feet: middle, slope, height to stand on, and whether any of it is water.</summary>
    private readonly record struct Spot(float Middle, Vector2 Slope, float Support, bool Water)
    {
        public static Spot At(Viewpoint view, Craft craft, IGround ground, in Rules rules)
        {
            var r = rules;
            float lowest = float.PositiveInfinity;
            float Height(float x, float z)
            {
                float h = ground.Height(view, x, z);
                lowest = Math.Min(lowest, h);
                return r.Surface(h);
            }
            float middle = Height(0, 0), right = Height(craft.Reach, 0), left = Height(-craft.Reach, 0), back = Height(0, craft.Reach), front = Height(0, -craft.Reach);
            return new Spot(middle, new Vector2(right - left, back - front) / (2 * craft.Reach), Math.Max(middle, (right + left + back + front) / 4),
                r.Cave <= 0 && !r.Shape.Ridge && lowest < r.Water + 0.02f);
        }

        public LandingStop Problem(float steepest) =>
            Water ? LandingStop.Water : Slope.Length() > steepest ? LandingStop.TooSteep : LandingStop.None;
    }

    /// <summary>Whether a craft can land at a place without trouble.</summary>
    public static bool CanLand(Viewpoint view, Craft craft, IGround ground, in Rules rules) => Spot.At(view, craft, ground, rules).Problem(0.5f * SteepestLanding) == LandingStop.None;

    private static bool WantsOff(in PilotInput input, Vector2 stick, FlightStyle style) =>
        input.Climb > 0.1f || stick.Length() > TakeOffStick || style.Hover > 0;

    /// <summary>Starts a landing if the pilot presses down at the lowest height, and the ground allows it.</summary>
    private static void TryLanding(ref DroneState s, in PilotInput input, Vector2 stick, FlightStyle style, Craft craft, IGround ground, in Rules rules)
    {
        if (s.Phase != FlightPhase.Flying || input.Climb > -0.5f || WantsOff(input, stick, style) || float.IsNaN(s.Land)) return;
        if (new Vector2(s.Velocity.X, s.Velocity.Z).Length() > SlowEnough) return;
        var spot = Spot.At(s.View, craft, ground, rules);
        // The height hold may keep the drone a little higher over uneven ground.
        bool lowest = style.FollowsLand ? s.Chosen < craft.Clearance + 0.01f : s.Y < spot.Middle + craft.Clearance + 0.05f;
        if (!lowest) return;
        s.LandingStop = spot.Problem(SteepestLanding);
        if (s.LandingStop == LandingStop.None) s.Phase = FlightPhase.Landing;
    }

    /// <summary>One tick of landing or standing. Returns false if the drone has to fly after all.</summary>
    /// <param name="growth">How much the land rose in this tick because of the zoom.</param>
    private static bool Settle(ref DroneState s, float growth, Craft craft, IGround ground, in Rules rules)
    {
        const float dt = World.TickSeconds;
        var spot = Spot.At(s.View, craft, ground, rules);
        s.LandingStop = spot.Problem(SteepestStand);
        if (s.LandingStop != LandingStop.None) // the ground may change by zooming, or drifting during the descent
        {
            s.Phase = FlightPhase.Flying;
            return false;
        }
        float target = spot.Support + craft.Stand;
        if (float.IsNaN(s.Land)) // starts standing
            (s.Land, s.Y, s.Slope) = (rules.Surface(ground.Land(s.View, 0, 0)), target - growth, spot.Slope);
        float before = s.Y, gap = s.Y + growth - target;
        gap = s.Phase == FlightPhase.Landed || gap < 0 ? gap * (1 - Follow(12)) : Math.Max(0, gap - Math.Clamp(4 * gap, 0.15f, 1.5f) * dt);
        if (s.Phase == FlightPhase.Landing && Math.Abs(gap) < 0.004f) s.Phase = FlightPhase.Landed;
        s.Y = target + gap;
        s.Velocity.Y = s.Phase == FlightPhase.Landed ? 0 : (s.Y - before - growth) / dt;
        s.Slope += (spot.Slope - s.Slope) * Follow(gap < 0.35f ? 7 : 1);
        s.Sunk = Math.Clamp(craft.Clearance - (s.Y - spot.Middle), 0, craft.Clearance);
        // Ready to take off at any time.
        (s.Chosen, s.Lift) = (craft.Clearance, s.Y - s.Land - craft.Clearance);
        return true;
    }
}
