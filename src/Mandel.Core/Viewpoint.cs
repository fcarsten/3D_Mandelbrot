using System.Numerics;

namespace Mandel.Core;

/// <summary>
/// A place in the plane together with a scale. Distances around it are in units: a view is
/// <see cref="ViewUnits"/> wide, whatever the depth.
/// </summary>
public readonly record struct Viewpoint(BigComplex Point, double Width)
{
    public const double ViewUnits = 100;
    public const double MinWidth = 1e-29, MaxWidth = 4;

    public double Unit => Width / ViewUnits;

    /// <summary>Moves by an amount in units; keeps the scale.</summary>
    public Viewpoint Move(double x, double y) => this with { Point = Point.Offset(x * Unit, y * Unit) };

    /// <summary>Scales the world around the point, within the limits; below 1 zooms in.</summary>
    public Viewpoint Zoom(double factor) => this with { Width = Math.Clamp(Width * factor, MinWidth, MaxWidth) };

    /// <summary>Offset of another point, in units.</summary>
    public Complex OffsetTo(BigComplex point) => (point - Point).ToComplex() / Unit;
}
