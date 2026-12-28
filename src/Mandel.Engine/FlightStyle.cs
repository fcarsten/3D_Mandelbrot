namespace Mandel.Engine;

/// <summary>Handling of the drone. All speeds are in units per second.</summary>
/// <param name="Speed">Top speed near the ground; higher up it grows with the height.</param>
/// <param name="Drag">How quickly speed follows the tilt. Low values coast.</param>
/// <param name="TiltRate">How quickly the drone tilts.</param>
/// <param name="MaxTilt">In radians, for display.</param>
/// <param name="FollowsLand">
/// True: holds the height above the land and climbs over obstacles by itself. False: flies level, and
/// hits what is in the way.
/// </param>
/// <param name="TurnSpeed">Radians per second at full stick.</param>
/// <param name="Grip">
/// Share of a turn that the flight path follows at once. 0: the drone turns its nose and slides on; 1: it
/// carves like a plane.
/// </param>
public sealed record FlightStyle(string Name, float Speed, float Drag, float TiltRate, float MaxTilt, bool FollowsLand, float TurnSpeed, float Grip)
{
    public static readonly FlightStyle[] All =
    [
        new("Calm", 16, 2.5f, 7, 0.35f, true, 1.8f, 0),
        new("Sport", 32, 1.1f, 11, 0.8f, false, 2.6f, 0.9f),
    ];
}
