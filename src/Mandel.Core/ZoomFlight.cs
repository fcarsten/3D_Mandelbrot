using System.Numerics;

namespace Mandel.Core;

public enum FocusMode { Auto, Locked, Cruise }

/// <summary>
/// Position and scale of the viewer. Distances are in units: the view is <see cref="ViewUnits"/> wide,
/// whatever the depth. The scale follows the horizontal distance to the focus, never the altitude.
/// </summary>
public sealed class ZoomFlight
{
    public const double ViewUnits = 100, IdealDistance = 45;
    public const double MinWidth = 1e-29, MaxWidth = 4;
    private const double RefineFactor = 8;     // renew the focus after zooming in this far
    private const double AcquireDelay = 0.35, AcquireAngle = 0.45;

    private Task<(BigComplex Focus, Reference Reference)?>? _search;
    private bool _refining;
    private double _offCourse, _refinedWidth;

    public BigComplex Position { get; private set; }
    public double Width { get; private set; } = 3;
    public BigComplex? Focus { get; private set; }
    public FocusMode Mode { get; set; }
    public Reference Reference { get; private set; }

    public double Unit => Width / ViewUnits;
    public bool Searching => _search != null;

    public ZoomFlight(BigComplex focus, double width) => Reference = Reset(focus, width);

    /// <summary>Jumps to a place. The viewer starts exactly at the focus; use <see cref="Move"/> next.</summary>
    public Reference Reset(BigComplex focus, double width)
    {
        _search = null; // an unfinished search is simply ignored
        (Position, Focus, Width, _refinedWidth, _offCourse) = (focus, focus, width, width, 0);
        return Reference = new Reference(focus, OrbitLength(width));
    }

    public void PlaceAt(double x, double y) => Position = Focus!.Value.Offset(x * Unit, y * Unit);

    /// <summary>Focus relative to the viewer, in units.</summary>
    public Complex? FocusOffset => Focus is { } f ? (f - Position).ToComplex() / Unit : null;

    /// <summary>Moves by an amount in units and adapts the scale to the new distance from the focus.</summary>
    public void Move(double x, double y)
    {
        double moved = Math.Sqrt(x * x + y * y);
        if (moved == 0) return;
        double before = FocusOffset?.Magnitude ?? 0;
        Position = Position.Offset(x * Unit, y * Unit);
        if (Mode == FocusMode.Cruise || FocusOffset is not { } offset || before < 1) return;
        double after = Math.Max(offset.Magnitude, before * 0.5);
        // Keep the focus at its apparent distance, and drift slowly towards the ideal distance.
        double drift = Math.Log(before / IdealDistance) * (1 - Math.Exp(-moved / (2 * IdealDistance)));
        Width = Math.Clamp(Width * after / before * Math.Exp(drift), MinWidth, MaxWidth);
    }

    /// <summary>Zooms without flying: towards or away from the focus, or on the spot without one.</summary>
    public void Zoom(double factor)
    {
        double width = Math.Clamp(Width * factor, MinWidth, MaxWidth);
        factor = width / Width;
        if (Mode != FocusMode.Cruise && Focus is { } f)
        {
            var offset = (Position - f).ToComplex() * factor;
            Position = f.Offset(offset.Real, offset.Imaginary);
        }
        Width = width;
    }

    /// <summary>Looks for a new focus when flying elsewhere, and sharpens the current one when diving.</summary>
    /// <param name="heading">Unit vector of the direction of view.</param>
    public void Update(Complex heading, bool flyingForward, double dt)
    {
        if (_search is { IsCompleted: true })
        {
            var result = _search.IsCompletedSuccessfully ? _search.Result : null;
            _search = null;
            if (result is { } r && (_refining || Mode == FocusMode.Auto))
                (Focus, Reference, _refinedWidth) = (r.Focus, r.Reference, _refining ? _refinedWidth : Width);
        }
        if (_search != null) return;

        if (Focus is { } focus && Width < _refinedWidth / RefineFactor)
        {
            _refining = true;
            _refinedWidth = Width;
            var old = Reference;
            double unit = Unit;
            int max = OrbitLength(Width);
            _search = Task.Run<(BigComplex, Reference)?>(() =>
            {
                // The orbit must be long enough before positions this close can be told apart.
                var near = old.Point == focus && old.Orbit.Length > max ? old : new Reference(focus, max);
                double tolerance = 1e-3 / RefineFactor;
                var better = FocusFinder.Walk(near, Complex.Zero, unit, tolerance, max) is { } hit
                    ? focus.Offset(hit.Offset.Real, hit.Offset.Imaginary) : focus;
                return (better, better == focus ? near : new Reference(better, max));
            });
            return;
        }

        if (Mode != FocusMode.Auto) return;
        bool offCourse = FocusOffset is not { } o || Math.Abs((o / heading).Phase) > AcquireAngle || o.Magnitude < 10;
        _offCourse = flyingForward && offCourse ? _offCourse + dt : 0;
        if (_offCourse < AcquireDelay) return;
        _offCourse = 0;
        _refining = false;
        var (reference, position, u, limit) = (Reference, Position, Unit, OrbitLength(Width));
        _search = Task.Run<(BigComplex, Reference)?>(() =>
        {
            var viewer = (position - reference.Point).ToComplex();
            if (FocusFinder.Find(reference, viewer, heading, IdealDistance, u, limit) is not { } found) return null;
            var point = reference.Point.Offset(found.Real, found.Imaginary);
            return (point, new Reference(point, limit));
        });
    }

    /// <summary>Test only: waits for a background search.</summary>
    public void WaitForSearch() => _search?.Wait();

    /// <summary>Iterations for the finest grids of this view, with room for the next refinement.</summary>
    private static int OrbitLength(double width) => Reference.IterationsFor(width / (RefineFactor * RefineFactor * 8));
}
