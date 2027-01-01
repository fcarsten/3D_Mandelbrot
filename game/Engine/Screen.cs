using Godot;

namespace MandelbrotFlyer.Engine;

/// <summary>
/// Full screen or window, changed with Alt+Enter and remembered. The packaged program starts in full screen, during development it
/// starts in a window.
/// </summary>
public partial class Screen(bool remember) : Node
{
    private const string File = "user://screen.cfg";

    public override void _Ready()
    {
        if (!remember) return;
        var f = new ConfigFile();
        f.Load(File);
        bool full = f.GetValue("screen", "full", OS.HasFeature("template")).AsBool();
        if (full != Full) Set(full);
    }

    public bool Full => GetWindow().Mode is Window.ModeEnum.Fullscreen or Window.ModeEnum.ExclusiveFullscreen;

    private void Set(bool full) => GetWindow().Mode = full ? Window.ModeEnum.Fullscreen : Window.ModeEnum.Windowed;

    /// <summary>Comes before the game, for which Enter alone has a meaning.</summary>
    public override void _Input(InputEvent e)
    {
        if (e is not InputEventKey { PhysicalKeycode: Key.Enter or Key.KpEnter, AltPressed: true, Pressed: true } key) return;
        GetViewport().SetInputAsHandled();
        if (key.Echo) return;
        bool full = !Full;
        Set(full);
        if (!remember) return;
        var f = new ConfigFile();
        f.SetValue("screen", "full", full);
        f.Save(File);
    }
}
