using System.Threading.Tasks;
using Godot;
using Mandel.Core;
using Mandel.Engine;
using Mandel.Games;
using MandelbrotFlyer.Engine;

namespace MandelbrotFlyer.Games;

/// <summary>
/// The whole world from above, with north (towards smaller imaginary parts) at the top: settlements, parcels on board, the way to the offer
/// that is being read, what waits there, and how far the energy lasts for fast travel. Shows the areas that the wings of the player can reach.
/// </summary>
internal sealed partial class CourierMap : Control
{
    private const double Km1 = Settlement.Unit * 1000; // size of a km in the plane
    private const int Pixels = 1500; // width and height of the painted land

    public static readonly Color Gold = new("ffd36b"), Pink = new("ff2ea6");
    private static readonly Color[] Kinds = CourierView.Kinds;

    private Task<byte[]>? _painting;
    private Rect2 _painted, _wanted; // in km; the second one is being painted
    private ImageTexture? _land;
    private Courier _game = null!;
    private Carrier _me = null!;
    private Vector2 _here;
    private float _heading, _unit;
    private Vector2 _from; // upper left corner of the shown part, in km
    private IReadOnlyList<Job> _read = [];

    public override void _Ready()
    {
        MouseFilter = MouseFilterEnum.Ignore;
        Visible = false;
        ClipContents = true;
    }

    /// <param name="read">The offer that is being read on the board, or all deliveries of a list.</param>
    public void Show(Courier game, Carrier me, in DroneState s, float heading, IReadOnlyList<Job> read, Rect2 area)
    {
        Visible = true;
        (Position, Size) = (area.Position, area.Size);
        (_game, _me, _here, _heading, _read) = (game, me, Km(s.View.Point), heading, read);
        if (_painting is { IsCompleted: true })
        {
            if (_painting.IsCompletedSuccessfully)
            {
                var image = Image.CreateFromData(Pixels, Pixels, false, Image.Format.Rgb8, _painting.Result);
                image.GenerateMipmaps();
                _land = ImageTexture.CreateFromImage(image);
                _painted = _wanted;
            }
            _painting = null;
        }
        var box = new Rect2(Km(game.Settlements[0].Pad), Vector2.Zero);
        for (int i = 0; i < game.Settlements.Count; i++) if (Known(i)) box = box.Expand(Km(game.Settlements[i].Pad));
        // With so much around it that a player who strays a little still has land below them
        float half = Math.Max(box.Size.X, box.Size.Y) * 1.1f;
        var land = new Rect2(box.GetCenter() - Vector2.One * half, Vector2.One * half * 2);
        if (_painting == null && _wanted != land)
        {
            _wanted = land;
            _painting = Task.Run(() => Paint(land));
        }
        box = box.Expand(_here);
        float side = Math.Max(box.Size.X / Size.X, box.Size.Y / Size.Y) * 1.24f; // km per pixel; room for names
        _unit = 1 / side;
        _from = box.GetCenter() - Size / 2 * side;
        QueueRedraw();
    }

    private static Vector2 Km(BigComplex point)
    {
        var p = point.ToComplex() / Km1;
        return new Vector2((float)p.Real, (float)p.Imaginary);
    }

    private bool Known(int settlement) => _game.AreaOf(settlement) <= _me.Wings || _me.OnPad && _me.Base == settlement;

    private Vector2 At(Vector2 km) => (km - _from) * _unit;
    private Vector2 At(int settlement) => At(Km(_game.Settlements[settlement].Pad));

    public override void _Draw()
    {
        DrawRect(new Rect2(Vector2.Zero, Size), new Color("978d79"));
        if (_land != null)
            DrawTextureRect(_land, new Rect2(At(_painted.Position), _painted.Size * _unit), false);
        float k = Math.Clamp(Size.Y / 560, 0.8f, 2);
        var here = At(_here);

        ShowWeather(k);
        float range = Courier.Range(_me.Energy, _me.Wings) / 1000 * _unit;
        DrawArc(here, range, 0, Mathf.Tau, 96, new Color(1, 1, 1, 0.55f), 1.5f * k, true);

        foreach (var p in _me.Parcels) DrawLine(here, At(p.Job.To), new Color(Gold, 0.8f), 2 * k, true);
        foreach (var d in _me.Duties)
            if (d.State == DutyState.Waiting) DrawLine(At(d.Job.From), At(d.Job.To), new Color(CourierView.Duty, 0.55f), 2 * k, true);
        if (_me.Call is { } call)
        {
            Vector2 place = At(Km(call.Place.Point)), home = At(call.Job.To);
            if (call.State != CallState.Aboard)
            {
                DrawDashedLine(here, place, CourierView.Alarm, 2 * k, 6 * k);
                DrawCircle(place, 8 * k, new Color(0, 0, 0, 0.7f));
                DrawArc(place, 8 * k, 0, Mathf.Tau, 24, CourierView.Alarm, 2.5f * k, true);
            }
            DrawLine(call.State == CallState.Aboard ? here : place, home, CourierView.Alarm, 2.5f * k, true);
            DrawArc(home, 12 * k, 0, Mathf.Tau, 32, CourierView.Alarm, 2.5f * k, true);
        }
        if (_read.Count > 1)
        {
            foreach (var j in _read)
            {
                Vector2 a = At(j.From), b = At(j.To), way = (b - a).Normalized() * 8 * k, tip = a.Lerp(b, 0.6f);
                DrawLine(a, b, CourierView.Duty, 2.5f * k, true);
                DrawPolyline([tip - way + way.Orthogonal(), tip, tip - way - way.Orthogonal()], CourierView.Duty, 2.5f * k, true);
            }
        }
        else if (_read is [var read])
        {
            var goal = At(read.To);
            for (int i = 0; i < Courier.Offers; i++)
            {
                if (!Known(read.To) || _game.Offer(_me, read.To, i) is not { } next || !Known(next.To)) continue;
                var end = At(next.To);
                DrawLine(goal, end, new Color(Kinds[(int)next.Kind], 0.55f), 1.5f * k, true);
                Write($"{next.Pay}", goal.Lerp(end, 0.55f), 12 * k, Kinds[(int)next.Kind]);
            }
            DrawDashedLine(here, goal, Colors.White, 2.5f * k, 7 * k);
        }

        var taken = new List<Rect2>();
        for (int i = 0; i < _game.Settlements.Count; i++) taken.Add(new Rect2(At(i) - Vector2.One * 6 * k, Vector2.One * 12 * k));
        for (int i = 0; i < _game.Settlements.Count; i++)
        {
            if (!Known(i)) continue;
            bool goal = _me.Parcels.Any(p => p.Job.To == i);
            var at = At(i);
            var color = goal ? Gold : Colors.White;
            DrawCircle(at, 6.5f * k, new Color(0, 0, 0, 0.75f));
            DrawCircle(at, 4.5f * k, color);
            if (_read.Count == 1 && _read[0].To == i) DrawArc(at, 10 * k, 0, Mathf.Tau, 32, Colors.White, 2 * k, true);
            int waiting = _me.Duties.Count(d => d.State == DutyState.Waiting && d.Job.From == i);
            if (waiting > 0) DrawRect(new Rect2(at - Vector2.One * 7 * k, Vector2.One * 14 * k), CourierView.Duty, false, 2.5f * k);
            string name = _game.Settlements[i].Name;
            if (goal) name += $" ({string.Join(", ", _me.Parcels.Where(p => p.Job.To == i).Select(p => p.Duty >= 0 ? "contract" : p.Left < 0 ? "late" : CourierView.Clock(p.Left)))})";
            if (waiting > 0) name += $" ({waiting} to fetch)";
            WriteBeside(name, at, 13 * k, color, taken);
        }

        var (sin, cos) = MathF.SinCos(_heading);
        Vector2 forward = new(-sin, -cos), right = new(cos, -sin);
        Vector2[] arrow = [here + forward * 11 * k, here + (right - forward) * 7 * k, here - forward * 3 * k, here - (right + forward) * 7 * k];
        DrawColoredPolygon(arrow, Pink);
        DrawPolyline([.. arrow, arrow[0]], Colors.White, 1.5f * k, true);

        float km = new[] { 1f, 2, 5, 10, 20, 50 }.Last(x => x == 1 || x * _unit < Size.X * 0.16f), bar = km * _unit;
        var foot = new Vector2(12 * k, Size.Y - 12 * k);
        DrawLine(foot, foot + new Vector2(bar, 0), Colors.White, 2 * k);
        Write($"{km:0} km", foot + new Vector2(0, -6 * k), 12 * k, Colors.White);
        Write("Circle: range    Storms: from 3 on down to the ground", foot + new Vector2(bar + 14 * k, 4 * k), 12 * k, Colors.White);
        DrawRect(new Rect2(Vector2.Zero, Size), new Color(0, 0, 0, 0.8f), false, 3);
    }

    private void ShowWeather(float k)
    {
        static Vector2 Flat(System.Numerics.Complex units) => new Vector2((float)units.Real, (float)units.Imaginary) / 1000;
        var wind = new Color("bfe9ff");
        foreach (var s in _game.Weather.Streams)
        {
            var color = new Color(wind, 0.85f * s.Strength);
            for (int i = 1; i < s.Path.Length; i++)
            {
                Vector2 a = At(Flat(s.Path[i - 1])), b = At(Flat(s.Path[i]));
                DrawLine(a, b, new Color(wind, 0.16f * s.Strength), 2 * AirStream.HalfWidth / 1000 * _unit);
                if (i % 5 != 3) continue;
                Vector2 way = (b - a).Normalized() * 6 * k, side = way.Orthogonal();
                DrawPolyline([b - way + side, b, b - way - side], color, 2 * k, true);
            }
        }
        foreach (var s in _game.Weather.Storms)
        {
            var at = At(Flat(s.Middle));
            float radius = s.Radius / 1000 * _unit;
            var color = CourierView.Danger(s.Level);
            DrawCircle(at, radius, new Color(0.13f, 0.12f, 0.2f, (0.3f + 0.09f * s.Level) * s.Strength));
            DrawArc(at, radius, 0, Mathf.Tau, 40, new Color(color, 0.85f * s.Strength), (1 + 0.3f * s.Level) * k, true);
            Hud.DrawDanger(this, at, Math.Clamp(radius * 0.6f, 9 * k, 12 * k), color, $"{s.Level}", s.Strength);
            // Where it will be in two minutes
            var to = At(Flat(s.Middle + s.Drift * 120));
            Vector2 way = (to - at).Normalized(), from = at + way * radius, end = from + to - at;
            var pale = new Color(0.9f, 0.88f, 1, 0.9f * s.Strength);
            DrawLine(from, end, pale, 1.5f * k, true);
            DrawPolyline([end + (-way + way.Orthogonal()) * 5 * k, end, end + (-way - way.Orthogonal()) * 5 * k], pale, 1.5f * k, true);
        }
    }

    /// <summary>Writes a name on that side of a point where it covers no other.</summary>
    private void WriteBeside(string text, Vector2 at, float size, Color color, List<Rect2> taken)
    {
        float width = GetThemeDefaultFont().GetStringSize(text, HorizontalAlignment.Left, -1, (int)size).X, gap = size * 0.8f;
        Vector2[] places = [new(gap, size * 0.35f), new(-gap - width, size * 0.35f), new(-width / 2, -gap), new(-width / 2, gap + size * 0.8f), new(gap, -size * 0.5f), new(gap, size * 1.2f)];
        var inside = new Rect2(Vector2.Zero, Size);
        Rect2 Cover(Vector2 p) => new(at + p - new Vector2(0, size * 0.9f), new Vector2(width, size * 1.2f));
        var best = places.MinBy(p => taken.Count(t => t.Intersects(Cover(p))) + (inside.Encloses(Cover(p)) ? 0 : 3));
        taken.Add(Cover(best));
        Write(text, at + best, size, color);
    }

    private void Write(string text, Vector2 at, float size, Color color)
    {
        var font = GetThemeDefaultFont();
        DrawStringOutline(font, at, text, HorizontalAlignment.Left, -1, (int)size, (int)(size * 0.4f), new Color(0, 0, 0, 0.8f));
        DrawString(font, at, text, HorizontalAlignment.Left, -1, (int)size, color);
    }

    /// <summary>Colours the set as a sea and the land by its distance from the shore. Takes a moment, so it runs in the background.</summary>
    private static byte[] Paint(Rect2 land)
    {
        const int width = Pixels, height = Pixels, most = 1200;
        double step = land.Size.X * Km1 / Pixels, left = land.Position.X * Km1, top = land.Position.Y * Km1;
        Color sea = new("2f6f93"), sand = new("d8c48c"), grass = new("6f9150"), rock = new("8d8068"), far = new("a39a86");
        var picture = new byte[width * height * 3];
        Parallel.For(0, height, new ParallelOptions { MaxDegreeOfParallelism = Math.Max(1, System.Environment.ProcessorCount / 2) }, y =>
        {
            for (int x = 0; x < width; x++)
            {
                double re = left + x * step, im = top + y * step, a = 0, b = 0, da = 0, db = 0;
                double q = (re - 0.25) * (re - 0.25) + im * im;
                int n = q * (q + re - 0.25) < 0.25 * im * im || (re + 1) * (re + 1) + im * im < 0.0625 ? most : 0;
                while (n < most && a * a + b * b < 1e4)
                {
                    (da, db) = (2 * (a * da - b * db) + 1, 2 * (a * db + b * da));
                    (a, b) = (a * a - b * b + re, 2 * a * b + im);
                    n++;
                }
                var c = sea;
                if (n < most)
                {
                    double r = Math.Sqrt(a * a + b * b), shore = r * Math.Log(r) / Math.Sqrt(da * da + db * db) / step; // in pixels
                    float d = (float)shore, nu = n - (float)Math.Log2(Math.Log2(r));
                    c = sand.Lerp(grass, Mathf.SmoothStep(0.5f, 3, d)).Lerp(rock, Mathf.SmoothStep(8, 45, d)).Lerp(far, Mathf.SmoothStep(60, 300, d));
                    c = c.Lightened(0.06f * MathF.Sin(nu * 2)).Darkened(0.05f + 0.05f * MathF.Cos(nu * 2)).Lerp(sea.Darkened(0.35f), 1 - Mathf.SmoothStep(0.1f, 0.7f, d));
                }
                int i = (y * width + x) * 3;
                (picture[i], picture[i + 1], picture[i + 2]) = ((byte)c.R8, (byte)c.G8, (byte)c.B8);
            }
        });
        return picture;
    }
}
