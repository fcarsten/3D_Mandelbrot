using System.Numerics;
using Mandel.Core;

namespace Mandel.Engine;

/// <summary>View widths allowed by the rules.</summary>
/// <param name="Open">Above this width, zooming in is possible even where no coast is near. For games with a scale that players must always be able to return to.</param>
public readonly record struct ZoomRange(double Min, double Max, double Open = double.PositiveInfinity)
{
    public static readonly ZoomRange Free = new(Viewpoint.MinWidth, Viewpoint.MaxWidth);
}

/// <summary>
/// Rules of one game. Games live in Mandel.Games and only this interface connects them to the engine.
/// All state that matters must be written by <see cref="Write"/>: it serves for saved games and for
/// players on other computers. Rules run only on the host.
/// </summary>
public abstract class GameMode
{
    /// <summary>Short name that never changes; identifies the game in saved data and on the command line.</summary>
    public abstract string Id { get; }

    /// <summary>A player has joined and needs a place to start, see <see cref="World.Place"/>.</summary>
    public abstract void Joined(World world, Player player);

    public virtual void Left(World world, Player player) { }

    /// <summary>One tick, after all drones have moved.</summary>
    public virtual void Step(World world) { }

    // The next ones are evaluated where the drone is flown, not only on the host, so they must depend only
    // on state that is written.

    /// <summary>Set if the game does not let the pilot choose the style.</summary>
    public virtual byte? FixedStyle => null;

    /// <summary>The craft everyone flies, or null if each pilot chooses.</summary>
    public virtual byte? FixedCraft => Craft.Small;

    /// <summary>Wind that carries a player along, in units per second of their own scale: x, and z.</summary>
    public virtual Vector2 Wind(World world, Player player) => Vector2.Zero;

    /// <summary>View widths a player may zoom to now.</summary>
    public virtual ZoomRange ZoomRange(World world, Player player) => Engine.ZoomRange.Free;

    /// <summary>Lets the game take over the controls, for example during an automatic manoeuvre.</summary>
    public virtual PilotInput Steer(World world, Player player, PilotInput input) => input;

    public virtual void Write(BinaryWriter w) { }
    public virtual void Read(BinaryReader r) { }
}
