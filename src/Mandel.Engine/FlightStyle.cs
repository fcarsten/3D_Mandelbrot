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
/// <param name="ZoomSpeed">Natural logarithm of the zoom per second.</param>
/// <param name="CameraDistance">Of the camera behind the drone, relative to the usual one.</param>
/// <param name="Hover">Above 0: stays this close to the ground, and the pilot cannot climb.</param>
public sealed record FlightStyle(string Name, float Speed, float Drag, float TiltRate, float MaxTilt, bool FollowsLand, float TurnSpeed, float Grip,
    float ZoomSpeed = 0.8f, float Hover = 0,
    float CameraDistance = 1)
{
    public static readonly FlightStyle[] All =
    [
        new("Calm", 16, 2.5f, 7, 0.35f, true, 1.8f, 0),
        new("Sport", 32, 1.1f, 11, 0.8f, false, 2.6f, 0.9f),
        new("Ground", 16, 6, 10, 0.25f, true, 2.2f, 0.8f, ZoomSpeed: 1.4f, Hover: 1.2f, CameraDistance: 1.6f),
    ];

    /// <summary>Styles a pilot can switch between; the others are given by a game, see <see cref="GameMode.FixedStyle"/>.</summary>
    public const int Choices = 2;

    public const byte Ground = 2;
}
