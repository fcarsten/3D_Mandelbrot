using System.Numerics;
using Mandel.Core;

namespace Mandel.Engine;

/// <summary>Terrain settings that affect where things can fly. The same for all players of a world.</summary>
/// <param name="Water">Water level in units.</param>
/// <param name="Flatten">How strongly tall hills are lowered, see <see cref="Flattened"/>.</param>
/// <param name="Plateau">Above 0: land levels off at about this height instead, see <see cref="Flattened"/>.</param>
/// <param name="Cave">
/// Above 0: the relief hangs upside down over a flat floor at height 0. Land becomes rock; along the shores and rivers
/// run tunnels of this height. <see cref="IGround.Height"/> is then the height of the ceiling, negative inside the rock.
/// </param>
/// <param name="TunnelWidth">Distance from the middle of a tunnel to its wall, roughly, in units.</param>
/// <param name="Solid">With <see cref="Cave"/>: the inside of the set is rock as well, instead of a wide hall.</param>
/// <param name="SafeHeight">Zooming out does not lower a drone below this height above the water, so that it stays above the mist.</param>
public readonly record struct Rules(TerrainShape Shape, float Water, float Flatten, float SafeHeight = 10, float Plateau = 0,
    float Cave = 0, float TunnelWidth = 10, bool Solid = false)
{
    /// <summary>Cell size in units at which the inside of the set is looked at for <see cref="Solid"/>.</summary>
    public const float RockCell = 1.2f;

    public static readonly Rules Default = new(TerrainShape.Default, 0.4f, 0.5f);

    /// <summary>
    /// Endless zoom makes every hill grow from nothing; this slows the growth down with size.
    /// With <see cref="Plateau"/>, land away from the shore has a height that depends only on the place, not on the scale:
    /// zooming stretches it sideways only, and new relief appears at the shore. The iteration count, which is fixed for
    /// each place, shapes the top. Twin of the code in terrain.gdshader.
    /// </summary>
    /// <param name="nu">Smooth iteration count.</param>
    /// <param name="inside">
    /// Share of the set's inside in the surroundings, as given by <see cref="TerrainShape.Inside"/> with cells of
    /// <see cref="RockCell"/>. At this size, tiny copies of the set average out instead of becoming thin poles.
    /// </param>
    public float Flattened(float h, float nu, float inside = 0)
    {
        if (Cave > 0)
        {
            float u = Math.Abs(h) / (float)Shape.Steepness / TunnelWidth;
            if (Solid)
            {
                float t = Math.Clamp((inside - 0.25f) / 0.4f, 0, 1);
                u += 1.5f * t * t * (3 - 2 * t);
            }
            return Cave * (1 - u * u);
        }
        if (Plateau > 0)
        {
            float q = h / (Plateau + Math.Abs(h));
            return Plateau * q * (1 + PlateauRelief * Math.Abs(q) * MathF.Sin(MathF.Tau * nu / PlateauPeriod));
        }
        return Tamed(h);
    }

    private const float PlateauRelief = 0.35f, PlateauPeriod = 3;

    private float Tamed(float h) =>
        Flatten <= 0 ? h : Math.Sign(h) * MathF.Log(1 + Math.Abs(h) * Flatten / 12) * 12 / Flatten;

    /// <summary>Lowest height that can be flown at: land, or water where that is higher.</summary>
    public float Surface(float land) => Cave > 0 ? 0 : Shape.Ridge ? land : Math.Max(land, Water);

    /// <summary>Highest point above the floor that is not rock.</summary>
    public float Top(float land) => Cave > 0 ? land : float.PositiveInfinity;
}

/// <summary>Heights around a viewpoint, in units of that viewpoint.</summary>
public interface IGround
{
    /// <summary>False while nothing is known about this place, for example just after a jump.</summary>
    bool Covers(Viewpoint view);

    float Height(Viewpoint view, float x, float z);

    /// <summary>General lie of the land, without bumps smaller than a few units.</summary>
    float Land(Viewpoint view, float x, float z);

    /// <summary>False where zooming in would reveal nothing.</summary>
    bool CoastInReach(Viewpoint view);
}

/// <summary>
/// Ground computed directly from the formula, without any graphics. For tests, for things that move away
/// from every camera, and for a possible server without a display.
/// </summary>
public sealed class ComputedGround(Viewpoint start, Func<Rules> rules) : IGround
{
    private readonly ReferenceTracker _tracker = new(start);

    /// <summary>Call once per tick with the viewpoint that queries will be near to.</summary>
    public void Follow(Viewpoint view)
    {
        if (view.OffsetTo(_tracker.Reference.Point).Magnitude > 1000) _tracker.Reset(view);
        else _tracker.Update(view);
    }

    public bool Covers(Viewpoint view) => view.OffsetTo(_tracker.Reference.Point).Magnitude < 1e5;

    public bool CoastInReach(Viewpoint view) => _tracker.CoastInReach(view);

    public float Height(Viewpoint view, float x, float z) => At(view, x, z, 0.2);

    public float Land(Viewpoint view, float x, float z) => At(view, x, z, 3);

    private float At(Viewpoint view, float x, float z, double cellUnits)
    {
        var offset = (view.Point - _tracker.Reference.Point).ToComplex() + new Complex(x, z) * view.Unit;
        double cell = cellUnits * view.Unit;
        var s = _tracker.Reference.Sample(offset, cell, Reference.IterationsFor(view.Width));
        var r = rules();
        double rock = Rules.RockCell * view.Unit;
        double inside = !r.Solid ? 0 : TerrainShape.Inside((i, j) =>
            _tracker.Reference.Sample(offset + new Complex(i, j) * rock, rock, Reference.IterationsFor(view.Width)));
        // Crags are tied to a lattice whose cells are a power of two in size.
        int level = (int)Math.Floor(Math.Log2(cell));
        double grid = Math.ScaleB(1, level), height;
        if (r.Shape.Crags > 0)
        {
            var point = view.Point.Offset(x * view.Unit, z * view.Unit);
            var at = new Spot(Lattice.Modulo(point.Re, point.Bits, level, Spot.Wrap), Lattice.Modulo(point.Im, point.Bits, level, Spot.Wrap), level);
            height = r.Shape.Height(s with { D = s.D * cell / grid }, grid, at) * grid / view.Unit;
        }
        else height = r.Shape.Height(s, cell) * cellUnits;
        return r.Flattened((float)height, (float)s.Nu, (float)inside);
    }
}
