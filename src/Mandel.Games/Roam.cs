using Mandel.Engine;

namespace Mandel.Games;

/// <summary>
/// Experiment: like <see cref="Explore"/>, but bound to the ground. Zooming out makes the player a giant who covers
/// great distances in a few steps, zooming in shows the detail. It needs terrain with <see cref="Rules.Plateau"/>,
/// so that zooming stretches the land sideways only.
/// </summary>
public sealed class Roam : Explore
{
    public override string Id => "roam";

    public override byte? FixedStyle => FlightStyle.Ground;

    public override byte? FixedCraft => Craft.Small;

    protected override int Start => 1;
}
