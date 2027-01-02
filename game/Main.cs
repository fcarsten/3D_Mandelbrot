using Godot;
using Mandel.Engine;
using Mandel.Games;
using MandelbrotFlyer.Engine;
using MandelbrotFlyer.Games;
using MandelbrotFlyer.Testing;

namespace MandelbrotFlyer;

/// <summary>
/// Starts Courier, tests mostly free flight. Arguments after "--": without any, the saved games to choose from; "menu" shows the menu with all games, "game=&lt;id&gt;" starts one directly, others select a
/// test, see <see cref="AutoTest"/>; "large" runs it with the large dragonfly.
/// "quality=&lt;0 to 4&gt;" draws with that level, otherwise tests use the highest one.
/// </summary>
public partial class Main : GameHost
{
    /// <summary>All games. A new one needs rules in Mandel.Games, a view in game/Games, and an entry here.</summary>
    private static readonly GameEntry[] Games = 
    [
        new("Courier", "Deliver parcels between settlements, and dive for treasures", () => new Courier(), () => new CourierView(), CourierTerrain, Saves: true),
        new("Descent", "Find gates by sonar, collect energy, dive as deep as you can", () => new Descent(), () => new DescentView(), t => t.DayLength.SetDefault(0)),
        new("Free flight", "Fly and zoom wherever you like", () => new Explore(), () => new ExploreView()),
        new("Roam", "Stay on the ground: zoom out to travel, zoom in to explore", () => new Roam(), () => new ExploreView(), RoamTerrain),
        new("Tunnels, on the ground", "Below an upside-down landscape; zooming in opens new tunnels", () => new Tunnels(true), () => new ExploreView(), TunnelTerrain),
        new("Tunnels, flying", "The same with the drone", () => new Tunnels(false), () => new ExploreView(), TunnelTerrain),
    ];

    private static void CourierTerrain(Tuning t)
    {
        t.Profile = "courier"; // settlements were chosen for this land
        t.LockLand();
        t.LockTime();
        t.Map.SetDefault(MapView.Small);
    }

    /// <summary>Zooming stretches the land only sideways, see <see cref="Rules.Flattened"/>.</summary>
    private static void RoamTerrain(Tuning t)
    {
        t.Profile = "roam";
        t.Plateau.SetDefault(12);
        t.Steepness.SetDefault(1.5);
        t.Snow.SetDefault(0); // would cover whole regions, see terrain.gdshader
        t.Mist.SetDefault(0.15); // the player is in it when near the water
        t.MistHeight.SetDefault(2);
    }

    private static void TunnelTerrain(Tuning t)
    {
        t.Profile = "tunnels";
        t.Cave.SetDefault(9);
        t.Crags.SetDefault(0); // the walls are meant to be even
        t.Solid.SetDefault(1);
        t.Map.SetDefault(MapView.Small);
        t.Steepness.SetDefault(1);
        t.Mist.SetDefault(0);
    }

    private AutoTest? _test;
    private CanvasLayer? _menu;

    public Engine.Screen Screen { get; private set; } = null!;
    private Recorder? _recorder;

    public override void _Ready()
    {
        try
        {
            // After a game, its video memory is released only when the garbage collector gets to it.
            GC.Collect();
            GC.WaitForPendingFinalizers();
            var args = OS.GetCmdlineUserArgs();
            if (args.Contains("bench"))
            {
                Bench.Run();
                SetProcess(false);
                GetTree().Quit();
                return;
            }
            _test = AutoTest.Create(this, args);
            AddChild(Screen = new Engine.Screen(_test == null && !args.Any(a => a.StartsWith("menu=") || a.StartsWith("slots="))));
            if (_test != null && args.Contains("large")) _test.CraftId = Craft.Large;
            if (args.FirstOrDefault(a => a.StartsWith("debug=")) is { } d) AddChild(_recorder = new Recorder(this, d[6..]));
            if (_test != null || args.Any(a => a == "quiet" || a.StartsWith("menu=") || a.StartsWith("slots="))) BeQuiet();
            if (args.FirstOrDefault(a => a.StartsWith("quality=")) is { } q) FixedQuality = Math.Clamp(int.Parse(q[8..]), 0, QualityLevel.All.Length - 1);
            string? id = args.FirstOrDefault(a => a.StartsWith("game="))?[5..];
            if (WithMenu && id == null && _test == null)
            {
                _menu = new CanvasLayer();
                AddChild(_menu);
                _menu.AddChild(new GameMenu([.. Games.Select(g => new MenuLine(g.Name, g.Description, () => Choose(g)))]));
                return;
            }
            id ??= _test?.Game ?? "courier";
            var game = Games.FirstOrDefault(g => g.Rules().Id == id)
                ?? throw new ArgumentException($"Unknown game {id}. Available: {string.Join(", ", Games.Select(g => g.Rules().Id))}");
            if (args.FirstOrDefault(a => a.StartsWith("slots=")) is { } slots) SaveFile.Folder = System.IO.Path.Combine(slots[6..], "saves");
            if (game.Saves && _test == null && !WithMenu)
            {
                ShowStart(game);
                return;
            }
            Run(game, _test == null);
            if (!WithMenu) Hud.HelpForQuitting();
            if (_test != null) Hud.ToggleHelp(); // it would cover the pictures
        }
        catch (Exception e)
        {
            // Without this, a half-initialised scene would log an error every frame.
            GD.PrintErr(e.ToString());
            SetProcess(false);
            GetTree().Quit(1);
        }
    }

    private bool _withStart;

    /// <summary>The saved games of a game, and free flight.</summary>
    private void ShowStart(GameEntry game)
    {
        _withStart = true;
        var lines = new List<MenuLine>();
        for (int i = 1; i <= SaveFile.Slots; i++)
        {
            var file = new SaveFile(game.Rules().Id, i);
            var saved = file.Read();
            Action renew = () => { file.Retire(); _menu!.QueueFree(); ShowStart(game); };
            lines.Add(saved switch
            {
                null => new($"Game {i}", "New game", () => Choose(game, file)),
                { State: SaveState.Good } => new($"Game {i}", $"{saved.Summary}, saved {SaveFile.When(saved.Saved)}", () => Choose(game, file), renew),
                { State: SaveState.OtherVersion } => new($"Game {i}", "Saved by another version of the program", null, renew),
                _ => new($"Game {i}", "This saved game is damaged", null, renew),
            });
        }
        var free = Games.First(g => g.Rules().Id == "explore");
        lines.Add(new(free.Name, free.Description, () => Choose(free)));
        _menu = new CanvasLayer();
        AddChild(_menu);
        _menu.AddChild(new GameMenu([.. lines], "X / Delete: start anew"));
    }

    private static bool WithMenu => OS.GetCmdlineUserArgs().Any(a => a == "menu" || a.StartsWith("menu="));
    private ulong _escape; // when it was last pressed, in milliseconds; 0 for never

    /// <summary>For the menu test.</summary>
    internal bool InMenu => _menu != null;

    /// <summary>Back to the menu by starting afresh.</summary>
    internal void Leave() => Callable.From(() => GetTree().ReloadCurrentScene()).CallDeferred();

    private void Choose(GameEntry game, SaveFile? saves = null)
    {
        _menu!.QueueFree();
        _menu = null;
        Run(game, true, saves);
        if (_withStart) Hud.HelpForStart();
    }

    protected override PilotInput NextInput() => _test is { } t ? t.NextInput() with { CraftId = t.CraftId } : base.NextInput();

    public override void _Process(double delta)
    {
        try
        {
            if (OS.GetCmdlineUserArgs().FirstOrDefault(a => a.StartsWith("menu=")) is { } m) MenuRun.Frame(this, m[5..]);
            if (OS.GetCmdlineUserArgs().FirstOrDefault(a => a.StartsWith("slots=")) is { } s) SlotsRun.Frame(this, s[6..]);
            if (_menu != null) return;
            Advance(delta);
            _recorder?.Frame();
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
        if (_test is { TakesKeys: false }) return;
        if (e is InputEventKey { PhysicalKeycode: Key.Escape, Pressed: true, Echo: false })
        {
            if (_menu != null) GetTree().Quit();
            else if (WithMenu) Leave();
            else if (_escape > 0 && Time.GetTicksMsec() - _escape < 3000)
            {
                if (_withStart) Leave();
                else GetTree().Quit();
            }
            else
            {
                _escape = Time.GetTicksMsec();
                Hud.Say(_withStart ? "Press Esc again to leave" : "Press Esc again to quit");
            }
        }
        else if (_menu == null) base._UnhandledInput(e);
    }
}
