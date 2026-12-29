using Mandel.Engine;

namespace Mandel.Games;

/// <summary>
/// Experiment: the other side of the rock of <see cref="Tunnels"/>. Between a flat ceiling and the ground, walls follow the
/// boundary of the set. It needs terrain with <see cref="Rules.Lid"/>.
/// </summary>
/// <param name="onFoot">Bound to the ground; otherwise free to fly up to the ceiling.</param>
public sealed class Canyons(bool onFoot) : Explore
{
    public override string Id => onFoot ? "canyons" : "canyonflight";

    public override byte? FixedStyle => onFoot ? FlightStyle.Ground : null;

    protected override int Start => 1;
}
