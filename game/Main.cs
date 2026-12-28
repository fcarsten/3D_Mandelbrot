using Godot;
using Mandel.Engine;
using Mandel.Games;
using MandelbrotFlyer.Engine;
using MandelbrotFlyer.Games;
using MandelbrotFlyer.Testing;

namespace MandelbrotFlyer;

/// <summary>
/// Starts a game. Arguments after "--": "game=&lt;id&gt;" selects one, others select a test, see
/// <see cref="AutoTest"/>.
/// </summary>
public partial class Main : GameHost
{
    /// <summary>All games. A new one needs rules in Mandel.Games, a view in game/Games, and an entry here.</summary>
    private static readonly GameEntry[] Games = [new("Explore", () => new Explore(), () => new ExploreView())];

    private AutoTest? _test;

    public override void _Ready()
    {
        try
        {
            var args = OS.GetCmdlineUserArgs();
            if (args.Contains("bench"))
            {
                Bench.Run();
                SetProcess(false);
                GetTree().Quit();
                return;
            }
            _test = AutoTest.Create(this, args);
            string? id = args.FirstOrDefault(a => a.StartsWith("game="))?[5..];
            var game = id == null ? Games[0] : Games.FirstOrDefault(g => g.Rules().Id == id)
                ?? throw new ArgumentException($"Unknown game {id}. Available: {string.Join(", ", Games.Select(g => g.Rules().Id))}");
            Run(game, _test == null);
        }
        catch (Exception e)
        {
            // Without this, a half-initialised scene would log an error every frame.
            GD.PrintErr(e.ToString());
            SetProcess(false);
            GetTree().Quit(1);
        }
    }

    protected override PilotInput NextInput() => _test?.NextInput() ?? base.NextInput();

    public override void _Process(double delta)
    {
        try
        {
            Advance(delta);
            _test?.AfterFrame(delta);
        }
        catch (Exception e) when (_test != null)
        {
            GD.Print($"FAIL {e}");
            SetProcess(false);
            GetTree().Quit(1);
        }
    }

    public override void _UnhandledInput(InputEvent e)
    {
        if (_test == null) base._UnhandledInput(e);
    }
}
