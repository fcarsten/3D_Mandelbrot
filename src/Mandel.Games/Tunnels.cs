using Mandel.Engine;

namespace Mandel.Games;

/// <summary>
/// Experiment: like <see cref="Explore"/>, but in tunnels below an upside-down landscape. It needs terrain with
/// <see cref="Rules.Cave"/>. The boundary of the set is connected, and so are the tunnels along it.
/// </summary>
/// <param name="onFoot">Bound to the floor; otherwise free to fly up to the ceiling.</param>
public sealed class Tunnels(bool onFoot) : Explore
{
    public override string Id => onFoot ? "tunnels" : "tunnelflight";

    public override byte? FixedStyle => onFoot ? FlightStyle.Ground : null;

    public override byte? FixedCraft => Craft.Small; // the large one does not fit through most of them

    protected override int Start => 1;
}
