using Godot;

namespace MandelbrotFlyer.Engine;

/// <summary>Where sun and moon stand at a time of day, and how much light they give. As on a day in late spring at 48 degrees north.</summary>
/// <param name="Sun">Direction towards the sun.</param>
/// <param name="Moon">Direction towards the moon, which is always full and rises at sunset.</param>
/// <param name="Height">Of the sun in degrees, negative at night.</param>
/// <param name="Turn">How far the stars have turned, in radians.</param>
public readonly record struct Daylight(Vector3 Sun, Vector3 Moon, float Height, float Turn)
{
    /// <summary>The time at which the sun stands where the slider for its direction says.</summary>
    public const double Morning = 8.75;

    private const float Latitude = 48, Declination = 15;

    /// <summary>The axis around which the sky turns, before the change of direction.</summary>
    public static readonly Vector3 Pole = Around(Latitude, 180);

    /// <param name="hours">0 to 24.</param>
    /// <param name="direction">Of the sun at <see cref="Morning"/>, in degrees.</param>
    public static Daylight At(double hours, float direction)
    {
        float turn = Turned(hours);
        float shift = Mathf.DegToRad(direction) - Azimuth(Path(Turned(Morning)));
        var sun = Path(turn).Rotated(Vector3.Up, shift);
        return new(sun, (Vector3.Up * 0.2f - sun).Normalized(), Mathf.RadToDeg(MathF.Asin(Math.Clamp(sun.Y, -1, 1))), turn) { Shift = shift };
    }

    private float Shift { get; init; }

    /// <summary>From a direction in the scene to one among the stars.</summary>
    public Basis Stars => new Basis(Pole, Turn) * new Basis(Vector3.Up, -Shift);

    /// <summary>Share of daylight on the land.</summary>
    public float SunShare => Mathf.SmoothStep(-1.5f, 4, Height);

    /// <summary>Share of daylight high in the sky, which lasts longer.</summary>
    public float SkyShare => Mathf.SmoothStep(-13, 4, Height);

    public float MoonShare => 1 - Mathf.SmoothStep(-10, -6.5f, Height);

    /// <summary>1 when the sun is at the horizon.</summary>
    public float Dusk => Mathf.SmoothStep(-12, -1, Height) * (1 - Mathf.SmoothStep(-1, 12, Height));

    /// <summary>True if the light on the land comes from the moon. Neither shines when this changes.</summary>
    public bool ByMoon => Height < -6.5f;

    private static float Turned(double hours) => (float)((hours - 12) / 12 * Math.PI);

    private static float Azimuth(Vector3 way) => MathF.Atan2(way.X, way.Z);

    private static Vector3 Around(float height, float direction)
    {
        var (s, c) = MathF.SinCos(Mathf.DegToRad(height));
        var (x, z) = MathF.SinCos(Mathf.DegToRad(direction));
        return new Vector3(c * x, s, c * z);
    }

    /// <summary>At noon the sun is in the south, +z; it turns around the pole from east, +x, to west.</summary>
    private static Vector3 Path(float turn) => Around(90 - Latitude + Declination, 0).Rotated(Pole, -turn);
}
