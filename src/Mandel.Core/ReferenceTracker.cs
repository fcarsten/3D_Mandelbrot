using System.Numerics;

namespace Mandel.Core;

/// <summary>
/// Keeps a <see cref="Core.Reference"/> close to a moving viewpoint. Samples are computed relative to it;
/// if it were far away, 32-bit floats would be too coarse for the finest grids.
/// </summary>
public sealed class ReferenceTracker
{
    private const double MaxDistance = 150;
    private const double FinestGrids = 1.0 / 64; // the finest grids are narrower than the view

    private Task<Reference>? _next;
    private double _width;

    public Reference Reference { get; private set; }

    public ReferenceTracker(Viewpoint view)
    {
        Reference = null!; // set by Reset
        Reset(view);
    }

    /// <summary>Call after a jump: computes the reference at once.</summary>
    public void Reset(Viewpoint view)
    {
        _next = null; // an unfinished computation is simply ignored
        _width = view.Width;
        Reference = new Reference(view.Point, OrbitLength(view.Width));
    }

    /// <summary>Call regularly. Renews the reference in the background when needed.</summary>
    public void Update(Viewpoint view)
    {
        if (_next is { IsCompleted: true })
        {
            if (_next.IsCompletedSuccessfully) Reference = _next.Result;
            _next = null;
        }
        if (_next != null) return;
        if (view.OffsetTo(Reference.Point).Magnitude < MaxDistance && view.Width > _width / 8) return;
        _width = view.Width;
        var (point, length) = (view.Point, OrbitLength(view.Width));
        _next = Task.Run(() => new Reference(point, length));
    }

    /// <summary>Test only: waits for background work.</summary>
    public void Wait() => _next?.Wait();

    /// <summary>
    /// True if the boundary of the set is close enough to matter at this scale. Elsewhere, zooming in
    /// would never reveal anything finer.
    /// </summary>
    public bool CoastInReach(Viewpoint view)
    {
        const double reach = 200;
        var at = (view.Point - Reference.Point).ToComplex();
        int max = Reference.IterationsFor(view.Width);
        var here = Reference.Sample(at, view.Unit, max);
        if (here.Escaped) return here.D < reach;
        for (double r = reach; r > 5; r /= 2) // over water: look for land
            for (int i = 0; i < 8; i++)
                if (Reference.Sample(at + Complex.FromPolarCoordinates(r * view.Unit, Math.Tau * i / 8), view.Unit, max).Escaped) return true;
        return false;
    }

    private static int OrbitLength(double width) => Reference.IterationsFor(width * FinestGrids / 8);
}
