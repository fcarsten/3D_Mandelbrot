using Godot;

namespace MandelbrotFlyer.Engine;

/// <summary>A line of a <see cref="ChoicePanel"/>.</summary>
/// <param name="Value">At the right end.</param>
/// <param name="Detail">Smaller, below.</param>
public readonly record struct Choice(string Title, string Value, string Detail, Color Color);

/// <summary>
/// A list with one line selected, readable from a sofa. It only shows; choosing is done by the rules of the game through
/// <see cref="Mandel.Engine.Buttons"/>.
/// </summary>
public partial class ChoicePanel : Control
{
    private const float Line = 66, Top = 56, Bottom = 64, Side = 24;
    private const int Most = 6; // lines at once; others are reached by selecting beyond the end
    private int _first;
    private string _title = "", _foot = "", _keys = "";
    private Choice[] _lines = [];
    private int _selected;

    public override void _Ready()
    {
        MouseFilter = MouseFilterEnum.Ignore;
        Visible = false;
    }

    /// <summary>Width that something at the right of the panel needs, so that both together are in the middle.</summary>
    public float Beside { get; set; }

    /// <summary>The panel on the screen.</summary>
    public Rect2 Area => new(Position, Size * Scale);

    /// <summary>Call in each frame in which it is needed; an empty list hides it.</summary>
    /// <param name="foot">Below the lines.</param>
    public void Show(string title, ReadOnlySpan<Choice> lines, int selected, string foot, string keys)
    {
        Visible = lines.Length > 0;
        if (!Visible) return;
        int shown = Math.Min(lines.Length, Most);
        _first = Math.Clamp(_first, Math.Max(0, Math.Min(selected + 2, lines.Length) - shown), Math.Max(0, Math.Min(selected - 1, lines.Length - shown)));
        var size = new Vector2(620, Top + shown * Line + Bottom);
        var screen = GetViewportRect().Size;
        float scale = Math.Clamp(screen.Y / 900, 0.8f, 2);
        Scale = Vector2.One * scale;
        Position = new Vector2((screen.X - size.X * scale - Beside) / 2, Math.Max(150, screen.Y * 0.2f));
        if (size == Size && title == _title && foot == _foot && keys == _keys && selected == _selected && lines.SequenceEqual(_lines)) return;
        (Size, _title, _foot, _keys, _selected, _lines) = (size, title, foot, keys, selected, lines.ToArray());
        QueueRedraw();
    }

    public override void _Draw()
    {
        var pale = new Color("b9c7d3");
        DrawRect(new Rect2(Vector2.Zero, Size), new Color(0.06f, 0.08f, 0.10f, 0.86f));
        Write(_title, Side, 38, 26, Colors.White);
        int end = Math.Min(_lines.Length, _first + Most);
        if (_first > 0) DrawColoredPolygon([new(Size.X / 2 - 9, Top - 4), new(Size.X / 2 + 9, Top - 4), new(Size.X / 2, Top - 13)], pale);
        if (end < _lines.Length) DrawColoredPolygon([new(Size.X / 2 - 9, Size.Y - Bottom), new(Size.X / 2 + 9, Size.Y - Bottom), new(Size.X / 2, Size.Y - Bottom + 9)], pale);
        for (int i = _first; i < end; i++)
        {
            var (line, y) = (_lines[i], Top + (i - _first) * Line);
            if (i == _selected)
            {
                DrawRect(new Rect2(8, y, Size.X - 16, Line - 4), new Color(1, 1, 1, 0.13f));
                DrawRect(new Rect2(8, y, 5, Line - 4), line.Color);
            }
            Write(line.Title, Side, y + 27, 21, i == _selected ? Colors.White : pale);
            Write(line.Value, Size.X - Side - Width(line.Value, 21), y + 27, 21, i == _selected ? Colors.White : pale);
            Write(line.Detail, Side, y + 50, 15, line.Color);
        }
        Write(_foot, Side, Size.Y - 38, 16, Colors.White);
        Write(_keys, Side, Size.Y - 14, 14, pale);

        void Write(string text, float x, float y, int size, Color color) =>
            DrawString(GetThemeDefaultFont(), new Vector2(x, y), text, HorizontalAlignment.Left, -1, size, color);
        float Width(string text, int size) => GetThemeDefaultFont().GetStringSize(text, HorizontalAlignment.Left, -1, size).X;
    }
}
