namespace Mandel.Engine;

/// <summary>A vehicle: what its size means for the flight. Its looks belong to the display. Lengths are in units of the view.</summary>
/// <param name="Clearance">Least height of the middle of the body above the ground in flight.</param>
/// <param name="Stand">The same when standing.</param>
/// <param name="Reach">Distance from the middle to the feet, roughly.</param>
/// <param name="Body">Distance that walls of tunnels keep from the middle.</param>
/// <param name="Agility">How quickly it tilts and follows the tilt, compared with the smallest one. The top speed is the same.</param>
/// <param name="CameraDistance">Of the camera behind it, relative to the usual one.</param>
public sealed record Craft(string Name, float Clearance, float Stand, float Reach, float Body, float Agility, float CameraDistance)
{
    public static readonly Craft[] All =
    [
        new("Small dragonfly", 0.6f, 0.3f, 0.35f, 1, 1, 1),
        new("Large dragonfly", 1.35f, 1.05f, 1.1f, 2.2f, 0.75f, 2),
    ];

    /// <summary>Indices into <see cref="All"/>.</summary>
    public const byte Small = 0, Large = 1;

    /// <summary>Height of a tunnel that it fits through.</summary>
    public float Headroom => 2 * Clearance + 0.7f;
}
