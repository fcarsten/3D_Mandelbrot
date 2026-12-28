using System.Numerics;

namespace Mandel.Core;

/// <summary>
/// Position and scale of the viewer. Distances are in units: the view is <see cref="ViewUnits"/> wide,
/// whatever the depth. Flying keeps the scale; zooming scales the world around the viewer.
/// </summary>
public sealed class ZoomFlight
{
    public const double ViewUnits = 100;
    public const double MinWidth = 1e-29, MaxWidth = 4;

    // Samples are computed relative to a reference point. It must stay near, or 32-bit floats become too
    // coarse for the finest grids.
    private const double MaxReferenceDistance = 150;
    private const double FinestGrids = 1.0 / 64; // the finest grids are narrower than the view

    private Task<Reference>? _next;
    private double _referenceWidth;

    public BigComplex Position { get; private set; }
    public double Width { get; private set; }
    public Reference Reference { get; private set; }
    public double Unit => Width / ViewUnits;

    public ZoomFlight(BigComplex center, double width)
    {
        Reference = null!; // set by Reset
        Reset(center, width);
    }

    /// <summary>Jumps to a place.</summary>
    public void Reset(BigComplex center, double width)
    {
        _next = null; // an unfinished computation is simply ignored
        (Position, Width, _referenceWidth) = (center, width, width);
        Reference = new Reference(center, OrbitLength(width));
    }

    /// <summary>Moves by an amount in units.</summary>
    public void Move(double x, double y) => Position = Position.Offset(x * Unit, y * Unit);

    /// <summary>
    /// Scales the view around the viewer; below 1 zooms in. Returns false if nothing changed: at the
    /// limits, or because there is no coast in reach and so no finer detail to be found.
    /// </summary>
    public bool Zoom(double factor)
    {
        double width = Math.Clamp(Width * factor, MinWidth, MaxWidth);
        if (width == Width || width < Width && !DetailInReach()) return false;
        Width = width;
        return true;
    }

    /// <summary>Offset of a point from the viewer, in units.</summary>
    public Complex OffsetTo(BigComplex point) => (point - Position).ToComplex() / Unit;

    /// <summary>True if the boundary of the set is close enough to matter at this scale.</summary>
    private bool DetailInReach()
    {
        const double reach = 200;
        var at = (Position - Reference.Point).ToComplex();
        int max = Reference.IterationsFor(Width);
        var here = Reference.Sample(at, Unit, max);
        if (here.Escaped) return here.D < reach;
        for (double r = reach; r > 5; r /= 2) // over water: look for land
            for (int i = 0; i < 8; i++)
                if (Reference.Sample(at + Complex.FromPolarCoordinates(r * Unit, Math.Tau * i / 8), Unit, max).Escaped) return true;
        return false;
    }

    /// <summary>Keeps the reference close to the viewer. The work happens in the background.</summary>
    public void Update()
    {
        if (_next is { IsCompleted: true })
        {
            if (_next.IsCompletedSuccessfully) Reference = _next.Result;
            _next = null;
        }
        if (_next != null) return;
        if (OffsetTo(Reference.Point).Magnitude < MaxReferenceDistance && Width > _referenceWidth / 8) return;
        _referenceWidth = Width;
        var (point, length) = (Position, OrbitLength(Width));
        _next = Task.Run(() => new Reference(point, length));
    }

    /// <summary>Test only: waits for background work.</summary>
    public void Wait() => _next?.Wait();

    private static int OrbitLength(double width) => Reference.IterationsFor(width * FinestGrids / 8);
}
