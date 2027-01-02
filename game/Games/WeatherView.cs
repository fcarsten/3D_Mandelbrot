using Godot;
using Mandel.Engine;
using Mandel.Games;
using MandelbrotFlyer.Engine;
using Complex = System.Numerics.Complex;

namespace MandelbrotFlyer.Games;

/// <summary>Storm clouds with lightning and rain, and streaks that drift along the winds.</summary>
internal sealed partial class WeatherView : Node3D
{
    private const int Puffs = 60, MostStorms = 8, Wisps = 170, MostStreams = 6, Drops = 260;
    private const float RainBox = 44;

    private readonly Cloud _clouds = new("storm", new QuadMesh { Size = new Vector2(2, 2) }, Puffs * MostStorms, custom: true);
    private readonly Cloud _streaks = new("streak", new QuadMesh(), Wisps * MostStreams + Drops, custom: false);
    private readonly (float Far, int Storm, int Puff)[] _order = new (float, int, int)[Puffs * MostStorms];
    private readonly (Vector3 At, float Size, float Seed)[] _shape = new (Vector3, float, float)[Puffs]; // storm of radius 1 and height 1
    private readonly (float Along, float Aside, float Height, float Length)[] _wisps = new (float, float, float, float)[Wisps * MostStreams];
    private readonly Vector3[] _drops = new Vector3[Drops];
    private readonly Random _random = new(5);
    private readonly float[] _flash = new float[MostStorms];
    private readonly (float Now, float Goal)[] _ground = new (float, float)[(AirStream.Parts + 1) * MostStreams]; // height of the land below the winds
    private readonly float[] _land = new float[MostStorms]; // height of the land below the storms
    private int _turn;
    private double _time, _nextFlash = 3;
    private float _thunderIn = -1, _thunderVolume;
    private Vector3 _fallen;

    public IEnumerable<ShaderMaterial> Materials => [_clouds.Look, _streaks.Look];

    public WeatherView()
    {
        for (int i = 0; i < Puffs; i++)
        {
            // A broad, flat base, and three towers of different height
            bool flat = i < Puffs * 2 / 5;
            int tower = i % 3;
            float up = _random.NextSingle(), angle = i * 2.4f, wide = flat ? 0.85f * MathF.Sqrt((i + 0.5f) / (Puffs * 2 / 5)) : 0.3f * (1 - 0.6f * up) * _random.NextSingle();
            var middle = flat ? Vector2.Zero : Vector2.FromAngle(tower * 2.1f + 0.5f) * (0.14f + 0.12f * tower);
            var at = middle + Vector2.FromAngle(angle) * wide;
            float size = flat ? 0.24f + 0.1f * _random.NextSingle() : 0.3f - 0.13f * up + 0.06f * _random.NextSingle();
            _shape[i] = (new Vector3(at.X, flat ? 0.16f * up : 0.15f + up * (0.85f - 0.22f * tower), at.Y), size, _random.NextSingle());
        }
        for (int i = 0; i < _wisps.Length; i++) _wisps[i] = (_random.NextSingle(), _random.NextSingle() * 2 - 1, _random.NextSingle(), _random.NextSingle());
        for (int i = 0; i < Drops; i++) _drops[i] = new Vector3(_random.NextSingle(), _random.NextSingle(), _random.NextSingle()) * RainBox;
        AddChild(_clouds);
        AddChild(_streaks);
    }

    public void Show(GameHost host, Courier game, in DroneState me, double delta)
    {
        _time += delta;
        Visible = host.Terrain.HasGround;
        if (!Visible) return;
        var weather = game.Weather;
        float ratio = (float)(me.View.Width / Courier.HomeWidth), felt = Courier.Exposure(me.View.Width);
        var here = Courier.PlaceOf(me.View.Point);
        Vector3 Scene(Complex place, float height) => new((float)(place.Real - here.Real) / ratio, height, (float)(place.Imaginary - here.Imaginary) / ratio);
        if (Courier.ZoneOf(me) == Zone.Dive) _clouds.Send(0);
        else ShowStorms(host, weather, ratio, felt, Scene, delta);
        int count = ShowWinds(host, weather, ratio, felt, Scene, delta);
        count = ShowRain(host, game.StormOver(here), here, ratio, me, count, delta);
        _streaks.Send(count);
    }

    private void ShowStorms(GameHost host, Weather weather, float ratio, float felt, Func<Complex, float, Vector3> scene, double delta)
    {
        var eye = host.Camera.GlobalPosition;
        // At home scale the clouds hang above, strong ones lower; zoomed out, the player is among them, or above.
        (float Foot, float Tall) Size(in Storm storm)
        {
            float foot = Mathf.Lerp(storm.ToTheGround ? 75 : 170, 4, Mathf.Sqrt(felt));
            return (foot, Mathf.Clamp(storm.Top / ratio - foot, Mathf.Lerp(120, 8, Mathf.Sqrt(felt)), 260));
        }
        int storms = Math.Min(MostStorms, weather.Storms.Count), count = 0;
        for (int s = 0; s < storms; s++)
        {
            var storm = weather.Storms[s];
            var (foot, tall) = Size(storm);
            var middle = scene(storm.Middle, 0);
            float land = middle.LengthSquared() < 1500 * 1500 ? host.Surface(middle.X, middle.Z) : 0;
            _land[s] = Mathf.Lerp(_land[s], land, 1 - MathF.Exp(-3 * (float)delta));
            middle.Y = _land[s] + foot;
            float radius = storm.Radius / ratio;
            for (int i = 0; i < Puffs; i++)
                _order[count++] = (-eye.DistanceSquaredTo(middle + _shape[i].At * new Vector3(radius, tall, radius)), s, i);
        }
        Array.Sort(_order, 0, count, Farthest.First);
        for (int k = 0; k < count; k++)
        {
            var (_, s, i) = _order[k];
            var storm = weather.Storms[s];
            var (at, size, seed) = _shape[i];
            var (foot, tall) = Size(storm);
            float radius = storm.Radius / ratio;
            var place = scene(storm.Middle, _land[s] + foot) + at * new Vector3(radius, tall, radius);
            _clouds.Put(k, Vector3.Right * Math.Min(size * radius, 4 + 0.7f * tall), Vector3.Up, place, new Color(storm.Level + 0.98f * seed, at.Y, storm.Strength, _flash[s] * Math.Max(0, 1 - 1.5f * Math.Abs(seed - 0.4f))));
        }
        _clouds.Send(count);

        for (int s = 0; s < MostStorms; s++) _flash[s] = Math.Max(0, _flash[s] - (float)delta * 5);
        if (_time > _nextFlash && storms > 0)
        {
            int s = _random.Next(storms);
            var storm = weather.Storms[s];
            _nextFlash = _time + 1 + 4 * _random.NextDouble();
            if (storm.Strength > 0.4f && storm.ToTheGround)
            {
                _flash[s] = 1.6f;
                float away = scene(storm.Middle, 0).Length() * ratio / storm.Radius; // in radii
                if (away < 5) (_thunderIn, _thunderVolume) = (0.2f + 0.4f * away, -8 - 5 * away);
            }
        }
        if (_thunderIn > 0 && (_thunderIn -= (float)delta) <= 0) host.Tones.Play(75, 32, 2.2f, _thunderVolume);
    }

    private int ShowWinds(GameHost host, Weather weather, float ratio, float felt, Func<Complex, float, Vector3> scene, double delta)
    {
        int count = 0;
        if (felt < 0.02f) return 0;
        _turn++;
        for (int s = 0; s < Math.Min(MostStreams, weather.Streams.Count); s++)
        {
            var stream = weather.Streams[s];
            // Looking up heights is slow, so each place has its turn every few frames.
            var ground = _ground.AsSpan(s * stream.Path.Length, stream.Path.Length);
            for (int i = 0; i < ground.Length; i++)
            {
                ref var g = ref ground[i];
                if ((i + _turn) % 8 == 0)
                {
                    var p = scene(stream.Path[i], 0);
                    g.Goal = p.LengthSquared() < 1500 * 1500 ? host.Surface(p.X, p.Z) : 0;
                }
                g.Now = Mathf.Lerp(g.Now, g.Goal, 1 - MathF.Exp(-4 * (float)delta));
            }
            double length = (stream.Path[^1] - stream.Path[0]).Magnitude;
            float step = (float)(Courier.WindSpeed * felt * ratio * delta / length);
            for (int i = s * Wisps; i < (s + 1) * Wisps; i++)
            {
                ref var w = ref _wisps[i];
                w.Along = (w.Along + step) % 1;
                float at = w.Along * (stream.Path.Length - 1);
                int k = Math.Min((int)at, stream.Path.Length - 2);
                Complex a = stream.Path[k], way = stream.Path[k + 1] - a, along = way / way.Magnitude;
                var place = scene(a + way * (at - k) + along * Complex.ImaginaryOne * (w.Aside * AirStream.HalfWidth * 0.8), 0);
                if (place.LengthSquared() > 1500 * 1500) continue;
                place.Y = Mathf.Lerp(ground[k].Now, ground[k + 1].Now, at - k) + 2 + 20 * w.Height * w.Height;
                float ends = Mathf.Clamp(Math.Min(w.Along, 1 - w.Along) * 12, 0, 1);
                var line = new Vector3((float)along.Real, 0, (float)along.Imaginary) * (14 + 26 * w.Length);
                _streaks.Put(count++, Vector3.Right * 0.07f, line, place, new Color(1, 1, 1, 0.95f * ends * stream.Strength * felt));
            }
        }
        return count;
    }

    /// <summary>Rain around the viewer, below the top of a storm. The stronger, the denser and the more slanted.</summary>
    private int ShowRain(GameHost host, Storm? over, Complex here, float ratio, in DroneState me, int count, double delta)
    {
        if (over is not { } storm || me.Chosen * ratio > storm.Top * 0.9f) return count;
        float share = storm.At(here) * (0.3f + 0.14f * storm.Level);
        var eye = host.Camera.GlobalPosition;
        var wind = new Vector3(6, -42, 3) * new Vector3(0.5f * storm.Level, 1, 0.5f * storm.Level);
        _fallen += (wind - new Vector3(me.Velocity.X, 0, me.Velocity.Z)) * (float)delta;
        _fallen = new Vector3(Mathf.PosMod(_fallen.X, RainBox), Mathf.PosMod(_fallen.Y, RainBox), Mathf.PosMod(_fallen.Z, RainBox));
        var line = wind.Normalized() * 2.2f;
        foreach (var d in _drops.AsSpan(0, Drops * (1 + storm.Level) / 6))
        {
            var p = d + _fallen;
            var at = eye + new Vector3(p.X % RainBox, p.Y % RainBox, p.Z % RainBox) - Vector3.One * (RainBox / 2);
            _streaks.Put(count++, Vector3.Right * 0.012f, line, at, new Color(0.75f, 0.8f, 0.9f, 0.5f * share));
        }
        return count;
    }

    private sealed class Farthest : IComparer<(float Far, int, int)>
    {
        public static readonly Farthest First = new();
        public int Compare((float Far, int, int) a, (float Far, int, int) b) => a.Far.CompareTo(b.Far);
    }

    /// <summary>Many copies of a small mesh, sent to the GPU at once.</summary>
    private sealed partial class Cloud : MultiMeshInstance3D
    {
        private readonly int _stride = 16;
        private readonly float[] _buffer;

        public ShaderMaterial Look { get; }

        public Cloud(string shader, Mesh mesh, int most, bool custom)
        {
            Look = new ShaderMaterial { Shader = GD.Load<Shader>($"res://shaders/{shader}.gdshader"), RenderPriority = custom ? -2 : -1 }; // behind the wings
            Multimesh = new MultiMesh { TransformFormat = MultiMesh.TransformFormatEnum.Transform3D, UseCustomData = custom, UseColors = !custom, Mesh = mesh, InstanceCount = most };
            _buffer = new float[most * _stride];
            MaterialOverride = Look;
            CastShadow = ShadowCastingSetting.Off;
            CustomAabb = new Aabb(Vector3.One * -20000, Vector3.One * 40000);
        }

        /// <param name="x">First axis.</param>
        /// <param name="y">Second axis.</param>
        /// <param name="data">Colour or custom data.</param>
        public void Put(int i, Vector3 x, Vector3 y, Vector3 at, Color data)
        {
            var b = _buffer.AsSpan(i * _stride, _stride);
            (b[0], b[1], b[2], b[3]) = (x.X, y.X, 0, at.X);
            (b[4], b[5], b[6], b[7]) = (x.Y, y.Y, 0, at.Y);
            (b[8], b[9], b[10], b[11]) = (x.Z, y.Z, 1, at.Z);
            (b[12], b[13], b[14], b[15]) = (data.R, data.G, data.B, data.A);
        }

        public void Send(int count)
        {
            Visible = count > 0;
            Multimesh.VisibleInstanceCount = count;
            if (count > 0) RenderingServer.MultimeshSetBuffer(Multimesh.GetRid(), _buffer);
        }
    }
}
