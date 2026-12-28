namespace Mandel.Engine;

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

    /// <summary>
    /// Whether a player may zoom in now. Also evaluated where the drone is flown, not only on the host,
    /// so it must depend only on state that is written.
    /// </summary>
    public virtual bool MayZoomIn(World world, Player player) => true;

    public virtual void Write(BinaryWriter w) { }
    public virtual void Read(BinaryReader r) { }
}
