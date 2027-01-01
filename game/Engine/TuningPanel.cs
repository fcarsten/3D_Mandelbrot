using Godot;

namespace MandelbrotFlyer.Engine;

/// <summary>Mouse-operated sliders. Nothing takes keyboard or gamepad focus, so flying still works.</summary>
public partial class TuningPanel : PanelContainer
{
    private readonly Tuning _tuning;
    private readonly Action _changed;
    private readonly List<Action> _refresh = [], _values = [];

    public TuningPanel(Tuning tuning, Action changed) => (_tuning, _changed) = (tuning, changed);

    public override void _Ready()
    {
        var margin = new MarginContainer();
        foreach (var side in (string[])["left", "right", "top", "bottom"])
            margin.AddThemeConstantOverride($"margin_{side}", 12);
        AddChild(margin);
        var box = new VBoxContainer();
        margin.AddChild(box);
        foreach (var s in _tuning.Sliders) box.AddChild(Row(s));

        var look = new OptionButton { FocusMode = FocusModeEnum.None };
        foreach (var l in Look.All) look.AddItem(l.Name);
        look.ItemSelected += i => { _tuning.Look = (int)i; _changed(); };
        _refresh.Add(() => look.Selected = _tuning.Look);
        box.AddChild(look);

        var ridge = new CheckBox { Text = "Ridge mode", FocusMode = FocusModeEnum.None };
        ridge.Toggled += on => { _tuning.Ridge = on; _changed(); };
        _refresh.Add(() => ridge.SetPressedNoSignal(_tuning.Ridge));
        box.AddChild(ridge);

        var buttons = new HBoxContainer();
        box.AddChild(buttons);
        var save = new Button { Text = "Save", FocusMode = FocusModeEnum.None };
        save.Pressed += () => save.Text = _tuning.Save() == Error.Ok ? "Saved" : "Save failed";
        buttons.AddChild(save);
        _refresh.Add(() => save.Text = "Save");
        var reset = new Button { Text = "Reset", FocusMode = FocusModeEnum.None };
        reset.Pressed += () => { _tuning.Reset(); _changed(); };
        buttons.AddChild(reset);
        Refresh();
    }

    public void Refresh()
    {
        foreach (var r in _refresh) r();
        RefreshValues();
    }

    /// <summary>Only the sliders, for values that change by themselves.</summary>
    public void RefreshValues()
    {
        foreach (var r in _values) r();
    }

    private HBoxContainer Row(Tuning.Slider s)
    {
        var row = new HBoxContainer();
        row.AddChild(new Label { Text = s.Name, CustomMinimumSize = new Vector2(130, 0) });
        var slider = new HSlider
        {
            MinValue = s.Min, MaxValue = s.Max, Step = s.Step, FocusMode = FocusModeEnum.None,
            CustomMinimumSize = new Vector2(170, 0), SizeFlagsVertical = SizeFlags.ShrinkCenter,
        };
        var value = new Label { CustomMinimumSize = new Vector2(45, 0) };
        slider.ValueChanged += v => { s.Value = v; _changed(); };
        _values.Add(() => { slider.SetValueNoSignal(s.Value); value.Text = s.Value.ToString("0.##"); });
        row.AddChild(slider);
        row.AddChild(value);
        return row;
    }
}
