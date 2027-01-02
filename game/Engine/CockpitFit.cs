using Godot;
using Slider = MandelbrotFlyer.Engine.Tuning.Slider;

namespace MandelbrotFlyer.Engine;

/// <summary>
/// Moves eyes and instrument panel in the cockpit away from their built-in places, to find out what suits the pilot.
/// Once good values are known, they go into <see cref="LargeDragonfly"/>, and <see cref="Base"/> changes. Lengths are in centimetres.
/// </summary>
public sealed class CockpitFit
{
    /// <summary>Tests use another one.</summary>
    public string File { get; set; } = "user://cockpit.cfg";

    /// <summary>Number of the built-in places. Values saved for other ones are ignored, as they would be added twice.</summary>
    private const int Base = 2;

    private bool _remember;

    public readonly Slider Pitch = new("View: up", -40, 40, 0.5, 0), Turn = new("View: right", -40, 40, 0.5, 0), Angle = new("View: wide", 50, 90, 1, 65),
        EyeRight = new("Eyes: right", -25, 25, 0.5, 0), EyeUp = new("Eyes: up", -25, 25, 0.5, 0), EyeBack = new("Eyes: back", -25, 25, 0.5, 0),
        PanelRight = new("Panel: right", -40, 40, 0.5, 0), PanelUp = new("Panel: up", -30, 30, 0.5, 0), PanelBack = new("Panel: closer", -20, 40, 0.5, 0),
        PanelTilt = new("Panel: tilt", -45, 45, 1, 0), PanelTurn = new("Panel: to pilot", -45, 45, 1, 0), PanelSize = new("Panel: size %", 50, 150, 1, 100);

    public Slider[] Sliders => [Pitch, Turn, Angle, EyeRight, EyeUp, EyeBack, PanelRight, PanelUp, PanelBack, PanelTilt, PanelTurn, PanelSize];

    private static Vector3 Metres(Slider right, Slider up, Slider back) => new Vector3((float)right.Value, (float)up.Value, (float)back.Value) / 100;

    /// <summary>Of the eyes, in metres.</summary>
    public Vector3 EyeShift => Metres(EyeRight, EyeUp, EyeBack);

    /// <param name="usual">Built-in place, in units of the model.</param>
    /// <param name="size">Of one such unit in metres.</param>
    public Transform3D Panel(Transform3D usual, float size) => new(
        usual.Basis * Basis.FromEuler(new Vector3(Mathf.DegToRad(-(float)PanelTilt.Value), Mathf.DegToRad(-(float)PanelTurn.Value), 0)) * Basis.FromScale(Vector3.One * (float)PanelSize.Value / 100),
        usual.Origin + Metres(PanelRight, PanelUp, PanelBack) / size);

    public void Load()
    {
        _remember = true;
        var f = new ConfigFile();
        if (f.Load(File) != Error.Ok || f.GetValue("cockpit", "Base", 1).AsInt32() != Base) return;
        foreach (var s in Sliders) s.Value = Math.Clamp(f.GetValue("cockpit", s.Name, s.Default).AsDouble(), s.Min, s.Max);
    }

    /// <param name="looking">Where the pilot looks up or down with the stick, in radians, which adds to the angle set here.</param>
    public void Save(float looking)
    {
        if (!_remember) return;
        var f = new ConfigFile();
        f.SetValue("cockpit", "Base", Base);
        foreach (var s in Sliders) f.SetValue("cockpit", s.Name, s.Value);
        f.SetValue("cockpit", "Looking up with the stick", Math.Round(Mathf.RadToDeg(looking), 1));
        f.Save(File);
    }
}

/// <summary>Sliders for <see cref="CockpitFit"/>. Every change is saved after a moment.</summary>
public partial class FittingPanel(CockpitFit fit, Pilot pilot) : PanelContainer
{
    private readonly List<Action> _values = [];
    private double _wait;

    public override void _Ready()
    {
        AddThemeStyleboxOverride("panel", new StyleBoxFlat
        {
            BgColor = new Color(0.09f, 0.10f, 0.11f, 0.88f), ContentMarginLeft = 12, ContentMarginRight = 12, ContentMarginTop = 10, ContentMarginBottom = 10,
        });
        var box = new VBoxContainer();
        AddChild(box);
        box.AddChild(new Label { Text = "Cockpit, in cm and degrees (F4 closes)" });
        foreach (var s in fit.Sliders) box.AddChild(TuningPanel.Row(s, Changed, _values));
        var reset = new Button { Text = "Reset", FocusMode = FocusModeEnum.None };
        reset.Pressed += () =>
        {
            foreach (var s in fit.Sliders) s.Value = s.Default;
            Changed();
        };
        box.AddChild(reset);
        Refresh();
    }

    public void Refresh()
    {
        foreach (var v in _values) v();
    }

    private void Changed()
    {
        Refresh();
        _wait = 0.5;
    }

    public override void _Process(double delta)
    {
        if (_wait > 0 && (_wait -= delta) <= 0) fit.Save(pilot.Pitch);
    }

    public override void _ExitTree()
    {
        if (_wait > 0) fit.Save(pilot.Pitch);
    }
}
