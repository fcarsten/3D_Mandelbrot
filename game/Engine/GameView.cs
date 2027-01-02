using Godot;
using Mandel.Engine;

namespace MandelbrotFlyer.Engine;

/// <summary>
/// Display side of a game: objects in the scene, texts, sounds. It reads the state of its
/// <see cref="GameMode"/> and never changes it; players act only through <see cref="PilotInput"/>.
/// </summary>
public abstract partial class GameView : Node3D
{
    protected GameHost Host { get; private set; } = null!;

    public void Attach(GameHost host) => Host = host;

    /// <summary>Materials of things that stand on the land. They get its parameters, such as water level, mist and light.</summary>
    public virtual IEnumerable<ShaderMaterial> Materials => [];

    /// <summary>Once per frame, after terrain and camera have been placed.</summary>
    /// <param name="me">State of the local drone as displayed. It is at x = z = 0.</param>
    public abstract void Show(in DroneState me, double delta);

    /// <summary>Something happened in the world.</summary>
    public virtual void On(WorldEvent e) { }
}

/// <summary>A game that can be started: its rules and its display.</summary>
/// <param name="Settings">Changes the default values of the sliders, for games that need other terrain.</param>
/// <param name="Saves">Whether it can be saved. Its view decides when, by <see cref="GameHost.Save"/>.</param>
public sealed record GameEntry(string Name, string Description, Func<GameMode> Rules, Func<GameView> View, Action<Tuning>? Settings = null, bool Saves = false);
