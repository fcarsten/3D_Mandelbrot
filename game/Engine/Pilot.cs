using Godot;
using Mandel.Engine;

namespace MandelbrotFlyer.Engine;

/// <summary>
/// Turns gamepad, keyboard and mouse into <see cref="PilotInput"/>. The view direction is applied at once,
/// not at the next tick, so turning feels immediate.
/// </summary>
public partial class Pilot : Node
{
    private const string File = "user://pilot.cfg";
    private float _heading, _pitch;
    private byte _style, _craft;
    private Buttons _pressed; // since the last tick
    private bool _remember;

    public float Heading => _heading;
    public float Pitch => _pitch;
    public bool Cockpit { get; set; }

    /// <summary>Passes through the walls of tunnels, for testing. Not remembered.</summary>
    public bool Ghost { get; set; }

    /// <summary>False if the game decides about the style.</summary>
    public bool CanChooseStyle { get; set; } = true;

    /// <summary>False if the game decides about the craft. Otherwise its button replaces <see cref="Buttons.Special"/> on the gamepad.</summary>
    public bool CanChooseCraft { get; set; }

    /// <summary>While a <see cref="ChoicePanel"/> is open: D-pad or arrows up and down select, and A accepts.</summary>
    public bool Choosing { get; set; }

    /// <summary>Reads the player's preferences, and saves later changes.</summary>
    public void LoadPreferences()
    {
        _remember = true;
        var f = new ConfigFile();
        if (f.Load(File) != Error.Ok) return;
        _style = (byte)Math.Clamp(f.GetValue("pilot", "style", 0).AsInt32(), 0, FlightStyle.Choices - 1);
        _craft = (byte)Math.Clamp(f.GetValue("pilot", "craft", 0).AsInt32(), 0, Craft.All.Length - 1);
        Cockpit = f.GetValue("pilot", "cockpit", false).AsBool();
    }

    private void SavePreferences()
    {
        if (!_remember) return;
        var f = new ConfigFile();
        f.SetValue("pilot", "style", _style);
        f.SetValue("pilot", "craft", _craft);
        f.SetValue("pilot", "cockpit", Cockpit);
        f.Save(File);
    }

    /// <summary>Looks in a direction chosen by the game or a test.</summary>
    public void Face(float heading, float pitch) => (_heading, _pitch) = (heading, pitch);

    public override void _UnhandledInput(InputEvent e)
    {
        if (e is InputEventMouseMotion m && Input.IsMouseButtonPressed(MouseButton.Right))
            Turn(-m.Relative.X * 0.003f, -m.Relative.Y * 0.003f);
        if (!e.IsPressed() || e.IsEcho()) return;
        Key key = e is InputEventKey k ? k.PhysicalKeycode : Key.None;
        JoyButton button = e is InputEventJoypadButton b ? b.ButtonIndex : JoyButton.Invalid;
        switch (key, button)
        {
            case (Key.Down, _) or (_, JoyButton.DpadDown) when Choosing: _pressed |= Buttons.Next; break;
            case (Key.Up, _) or (_, JoyButton.DpadUp) when Choosing: _pressed |= Buttons.Previous; break;
            case (_, JoyButton.A) when Choosing: _pressed |= Buttons.Action; break;
            case (Key.Period, _) or (_, JoyButton.DpadRight): _pressed |= Buttons.Next; break;
            case (Key.Comma, _) or (_, JoyButton.DpadLeft): _pressed |= Buttons.Previous; break;
            case (Key.Enter, _) or (_, JoyButton.Back): _pressed |= Buttons.Action; break;
            case (Key.V, _) or (_, JoyButton.Y) when CanChooseCraft:
                _craft = (byte)((_craft + 1) % Craft.All.Length);
                SavePreferences();
                break;
            case (Key.Space, _) or (_, JoyButton.Y): _pressed |= Buttons.Special; break;
            case (Key.F, _) or (_, JoyButton.A) when CanChooseStyle:
                _style = (byte)((_style + 1) % FlightStyle.Choices);
                SavePreferences();
                break;
            case (Key.C, _) or (_, JoyButton.B):
                Cockpit = !Cockpit;
                SavePreferences();
                break;
        }
    }

    private void Turn(float heading, float pitch)
    {
        _heading = Mathf.Wrap(_heading + heading, -Mathf.Pi, Mathf.Pi);
        _pitch = Math.Clamp(_pitch + pitch, -1.5f, 1.5f);
    }

    /// <summary>Applies the look controls. Call once per frame.</summary>
    /// <param name="turnSpeed">Radians per second at full stick.</param>
    public void Look(double delta, float turnSpeed)
    {
        var look = Stick(JoyAxis.RightX, JoyAxis.RightY)
            + new Vector2(Held(Key.Right) - Held(Key.Left), Choosing ? 0 : Held(Key.Down) - Held(Key.Up));
        float speed = turnSpeed * (float)Math.Min(delta, 0.05);
        Turn(-look.X * speed, -look.Y * speed);
    }

    /// <summary>Input for the next tick. Each button press is reported exactly once.</summary>
    public PilotInput Take()
    {
        var move = Stick(JoyAxis.LeftX, JoyAxis.LeftY) + new Vector2(Held(Key.D) - Held(Key.A), Held(Key.S) - Held(Key.W));
        float climb = Input.GetJoyAxis(0, JoyAxis.TriggerRight) - Input.GetJoyAxis(0, JoyAxis.TriggerLeft) + Held(Key.E) - Held(Key.Q);
        float zoom = Held(Key.X, JoyButton.RightShoulder) - Held(Key.Z, JoyButton.LeftShoulder);
        var buttons = _pressed | (Held(Key.Shift, JoyButton.LeftStick) > 0 ? Buttons.Boost : 0) | (Ghost ? Buttons.Ghost : 0);
        _pressed = 0;
        return new PilotInput(-move.Y, move.X, Math.Abs(climb) < 0.05f ? 0 : climb, zoom, _heading, _pitch, _style, buttons, _craft);
    }

    private static float Held(Key key, JoyButton button = JoyButton.Invalid) =>
        Input.IsPhysicalKeyPressed(key) || button != JoyButton.Invalid && Input.IsJoyButtonPressed(0, button) ? 1 : 0;

    private static Vector2 Stick(JoyAxis x, JoyAxis y)
    {
        var v = new Vector2(Input.GetJoyAxis(0, x), Input.GetJoyAxis(0, y));
        float length = v.Length();
        if (length < 0.15f) return Vector2.Zero;
        float scaled = Math.Min((length - 0.15f) / 0.85f, 1);
        return v / length * scaled * scaled; // finer control near the centre
    }
}
