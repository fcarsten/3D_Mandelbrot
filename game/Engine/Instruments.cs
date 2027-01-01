using System.Globalization;
using Godot;
using Mandel.Engine;

namespace MandelbrotFlyer.Engine;

/// <summary>
/// Picture on the instrument panel of a cockpit: speed, attitude, height above the ground, and a screen with zoom, heading and time.
/// What never changes is drawn once; needles and numbers only while somebody looks.
/// </summary>
public partial class Instruments : SubViewport
{
    /// <summary>Width of the picture compared with its height. Each dial takes a square.</summary>
    public const int Parts = 4;

    private const float S = 320, Radius = 138, Interval = 1f / 30;
    private static readonly Color Ink = new("e8e6da"), Faint = new("8b8d88"), Face = new("101214"), Needle = new("ff8a3c"), Green = new("7fe0a0"), Amber = new("ffb84a");

    // Both dials spread small values, which matter most, and still show the large ones of flights high up.
    private static readonly Scale Speeds = new("SPEED", "m/s", 12, [0, 5, 10, 20, 50, 100, 200, 500]), Heights = new("HEIGHT", "m", 6, [0, 2, 5, 10, 20, 50, 100, 200, 500]);

    private sealed record Scale(string Name, string Unit, float Soft, float[] Marks)
    {
        private const float Start = -2.35f, Sweep = 4.7f; // from straight up, clockwise

        public float Angle(float value) => Start + Sweep * MathF.Log(1 + Math.Clamp(value, 0, Marks[^1] * 1.05f) / Soft) / MathF.Log(1 + Marks[^1] / Soft);
    }

    private readonly Layer _faces = new(), _live = new();
    private Font _font = null!;
    private double _wait;
    private float _speed, _height, _pitch, _roll;
    private string _speedText = "", _heightText = "", _zoom = "", _heading = "", _clock = "", _state = "";
    private bool _warning;

    private partial class Layer : Control
    {
        public Action<Layer> Paint = _ => { };
        public override void _Draw() => Paint(this);
    }

    public override void _Ready()
    {
        Size = new Vector2I((int)S * Parts, (int)S);
        Disable3D = true;
        Msaa2D = Msaa.Msaa4X;
        RenderTargetUpdateMode = UpdateMode.Once;
        _font = new SystemFont { FontNames = ["Bahnschrift", "Segoe UI", "sans-serif"], FontWeight = 600 };
        AddChild(new ColorRect { Color = new Color("1b1d20"), Size = Size });
        _faces.Paint = PaintFaces;
        _live.Paint = PaintLive;
        AddChild(_faces);
        AddChild(_live);
    }

    /// <param name="height">Above the ground or water.</param>
    /// <param name="attitude">Pitch and roll of the craft in radians: nose up and right side down are positive.</param>
    public void Show(in DroneState s, float height, Vector2 attitude, string clock, double delta)
    {
        if ((_wait -= delta) > 0) return;
        _wait = Interval;
        float follow = 0.35f; // needles do not jump
        _speed = Mathf.Lerp(_speed, s.Velocity.Length(), follow);
        _height = Mathf.Lerp(_height, Math.Max(0, height), follow);
        (_pitch, _roll) = (attitude.X, attitude.Y);
        _speedText = Text($"{_speed:0}");
        _heightText = Text($"{_height:0}");
        double zoom = 3 / s.View.Width;
        _zoom = zoom < 1e5 ? Text($"{zoom:#,0.#}x") : Text($"10^{Math.Log10(zoom):0.0}x");
        _heading = Text($"{Mathf.PosMod(Mathf.RoundToInt(-Mathf.RadToDeg(s.Heading)), 360):000}°");
        _clock = clock;
        (_state, _warning) = (s.LandingStop, s.Phase) switch
        {
            (LandingStop.Water, _) => ("WATER", true),
            (LandingStop.TooSteep, _) => ("TOO STEEP", true),
            (_, FlightPhase.Landing) => ("LANDING", false),
            (_, FlightPhase.Landed) => ("LANDED", false),
            _ => (FlightStyle.All[s.Style].Name.ToUpperInvariant(), false),
        };
        _live.QueueRedraw();
        RenderTargetUpdateMode = UpdateMode.Once;
    }

    private static string Text(FormattableString s) => s.ToString(CultureInfo.InvariantCulture);

    private static Vector2 Middle(int part) => new((part + 0.5f) * S, S / 2);

    private static Vector2 Way(float angle) => new(MathF.Sin(angle), -MathF.Cos(angle));

    private void Write(Layer l, Vector2 middle, string text, int size, Color color)
    {
        float width = _font.GetStringSize(text, HorizontalAlignment.Left, -1, size).X;
        l.DrawString(_font, middle + new Vector2(-width / 2, size * 0.36f), text, HorizontalAlignment.Left, -1, size, color);
    }

    private void PaintFaces(Layer l)
    {
        for (int i = 0; i < 3; i++) l.DrawCircle(Middle(i), Radius, Face);
        foreach (var (part, scale) in ((int, Scale)[])[(0, Speeds), (2, Heights)])
        {
            var c = Middle(part);
            for (int i = 0; i < scale.Marks.Length; i++)
            {
                var way = Way(scale.Angle(scale.Marks[i]));
                l.DrawLine(c + way * (Radius - 6), c + way * (Radius - 28), Ink, 6);
                Write(l, c + way * (Radius - 50), Text($"{scale.Marks[i]:0}"), 30, Ink);
                if (i == 0) continue;
                for (int j = 1; j < 5; j++)
                {
                    way = Way(scale.Angle(Mathf.Lerp(scale.Marks[i - 1], scale.Marks[i], j / 5f)));
                    l.DrawLine(c + way * (Radius - 6), c + way * (Radius - 18), Faint, 3);
                }
            }
            Write(l, c + new Vector2(0, -40), scale.Name, 24, Faint);
            Write(l, c + new Vector2(0, 102), scale.Unit, 24, Faint);
        }
        var screen = new Rect2(3 * S + 14, 22, S - 28, S - 44);
        l.DrawRect(screen, new Color("0a1210"));
        l.DrawRect(screen, new Color("3a3d40"), false, 5);
        string[] rows = ["ZOOM", "HEADING", "TIME"];
        for (int i = 0; i < rows.Length; i++) l.DrawString(_font, new Vector2(screen.Position.X + 16, 62 + 66 * i), rows[i], HorizontalAlignment.Left, -1, 22, Faint);
    }

    private void PaintLive(Layer l)
    {
        foreach (var (part, scale, value, text) in ((int, Scale, float, string)[])[(0, Speeds, _speed, _speedText), (2, Heights, _height, _heightText)])
        {
            var c = Middle(part);
            Write(l, c + new Vector2(0, 62), text, 48, Ink);
            var way = Way(scale.Angle(value));
            l.DrawColoredPolygon([c + way.Orthogonal() * 7 - way * 22, c + way * (Radius - 24), c - way.Orthogonal() * 7 - way * 22], Needle);
            l.DrawCircle(c, 15, Faint);
        }
        PaintHorizon(l, Middle(1));
        float right = Parts * S - 30;
        string[] rows = [_zoom, _heading, _clock == "" ? "--:--" : _clock];
        for (int i = 0; i < rows.Length; i++)
        {
            float width = _font.GetStringSize(rows[i], HorizontalAlignment.Left, -1, 40).X;
            l.DrawString(_font, new Vector2(right - width, 84 + 66 * i), rows[i], HorizontalAlignment.Left, -1, 40, Green);
        }
        var lamp = new Rect2(3 * S + 30, 240, S - 60, 44);
        l.DrawRect(lamp, _warning ? Amber : new Color("1c2a26"));
        Write(l, lamp.GetCenter(), _state, 28, _warning ? Face : Green);
    }

    private void PaintHorizon(Layer l, Vector2 c)
    {
        const float r = Radius - 6, scale = 150; // pixels per radian
        float off = Math.Clamp(_pitch * scale, -r * 0.8f, r * 0.8f); // nose up: the horizon sinks
        var down = new Vector2(0, 1).Rotated(-_roll);
        l.DrawCircle(c, r, new Color("3f86c9"));
        const int steps = 32;
        float half = MathF.Acos(off / r);
        var ground = new Vector2[steps + 1];
        for (int i = 0; i <= steps; i++) ground[i] = c + down.Rotated(Mathf.Lerp(-half, half, (float)i / steps)) * r;
        l.DrawColoredPolygon(ground, new Color("7a5532"));
        l.DrawLine(ground[0], ground[^1], Ink, 4);
        var along = down.Orthogonal();
        for (int i = -3; i <= 3; i++)
        {
            float at = off + i * scale * Mathf.Pi / 18, width = i % 2 == 0 ? 34 : 20;
            if (i == 0 || Math.Abs(at) > r - 30) continue;
            l.DrawLine(c + down * at - along * width, c + down * at + along * width, new Color(Ink, 0.8f), 3);
        }
        for (int i = -3; i <= 3; i++) // marks of the roll, turning with the horizon
        {
            var way = -down.Rotated(i * Mathf.Pi / 9);
            l.DrawLine(c + way * r, c + way * (r - (i == 0 ? 24 : 14)), Ink, 4);
        }
        // The craft itself stands still.
        l.DrawLine(c + new Vector2(-78, 0), c + new Vector2(-30, 0), Needle, 8);
        l.DrawLine(c + new Vector2(78, 0), c + new Vector2(30, 0), Needle, 8);
        l.DrawCircle(c, 7, Needle);
    }
}
