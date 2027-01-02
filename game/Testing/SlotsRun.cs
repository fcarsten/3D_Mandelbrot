using Godot;
using Mandel.Games;

namespace MandelbrotFlyer.Testing;

/// <summary>
/// "slots=&lt;folder&gt;": the start with saved games, in a folder of its own. Starts a new game with a gamepad, chooses a contract, leaves with Esc, goes on with
/// the saved game, leaves again and starts anew. Each time the scene starts afresh, so the state is static.
/// </summary>
public static class SlotsRun
{
    private static int _round, _frame;
    private static float _credits;

    public static void Frame(Main main, string folder)
    {
        _frame++;
        if (main.InMenu)
        {
            if (_frame == 20) main.GetViewport().GetTexture().GetImage().SavePng($"{folder}/start{_round}.png");
            if (_round == 2 && _frame is 30 or 40) Press(JoyButton.X);
            if (_round == 2 && _frame == 35) main.GetViewport().GetTexture().GetImage().SavePng($"{folder}/sure.png");
            if (_frame == 60) Press(JoyButton.A);
            if (_frame == 300) End(main, false, "nothing starts");
            return;
        }
        if (_frame < 400) _frame = 400; // the game runs
        var game = (Courier)main.World.Game;
        var c = game.Find(main.Me.Id)!;
        switch (_round, _frame)
        {
            case (0 or 2, 480):
                Check(main, c is { OnPad: true, Plan: Plan.None } && c.Credits <= Courier.FirstCredits && main.Saves?.Read() != null, "a new game is on the pad and saved");
                break;
            case (0, 490): Press(JoyButton.A); break; // the light list
            case (0, 520):
                Check(main, c is { Plan: Plan.Light, Duties.Count: 2 }, "a contract is chosen");
                main.GetViewport().GetTexture().GetImage().SavePng($"{folder}/chosen.png");
                c.Credits = _credits = 777;
                break;
            case (1, 480):
                Check(main, c is { OnPad: true, Plan: Plan.Light, Duties.Count: 2 } && Math.Abs(c.Credits - _credits) < 1, $"the saved game goes on, credits {c.Credits:0}");
                break;
            case (_, 540): Press(Key.Escape); break;
            case (_, 560):
                if (_round == 2) End(main, true, "started anew");
                else Press(Key.Escape);
                _round++;
                _frame = 0;
                break;
        }
    }

    private static void Check(Main main, bool ok, string what)
    {
        if (ok) GD.Print($"ok   {what}");
        else End(main, false, what);
    }

    private static void End(Main main, bool ok, string what)
    {
        GD.Print($"{(ok ? "ok  " : "FAIL")} {what}");
        main.GetTree().Quit(ok ? 0 : 1);
    }

    private static void Press(JoyButton button)
    {
        foreach (bool down in (bool[])[true, false]) Input.ParseInputEvent(new InputEventJoypadButton { ButtonIndex = button, Pressed = down });
    }

    private static void Press(Key key)
    {
        foreach (bool down in (bool[])[true, false]) Input.ParseInputEvent(new InputEventKey { PhysicalKeycode = key, Pressed = down });
    }
}
