using Godot;

namespace MandelbrotFlyer.Engine;

/// <summary>Choice of a game at the start. Works with gamepad, keyboard and mouse.</summary>
public partial class GameMenu : ColorRect
{
    private readonly GameEntry[] _games;
    private readonly Action<GameEntry> _chosen;

    public GameMenu(GameEntry[] games, Action<GameEntry> chosen) => (_games, _chosen, Color) = (games, chosen, new Color("16222e"));

    public override void _Ready()
    {
        SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect);
        var center = new CenterContainer();
        AddChild(center);
        center.SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect);
        var box = new VBoxContainer();
        box.AddThemeConstantOverride("separation", 14);
        center.AddChild(box);
        box.AddChild(Text("Mandelbrot Flyer", 44, Colors.White));
        box.AddChild(new Control { CustomMinimumSize = new Vector2(0, 16) });
        Button? first = null;
        foreach (var g in _games)
        {
            var b = new Button { Text = g.Name, CustomMinimumSize = new Vector2(420, 56) };
            b.AddThemeFontSizeOverride("font_size", 24);
            b.Pressed += () => _chosen(g);
            box.AddChild(b);
            box.AddChild(Text(g.Description, 16, new Color("a9bccd")));
            first ??= b;
        }
        box.AddChild(new Control { CustomMinimumSize = new Vector2(0, 16) });
        box.AddChild(Text("D-pad and A, arrows and Enter, or mouse      Esc: quit", 14, new Color("7d93a6")));
        first?.GrabFocus();
    }

    /// <summary>Godot's own "accept" action covers the keyboard only.</summary>
    public override void _Input(InputEvent e)
    {
        if (e is not InputEventJoypadButton { ButtonIndex: JoyButton.A, Pressed: true } || GetViewport().GuiGetFocusOwner() is not Button b) return;
        GetViewport().SetInputAsHandled();
        b.EmitSignal(BaseButton.SignalName.Pressed);
    }

    private static Label Text(string text, int size, Color color)
    {
        var l = new Label { Text = text, HorizontalAlignment = HorizontalAlignment.Center };
        l.AddThemeFontSizeOverride("font_size", size);
        l.AddThemeColorOverride("font_color", color);
        return l;
    }
}
