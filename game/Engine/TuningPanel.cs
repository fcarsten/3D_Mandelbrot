using Godot;

namespace MandelbrotFlyer.Engine;

/// <summary>
/// Mouse-operated sliders. Nothing takes keyboard or gamepad focus, so flying still works. In windows that are too small for all of them,
/// the sliders scroll, while the quality above and the buttons below stay in place.
/// </summary>
public partial class TuningPanel : PanelContainer
{
    private readonly Tuning _tuning;
    private readonly Quality _quality;
    private readonly Action _changed;
    private readonly ScrollContainer _scroll = new() { HorizontalScrollMode = ScrollContainer.ScrollMode.Disabled, FocusMode = FocusModeEnum.None };
    private readonly VBoxContainer _sliders = new() { SizeFlagsHorizontal = SizeFlags.ExpandFill };
    private readonly List<Action> _refresh = [], _values = [];

    public TuningPanel(Tuning tuning, Quality quality, Action changed) => (_tuning, _quality, _changed) = (tuning, quality, changed);

    public override void _Ready()
    {
        AddThemeStyleboxOverride("panel", new StyleBoxFlat { BgColor = new Color(0.09f, 0.10f, 0.11f, 0.88f) }); // the flight data may lie behind it
        var margin = new MarginContainer();
        foreach (var side in (string[])["left", "right", "top", "bottom"])
            margin.AddThemeConstantOverride($"margin_{side}", 12);
        AddChild(margin);
        var box = new VBoxContainer();
        margin.AddChild(box);
        box.AddChild(_scroll);
        _scroll.AddChild(_sliders);
        foreach (var s in _tuning.Sliders.Where(s => !s.Locked)) _sliders.AddChild(Row(s, _changed, _values));

        var look = new OptionButton { FocusMode = FocusModeEnum.None };
        foreach (var l in Look.All) look.AddItem(l.Name);
        look.ItemSelected += i => { _tuning.Look = (int)i; _changed(); };
        _refresh.Add(() => look.Selected = _tuning.Look);
        box.AddChild(look);

        var quality = new OptionButton { FocusMode = FocusModeEnum.None };
        quality.AddItem("");
        foreach (var l in QualityLevel.All) quality.AddItem("Quality: " + l.Name.ToLowerInvariant());
        quality.ItemSelected += i => { _quality.Choice = (int)i - 1; Refresh(); };
        _refresh.Add(() =>
        {
            quality.SetItemText(0, $"Quality: automatic ({_quality.Level.Name.ToLowerInvariant()})");
            quality.Selected = _quality.Choice + 1;
        });
        box.AddChild(quality);
        box.MoveChild(quality, 0); // within reach in small windows, too

        var ridge = new CheckBox { Text = "Ridge mode", Visible = !_tuning.LandLocked, FocusMode = FocusModeEnum.None };
        ridge.Toggled += _ => { _tuning.SwitchRidge(); _changed(); };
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
        GetViewport().SizeChanged += Fit;
        _sliders.MinimumSizeChanged += Fit;
        Fit();
    }

    public override void _ExitTree() => GetViewport().SizeChanged -= Fit;

    /// <summary>As high as the sliders, but not higher than the window allows.</summary>
    private void Fit()
    {
        var all = _sliders.GetCombinedMinimumSize();
        float others = GetCombinedMinimumSize().Y - _scroll.GetCombinedMinimumSize().Y;
        float room = Math.Max(GetViewportRect().Size.Y - 2 * Position.Y - others, 80);
        bool scrolls = all.Y > room;
        _scroll.CustomMinimumSize = new Vector2(all.X + (scrolls ? _scroll.GetVScrollBar().GetCombinedMinimumSize().X + 6 : 0), Math.Min(all.Y, room));
        Size = Vector2.Zero; // as small as the content allows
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

    /// <param name="values">Gets what shows a new value.</param>
    internal static HBoxContainer Row(Tuning.Slider s, Action changed, List<Action> values)
    {
        var row = new HBoxContainer();
        row.AddChild(new Label { Text = s.Name, CustomMinimumSize = new Vector2(130, 0) });
        var slider = new HSlider
        {
            MinValue = s.Min, MaxValue = s.Max, Step = s.Step, FocusMode = FocusModeEnum.None,
            CustomMinimumSize = new Vector2(170, 0), SizeFlagsVertical = SizeFlags.ShrinkCenter,
            Scrollable = false, // the wheel moves the list, not the values
        };
        var value = new Label { CustomMinimumSize = new Vector2(45, 0) };
        slider.ValueChanged += v => { s.Value = v; changed(); };
        values.Add(() => { slider.SetValueNoSignal(s.Value); value.Text = s.Value.ToString("0.##"); });
        row.AddChild(slider);
        row.AddChild(value);
        return row;
    }
}
