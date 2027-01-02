using Godot;
using Mandel.Core;
using Mandel.Engine;

namespace MandelbrotFlyer.Engine;

/// <summary>Flight display. Games add text lines and markers through their <see cref="GameView"/>.</summary>
public partial class Hud : Control
{
    private const string Help = """
        Left stick   WASD    fly
        Right stick  arrows  look (or right mouse)
        LT RT        Q E     down, up; down at the ground: land
        LB RB        Z X     zoom out, in
        L3           Shift   boost
        A            F       calm / sport
        B            C       chase / cockpit
        X            Tab     sliders
        Y            Space   special, see top
                     R       ridge / valley
                     M       sound on / off
                     T       hold: time flies
        D-pad up     N       map: off, small, large
        D-pad down   L       colours
        Start        H       hide or show this
        R3           F12     picture
        hold R3      F11     video: start, end
                     U       hide all displays
                     F3      debug display
                     F4      fit the cockpit
                     Alt Enter  full screen / window
                     Esc     menu
        """;

    private readonly record struct Marker(Vector3 At, string Text, Color Color);

    private readonly Label _flight = Text(20), _game = Text(20), _status = Text(18), _hint = Text(14), _message = Text(26), _help = Text(14, Help);
    private readonly List<Marker> _markers = [];
    private (string Name, float Share, float? Goal, Color Color)? _gauge;
    /// <summary>Time of day, empty if it does not matter.</summary>
    public string Clock { get; set; } = "";

    private (string Text, bool Urgent, string Sign, Color Color)? _warning;
    private double _warningTime;

    /// <summary>Shows warnings at the lower edge, while something else covers the middle.</summary>
    public bool LowWarning { get; set; }
    private float _messageOffset;
    private double _messageTime, _helpTime = 20;

    /// <summary>Adds what exists only in tunnels.</summary>
    public void HelpForTunnels() => _help.Text = _help.Text
        .Replace("R3           F12", "             F12").Replace("hold R3      F11", "             F11")
        .Replace("D-pad up ", "R3           G       walls on / off\nD-pad up ");

    /// <summary>Without a menu to go back to.</summary>
    public void HelpForQuitting() => _help.Text = _help.Text.Replace("Esc     menu", "Esc     twice: quit");

    /// <summary>With a choice of saved games at the start.</summary>
    public void HelpForStart() => _help.Text = _help.Text.Replace("Esc     menu", "Esc     twice: start");

    /// <summary>For games in which the pilot chooses the craft.</summary>
    public void HelpForCraft() => _help.Text = _help.Text.Replace("Y            Space   special, see top", "Y            V       small / large dragonfly");

    /// <summary>For games in which the time of day is part of the rules.</summary>
    public void HelpForLockedTime() => _help.Text = string.Join('\n', _help.Text.Split('\n').Where(l => !l.Contains("time flies")));

    /// <summary>For games in which the shape of the land is fixed.</summary>
    public void HelpForLockedLand() => _help.Text = string.Join('\n', _help.Text.Split('\n').Where(l => !l.Contains("ridge / valley")));

    /// <summary>Leaves out controls that have no use on the ground.</summary>
    public void HelpForGround() => _help.Text = string.Join('\n',
        _help.Text.Split('\n').Where(l => !l.StartsWith("LT RT") && !l.StartsWith("A ") && !l.StartsWith("Y "))).Replace("   fly", "   move");

    /// <summary>The help also disappears by itself some time after the start.</summary>
    public void ToggleHelp() => (_help.Visible, _helpTime) = (!_help.Visible, double.PositiveInfinity);

    public override void _Ready()
    {
        SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect);
        MouseFilter = MouseFilterEnum.Ignore;
        Place(_flight, LayoutPreset.BottomLeft, HorizontalAlignment.Left);
        Place(_game, LayoutPreset.CenterTop, HorizontalAlignment.Center);
        Place(_status, LayoutPreset.CenterTop, HorizontalAlignment.Center);
        _status.OffsetTop += 88; // below the bar
        _status.OffsetBottom += 88;
        Place(_hint, LayoutPreset.CenterBottom, HorizontalAlignment.Center);
        Place(_message, LayoutPreset.Center, HorizontalAlignment.Center);
        Place(_help, LayoutPreset.BottomRight, HorizontalAlignment.Left);
        _help.AddThemeFontOverride("font", new SystemFont { FontNames = ["Consolas", "monospace"] });
        PlaceMessages(0.5f, -190);
    }

    /// <summary>Moves the messages out of the way of something else.</summary>
    /// <param name="share">Height in the picture, from 0 at the top to 1.</param>
    public void PlaceMessages(float share, float offset)
    {
        if (_message.AnchorTop == share && _messageOffset == offset) return;
        _message.AnchorTop = _message.AnchorBottom = share;
        _message.OffsetTop += offset - _messageOffset;
        _message.OffsetBottom += offset - _messageOffset;
        _messageOffset = offset;
    }

    private void Place(Label l, LayoutPreset where, HorizontalAlignment align)
    {
        AddChild(l);
        l.HorizontalAlignment = align;
        l.SetAnchorsAndOffsetsPreset(where, LayoutPresetMode.Minsize, 18);
        l.GrowHorizontal = where == LayoutPreset.BottomLeft ? GrowDirection.End
            : where == LayoutPreset.BottomRight ? GrowDirection.Begin : GrowDirection.Both;
        l.GrowVertical = where == LayoutPreset.CenterTop ? GrowDirection.End
            : where == LayoutPreset.Center ? GrowDirection.Both : GrowDirection.Begin;
    }

    private static Label Text(int size, string text = "")
    {
        var l = new Label { Text = text, MouseFilter = MouseFilterEnum.Ignore };
        l.AddThemeFontSizeOverride("font_size", size);
        l.AddThemeColorOverride("font_shadow_color", new Color(0, 0, 0, 0.75f));
        l.AddThemeConstantOverride("shadow_outline_size", 4);
        return l;
    }

    /// <summary>Shows a message for a few seconds.</summary>
    public void Say(string text, double seconds = 3) => (_message.Text, _messageTime) = (text, seconds);

    /// <summary>Marks a position for this frame. Outside the picture, an arrow at the edge points to it.</summary>
    public void Mark(Vector3 at, string text, Color color) => _markers.Add(new Marker(at, text, color));

    /// <summary>What is marked in this frame.</summary>
    public IEnumerable<(Vector3 At, Color Color)> Marks => _markers.Select(m => (m.At, m.Color));

    /// <summary>Starts a frame: removes the markers and shows the flight data.</summary>
    /// <param name="surface">Surface height below the drone.</param>
    /// <param name="ghost">Whether the drone passes through walls.</param>
    public void Begin(in DroneState s, float surface, bool ghost, double delta)
    {
        _markers.Clear();
        _warning = null;
        _warningTime = (_warningTime + delta) % 1000;
        _messageTime -= delta;
        if (_helpTime > 0 && double.IsFinite(_helpTime)) // not chosen by the player
        {
            if (!LowWarning) _helpTime -= delta; // waits while something covers the middle
            _help.Visible = _helpTime > 0 && !LowWarning;
        }
        if (_messageTime <= 0) _message.Text = "";
        string stop = s.ZoomStop switch
        {
            ZoomStop.Deepest => "deepest zoom reached",
            ZoomStop.NothingFiner => "nothing finer here, fly to a coast",
            ZoomStop.NotAllowed => "cannot zoom here",
            _ => "",
        };
        if (stop == "") stop = s.LandingStop switch
        {
            LandingStop.Water => "cannot land on water",
            LandingStop.TooSteep => "too steep to land",
            _ => "",
        };
        if (stop != "") Say(stop, 0.5);
        double zoom = 3 / s.View.Width;
        _flight.Text = $"{FlightStyle.All[s.Style].Name}{(s.Phase switch { FlightPhase.Landing => ", landing", FlightPhase.Landed => ", landed", _ => "" })}\n"
            + $"Speed {s.Velocity.Length():0} m/s\nHeight {Math.Max(0, s.Y - surface):0} m\n"
            + $"Zoom {(zoom < 1e5 ? $"{zoom:#,0.#}x" : $"10^{Math.Log10(zoom):0.0}x")}" + (Clock != "" ? $"\nTime {Clock}" : "") + (ghost ? "\nWalls off" : "");
        QueueRedraw();
    }

    /// <summary>Text at the top, for example what to do next.</summary>
    public void SetGameText(string text) => _game.Text = text;

    /// <summary>Text below the bar at the top, for example about a task.</summary>
    public void SetStatus(string text, Color color) => (_status.Text, _status.Modulate) = (text, color);

    /// <summary>Small text at the bottom about the controls of the game.</summary>
    public void SetHint(string text) => _hint.Text = text;

    /// <summary>Warns of a danger in this frame, with a triangle in the lower half of the picture.</summary>
    /// <param name="urgent">Red and blinking instead of yellow.</param>
    public void Warn(string text, bool urgent, string sign = "!", Color? color = null) => _warning = (text, urgent, sign, color ?? (urgent ? Urgent : Caution));

    public static readonly Color Caution = new("ffcc33"), Urgent = new("ff4030");

    /// <summary>A triangle with an exclamation mark or a number, the same sign for danger everywhere.</summary>
    public static void DrawDanger(Control on, Vector2 at, float size, Color color, string sign = "!", float strength = 1)
    {
        Vector2[] corners = [at + new Vector2(0, -size), at + new Vector2(size, size * 0.75f), at + new Vector2(-size, size * 0.75f)];
        var dark = new Color(0.08f, 0.06f, 0.05f, strength);
        on.DrawColoredPolygon(corners, new Color(color, strength));
        on.DrawPolyline([.. corners, corners[0], corners[1]], dark, Math.Max(1.5f, size * 0.14f), true);
        if (sign != "!")
        {
            int letters = Math.Max(8, (int)(size * 1.25f));
            on.DrawString(on.GetThemeDefaultFont(), at + new Vector2(-size, size * 0.62f), sign, HorizontalAlignment.Center, 2 * size, letters, dark);
            return;
        }
        on.DrawLine(at + new Vector2(0, -size * 0.4f), at + new Vector2(0, size * 0.2f), dark, size * 0.2f);
        on.DrawCircle(at + new Vector2(0, size * 0.47f), size * 0.12f, dark);
    }

    /// <summary>A bar below the text at the top.</summary>
    /// <param name="share">0 to 1.</param>
    /// <param name="goal">Position of a mark on the bar.</param>
    public void SetGauge(string name, float share, float? goal, Color color) => _gauge = (name, Math.Clamp(share, 0, 1), goal, color);

    public override void _Draw()
    {
        if (_gauge is { } g)
        {
            var bar = new Rect2(Size.X / 2 - 150, 84, 300, 14);
            DrawRect(bar.Grow(3), new Color(0, 0, 0, 0.5f));
            DrawRect(bar with { Size = new Vector2(bar.Size.X * g.Share, bar.Size.Y) }, g.Color);
            if (g.Goal is { } goal) DrawRect(new Rect2(bar.Position.X + bar.Size.X * goal - 1, bar.Position.Y - 3, 3, bar.Size.Y + 6), Colors.White);
            DrawString(GetThemeDefaultFont(), bar.Position + new Vector2(-70, 12), g.Name, HorizontalAlignment.Left, -1, 15);
            DrawString(GetThemeDefaultFont(), bar.Position + new Vector2(bar.Size.X + 12, 12), $"{g.Share * 100:0}", HorizontalAlignment.Left, -1, 15);
        }
        var font = GetThemeDefaultFont();
        var camera = GetViewport().GetCamera3D();
        if (camera == null) return;
        foreach (var m in _markers)
        {
            const float side = 60, above = 100, below = 140; // keeps clear of the texts
            var area = new Rect2(side, above, Size.X - 2 * side, Size.Y - above - below);
            var local = camera.GlobalTransform.AffineInverse() * m.At;
            var at = local.Z < 0 ? camera.UnprojectPosition(m.At) : Vector2.Zero;
            if (local.Z < 0 && area.HasPoint(at))
            {
                const float r = 9;
                Vector2[] diamond = [at + new Vector2(0, -r), at + new Vector2(r, 0), at + new Vector2(0, r), at + new Vector2(-r, 0), at + new Vector2(0, -r)];
                DrawPolyline(diamond, new Color(0, 0, 0, 0.6f), 5, true);
                DrawPolyline(diamond, m.Color, 2, true);
            }
            else
            {
                var way = new Vector2(local.X, -local.Y);
                if (local.Z >= 0) way.Y = Math.Abs(way.X) * 0.3f; // behind: point sideways
                way = way.LengthSquared() < 1e-6f ? Vector2.Down : way.Normalized();
                var half = area.Size / 2;
                at = area.GetCenter() + way * Math.Min(half.X / Math.Max(Math.Abs(way.X), 1e-3f), half.Y / Math.Max(Math.Abs(way.Y), 1e-3f));
                var across = way.Orthogonal() * 9;
                DrawColoredPolygon([at + way * 14, at + across - way * 6, at - across - way * 6], m.Color);
            }
            float width = font.GetStringSize(m.Text, HorizontalAlignment.Left, -1, 16).X;
            var text = new Vector2(Math.Max(8, Math.Min(at.X - width / 2, Size.X - width - 8)), at.Y + 32);
            DrawStringOutline(font, text, m.Text, HorizontalAlignment.Left, -1, 16, 5, new Color(0, 0, 0, 0.7f));
            DrawString(font, text, m.Text, HorizontalAlignment.Left, -1, 16, m.Color);
        }
        if (_warning is not { } warning) return;
        // Above all markers, so that it can be read at once
        var sign = new Vector2(Size.X / 2, LowWarning ? Size.Y - 68 : Size.Y * 0.74f);
        float wide = font.GetStringSize(warning.Text, HorizontalAlignment.Left, -1, 22).X;
        DrawRect(new Rect2(sign.X - wide / 2 - 14, sign.Y - 40, wide + 28, 104), new Color(0.06f, 0.05f, 0.05f, 0.6f));
        if (!warning.Urgent || _warningTime % 0.5 < 0.32) DrawDanger(this, sign, 30, warning.Color, warning.Sign);
        DrawString(font, new Vector2(sign.X - wide / 2, sign.Y + 51), warning.Text, HorizontalAlignment.Left, -1, 22, warning.Color.Lightened(0.4f));
    }
}
