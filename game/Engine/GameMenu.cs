using Godot;

namespace MandelbrotFlyer.Engine;

/// <summary>A line of a <see cref="GameMenu"/>.</summary>
/// <param name="Chosen">Null if it cannot be chosen.</param>
/// <param name="Renew">Starts this line anew, after pressing X or Delete twice.</param>
public sealed record MenuLine(string Name, string Description, Action? Chosen, Action? Renew = null);

/// <summary>Choice at the start. Works with gamepad, keyboard and mouse.</summary>
public partial class GameMenu : ColorRect
{
    private readonly MenuLine[] _lines;
    private readonly string _keys;
    private readonly List<(Button Button, Label Text)> _rows = [];
    private int _sure = -1; // line whose renewal was asked for once

    public GameMenu(MenuLine[] lines, string keys = "") => (_lines, _keys, Color) = (lines, keys, new Color("16222e"));

    public override void _Ready()
    {
        SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect);
        var center = new CenterContainer();
        AddChild(center);
        center.SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect);
        var box = new VBoxContainer();
        box.AddThemeConstantOverride("separation", 7);
        center.AddChild(box);
        box.AddChild(Text("Mandelbrot Flyer", 44, Colors.White));
        box.AddChild(new Control { CustomMinimumSize = new Vector2(0, 8) });
        foreach (var line in _lines)
        {
            var b = new Button { Text = line.Name, CustomMinimumSize = new Vector2(480, 50) };
            b.AddThemeFontSizeOverride("font_size", 24);
            b.Pressed += () => line.Chosen?.Invoke();
            b.FocusEntered += Forget;
            box.AddChild(b);
            var text = Text(line.Description, 16, Pale);
            box.AddChild(text);
            _rows.Add((b, text));
        }
        box.AddChild(new Control { CustomMinimumSize = new Vector2(0, 8) });
        box.AddChild(Text("D-pad and A, arrows and Enter, or mouse" + (_keys != "" ? "      " + _keys : "") + "      Esc: quit", 14, new Color("7d93a6")));
        if (_rows.Count > 0) _rows[0].Button.GrabFocus();
    }

    private static readonly Color Pale = new("a9bccd");

    private void Forget()
    {
        if (_sure < 0) return;
        _rows[_sure].Text.Text = _lines[_sure].Description;
        _rows[_sure].Text.AddThemeColorOverride("font_color", Pale);
        _sure = -1;
    }

    /// <summary>Godot's own "accept" action covers the keyboard only.</summary>
    public override void _Input(InputEvent e)
    {
        int at = _rows.FindIndex(r => r.Button == GetViewport().GuiGetFocusOwner());
        if (at < 0) return;
        if (e is InputEventJoypadButton { ButtonIndex: JoyButton.A, Pressed: true })
        {
            GetViewport().SetInputAsHandled();
            _rows[at].Button.EmitSignal(BaseButton.SignalName.Pressed);
        }
        else if (e is InputEventJoypadButton { ButtonIndex: JoyButton.X, Pressed: true } or InputEventKey { PhysicalKeycode: Key.Delete, Pressed: true, Echo: false } && _lines[at].Renew is { } renew)
        {
            GetViewport().SetInputAsHandled();
            if (_sure == at)
            {
                renew();
                return;
            }
            _sure = at;
            _rows[at].Text.Text = "Start anew here? X / Delete again";
            _rows[at].Text.AddThemeColorOverride("font_color", new Color("ffb35c"));
        }
    }

    private static Label Text(string text, int size, Color color)
    {
        var l = new Label { Text = text, HorizontalAlignment = HorizontalAlignment.Center };
        l.AddThemeFontSizeOverride("font_size", size);
        l.AddThemeColorOverride("font_color", color);
        return l;
    }
}
