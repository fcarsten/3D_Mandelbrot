using Godot;
using Mandel.Engine;

namespace MandelbrotFlyer.Engine;

/// <summary>A dangerous area on the map.</summary>
/// <param name="X">Of its middle in the scene, as Z.</param>
/// <param name="Strength">0 to 1.</param>
/// <param name="Sign">For the triangle, see <see cref="Hud.DrawDanger"/>.</param>
public readonly record struct Danger(float X, float Z, float Radius, float Strength, Color Color, string Sign = "!");

/// <summary>
/// Round map from above, with the local drone in the middle and its heading upwards. It works like a lens: near the
/// drone the scale is even, towards the rim it shrinks more and more. The distance is a power of the radius, which squeezes shapes equally
/// everywhere, by about 2 with the usual lens; the setting 0 gives a map with one scale. Drawn from the grids of the terrain, so it costs
/// no further computation and shows what is there, but only as far as the grids reach.
/// </summary>
public partial class MapView : Control
{
    public const int Off = 0, Small = 1, Large = 2, Sizes = 3;

    private readonly ShaderMaterial _material = new();
    private readonly ColorRect _land = new() { MouseFilter = MouseFilterEnum.Ignore };

    /// <summary>While the game shows a map of its own.</summary>
    public bool Replaced { get; set; }

    /// <summary>Distances, marks and the drone.</summary>
    public Control Signs { get; } = new() { MouseFilter = MouseFilterEnum.Ignore };
    private readonly List<(Vector2 At, Color Color)> _marks = [];

    /// <summary>Dangerous areas, set by the game in each frame.</summary>
    public List<Danger> Dangers { get; } = [];
    private const int MostDangers = 8; // as in map.gdshader
    private readonly Vector4[] _dangers = new Vector4[MostDangers];
    private readonly Vector3[] _dangerColors = new Vector3[MostDangers];
    private readonly List<(Vector2 At, Danger Danger)> _signs = [];
    private const float Middle = 0.05f; // radius within which the scale of the lens is even
    private float _reach = 1, _magnify = 1, _heading;

    public override void _Ready()
    {
        MouseFilter = MouseFilterEnum.Ignore;
        _material.Shader = GD.Load<Shader>("res://shaders/map.gdshader");
        _land.Material = _material;
        AddChild(_land);
        AddChild(Signs);
        Signs.Draw += DrawSigns;
    }

    /// <param name="marks">Things to show, by their position in the scene.</param>
    public void Show(in DroneState s, float heading, Terrain terrain, Tuning tuning, IEnumerable<(Vector3 At, Color Color)> marks)
    {
        int size = (int)tuning.Map.Value;
        Visible = size != Off && !Replaced && terrain.HasGround;
        if (!Visible) return;
        var screen = GetViewportRect().Size;
        float diameter = size == Small ? Math.Min(300, screen.Y * 0.42f) : screen.Y * 0.86f;
        Position = size == Small ? new Vector2(screen.X - diameter - 14, 14) : (screen - Vector2.One * diameter) / 2;
        Size = _land.Size = Signs.Size = Vector2.One * diameter;

        _reach = Math.Min((float)tuning.MapReach.Value, terrain.FillMap(_material));
        _magnify = (float)tuning.MapLens.Value / 5;
        _heading = heading;
        _material.SetParameter("reach", _reach);
        _material.SetParameter("magnify", _magnify);
        _material.SetParameter("middle", Middle);
        _material.SetParameter("heading", heading);
        _material.SetParameter("diameter", diameter);
        for (int i = 0; i < MostDangers; i++) 
        {
            var d = i < Dangers.Count ? Dangers[i] : default;
            (_dangers[i], _dangerColors[i]) = (new Vector4(d.X, d.Z, d.Radius, d.Strength), new Vector3(d.Color.R, d.Color.G, d.Color.B));
        }
        _material.SetParameter("danger_colors", _dangerColors);
        _material.SetParameter("dangers", _dangers);
        _signs.Clear();
        foreach (var d in Dangers)
            if (MathF.Sqrt(d.X * d.X + d.Z * d.Z) - d.Radius < _reach * 1.3f) _signs.Add((ToMap(d.X, d.Z), d)); // at the rim if the middle is further away
        _marks.Clear();
        _marks.AddRange(marks.Select(m => (ToMap(m.At.X, m.At.Z), m.Color)));
        Signs.QueueRedraw();
    }

    /// <summary>Distance from the middle, 1 at the rim, for a distance in units.</summary>
    private float Radius(float distance)
    {
        float low = 0, high = 1;
        for (int i = 0; i < 20 && Distance(high) < distance; i++) high *= 2; // things beyond the rim
        for (int i = 0; i < 20; i++)
        {
            float middle = (low + high) / 2;
            if (Distance(middle) < distance) low = middle;
            else high = middle;
        }
        return high;
    }

    /// <summary>The reverse, as in map.gdshader.</summary>
    private float Distance(float radius) => _reach * radius * MathF.Pow((radius * radius + Middle * Middle) / (1 + Middle * Middle), 0.5f * _magnify);

    /// <summary>Position on the map, from the middle, with a radius of 1. What is too far away appears at the rim.</summary>
    private Vector2 ToMap(float x, float z)
    {
        float distance = MathF.Sqrt(x * x + z * z);
        if (distance < 1e-3f) return Vector2.Zero;
        var (sin, cos) = MathF.SinCos(_heading);
        return new Vector2(x * cos - z * sin, x * sin + z * cos) / distance * Math.Min(Radius(distance), 0.97f);
    }

    /// <summary>The place in the scene, x and z, shown at a position on the map; the reverse of the above.</summary>
    public Vector2 ToScene(Vector2 at)
    {
        float radius = at.Length(), distance = Distance(radius);
        var (sin, cos) = MathF.SinCos(_heading);
        return new Vector2(at.X * cos + at.Y * sin, -at.X * sin + at.Y * cos) / radius * distance;
    }

    private void DrawSigns()
    {
        float radius = Size.X / 2;
        var middle = Size / 2;
        var font = GetThemeDefaultFont();
        float last = 0;
        for (int i = 3; ; i++)
        {
            float distance = MathF.Pow(10, i / 3) * (i % 3) switch { 0 => 1, 1 => 2, _ => 5 }; // 10, 20, 50, 100 ...
            if (distance >= _reach) break;
            float r = Radius(distance) * radius;
            if (r < last + 40 || r > radius * 0.96f) continue;
            last = r;
            Signs.DrawArc(middle, r, 0, MathF.Tau, 64, new Color(1, 1, 1, 0.28f), 1, true);
            var at = middle + new Vector2(-14, r - 3);
            string text = distance < 1000 ? $"{distance:0} m" : $"{distance / 1000:0} km";
            Signs.DrawStringOutline(font, at, text, HorizontalAlignment.Left, -1, 12, 4, new Color(0, 0, 0, 0.7f));
            Signs.DrawString(font, at, text, HorizontalAlignment.Left, -1, 12);
        }
        Signs.DrawArc(middle, radius - 1, 0, MathF.Tau, 128, new Color(0, 0, 0, 0.7f), 3, true);
        foreach (var (at, d) in _signs) Hud.DrawDanger(Signs, middle + at * radius * 0.95f, 11, d.Color, d.Sign, d.Strength);
        foreach (var (at, color) in _marks)
        {
            Signs.DrawCircle(middle + at * radius, 6, new Color(0, 0, 0, 0.7f));
            Signs.DrawCircle(middle + at * radius, 4.5f, color);
        }
        Vector2[] arrow = [middle + new Vector2(0, -10), middle + new Vector2(7, 7), middle + new Vector2(0, 3), middle + new Vector2(-7, 7)];
        Signs.DrawColoredPolygon(arrow, new Color("ff2ea6"));
        Signs.DrawPolyline([.. arrow, arrow[0]], Colors.White, 1.5f, true);
    }
}
