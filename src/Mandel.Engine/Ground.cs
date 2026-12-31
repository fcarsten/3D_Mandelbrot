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
/// <param name="Lid">
/// Above 0: the counterpart of <see cref="Cave"/>. A flat ceiling hangs at this height, and along the shores and rivers run
/// walls that reach up to it. What is rock around the tunnels is open here.
/// </param>
/// <param name="TunnelWidth">Distance from the middle of a tunnel to its wall, roughly, in units. With <see cref="Lid"/>, from the middle of a wall to its foot.</param>
/// <param name="Solid">With <see cref="Cave"/> or <see cref="Lid"/>: the inside of the set is rock, instead of a wide hall.</param>
/// <param name="Hung">
/// With <see cref="Lid"/>: the ceiling is the sea level of the whole landscape, at height 0, instead of following the
/// drone's scale. The landscape hangs below it, true to scale: the farther from the shore, the deeper.
/// </param>
/// <param name="SafeHeight">Zooming out does not lower a drone below this height above the water, so that it stays above the mist.</param>
public readonly record struct Rules(TerrainShape Shape, float Water, float Flatten, float SafeHeight = 10, float Plateau = 0,
    float Cave = 0, float TunnelWidth = 10, bool Solid = false, float Lid = 0, bool Hung = false)
{
    /// <summary>Cell size in units at which the inside of the set is looked at for <see cref="Solid"/>.</summary>
    public const float RockCell = 1.2f;

    /// <summary>True if there is a ceiling over the whole world.</summary>
    public bool Enclosed => Cave > 0 || Lid > 0;

    /// <summary>
    /// Whether heights depend on the share of the set's inside. The inside has no distance to the shore. So without looking
    /// at it, it is open in <see cref="Cave"/>, and rock with <see cref="Lid"/>.
    /// </summary>
    public bool LooksInside => Cave > 0 ? Solid : Lid > 0 && !Solid && !Hung;

    /// <summary>Height above the floor that a place needs, or else it counts as a wall. More with a lid, where the walls start as slopes.</summary>
    public float Headroom => Cave > 0 || Hung ? 1.9f : Math.Max(1.9f, Lid / 2);

    /// <summary>Height of a flat ceiling.</summary>
    private float LidHeight => Hung ? 0 : Lid;

    /// <summary>True if heights grow with the zoom like distances, seen from a flat ceiling at height 0.</summary>
    public bool TrueToScale => Lid > 0 && Cave <= 0 && Hung;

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
        if (Enclosed)
        {
            if (TrueToScale) return -Math.Abs(h);
            float u = Math.Abs(h) / (float)Shape.Steepness / TunnelWidth, within = 0;
            if (LooksInside)
            {
                float t = Math.Clamp((inside - 0.25f) / 0.4f, 0, 1);
                within = t * t * (3 - 2 * t);
                u += 1.5f * within;
            }
            if (Cave > 0) return Cave * (1 - u * u);
            // Low hills between the walls follow the iteration count, so that they stay in place while zooming.
            float wall = Math.Max(0, 1 - u * u), far = u * u / (1 + u * u) * (1 - within);
            return WallTop * Lid * wall * wall + HillHeight * far * MathF.Sin(MathF.Tau * nu / HillPeriod);
        }
        if (Plateau > 0)
        {
            float q = h / (Plateau + Math.Abs(h));
            return Plateau * q * (1 + PlateauRelief * Math.Abs(q) * MathF.Sin(MathF.Tau * nu / PlateauPeriod));
        }
        return Tamed(h);
    }

    private const float WallTop = 1.75f, HillHeight = 1, HillPeriod = 1.5f; // as in terrain.gdshader
    private const float PlateauRelief = 0.35f, PlateauPeriod = 3;

    private float Tamed(float h) =>
        Flatten <= 0 ? h : Math.Sign(h) * MathF.Log(1 + Math.Abs(h) * Flatten / 12) * 12 / Flatten;

    /// <summary>Lowest height that can be flown at: land, or water where that is higher.</summary>
    /// <param name="ghost">For someone who passes through walls: the floor without them.</param>
    public float Surface(float land, bool ghost = false) => Cave > 0 ? 0 : Lid > 0 ? ghost ? Math.Min(land, HillHeight) : land : Shape.Ridge ? land : Math.Max(land, Water);

    /// <summary>Highest point above the floor that is not rock.</summary>
    public float Top(float land) => Cave > 0 ? land : Lid > 0 ? LidHeight : float.PositiveInfinity;

    /// <summary>Height between floor and ceiling, negative in a wall, infinite under the open sky.</summary>
    public float Room(float land) => Top(land) - Surface(land);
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
        double inside = !r.LooksInside ? 0 : TerrainShape.Inside((i, j) =>
            _tracker.Reference.Sample(offset + new Complex(i, j) * rock, rock, Reference.IterationsFor(view.Width)));
        return r.Flattened((float)(r.Shape.Height(s, cell) * cellUnits), (float)s.Nu, (float)inside);
    }
}
