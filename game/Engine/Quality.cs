using Godot;

namespace MandelbrotFlyer.Engine;

/// <param name="Scale">Resolution of the landscape, as a share of that of the window. Texts stay sharp.</param>
/// <param name="ShadowParts">The view is divided into parts with a shadow map each, for which all the land is drawn again: 0, 2 or 4.</param>
/// <param name="CoarseLand">Draws the land with a quarter of the triangles. Its surface still shows all detail.</param>
/// <param name="CloudShare">Of the steps set by "Cloud quality".</param>
public sealed record QualityLevel(string Name, float Scale, Viewport.Msaa Smoothing, int ShadowParts, int ShadowSize, float ShadowReach, bool CoarseLand,
    bool Corners, bool Bounce, bool Mirror, float CloudShare)
{
    /// <summary>From fast to beautiful.</summary>
    public static readonly QualityLevel[] All =
    [
        new("Lowest", 0.5f, Viewport.Msaa.Disabled, 0, 2048, 150, true, false, false, false, 0.5f),
        new("Low", 0.6f, Viewport.Msaa.Disabled, 2, 2048, 150, true, false, false, false, 0.5f),
        new("Medium", 0.77f, Viewport.Msaa.Msaa2X, 2, 4096, 250, true, true, false, false, 0.75f),
        new("High", 1, Viewport.Msaa.Msaa2X, 2, 4096, 350, true, true, true, true, 1),
        new("Highest", 1, Viewport.Msaa.Msaa4X, 4, 4096, 350, false, true, true, true, 1),
    ];
}

/// <summary>
/// Decides how elaborately the picture is drawn. Automatic: goes down if the graphics card cannot keep up 60 pictures a second, and up
/// if it is mostly idle. A level that was too slow is tried again only after the card has been idle for a while, longer each time, so that
/// the picture does not go back and forth.
/// </summary>
public sealed class Quality
{
    public const int Automatic = -1;
    private const string File = "user://quality.cfg";
    private const double Period = 1.5, Settling = 1; // seconds
    private const double FirstPatience = 10;
    private const double Slow = 1 / 57.0, BusyGpu = 12, IdleGpu = 9; // seconds per frame; milliseconds of the graphics card

    private readonly bool _remember;
    private readonly Action _changed;
    private int _choice, _limit = QualityLevel.All.Length - 1;
    private double _time = -Settling, _gpu, _idle, _patience = FirstPatience; // seconds
    private int _frames;
    private Vector2I _size;

    /// <param name="remember">False for tests: these always use the same level.</param>
    public Quality(bool remember, int level, Action changed)
    {
        (_remember, _changed, _choice, Index) = (remember, changed, level, level);
        if (!remember) return;
        var f = new ConfigFile();
        f.Load(File);
        int top = QualityLevel.All.Length - 1;
        // Graphics in the processor are so much slower that it is better to begin further down.
        int first = RenderingServer.GetVideoAdapterType() == RenderingDevice.DeviceType.IntegratedGpu ? 1 : top;
        _choice = Math.Clamp(f.GetValue("quality", "choice", Automatic).AsInt32(), Automatic, top);
        Index = _choice >= 0 ? _choice : Math.Clamp(f.GetValue("quality", "found", first).AsInt32(), 0, top);
    }

    public int Index { get; private set; }
    public QualityLevel Level => QualityLevel.All[Index];

    /// <summary>Number of a level, or <see cref="Automatic"/>.</summary>
    public int Choice
    {
        get => _choice;
        set
        {
            _choice = value;
            _limit = QualityLevel.All.Length - 1;
            Use(value >= 0 ? value : Index);
        }
    }

    private void Use(int index)
    {
        bool other = index != Index;
        Index = index;
        Restart();
        if (_remember)
        {
            var f = new ConfigFile();
            f.SetValue("quality", "choice", _choice);
            f.SetValue("quality", "found", Index);
            f.Save(File);
        }
        if (other) _changed();
    }

    private void Restart() => (_time, _gpu, _frames) = (-Settling, 0, 0);

    /// <summary>Measures this frame. Call it once in each.</summary>
    /// <param name="steady">False while the speed says nothing, or the picture must not change.</param>
    public void Measure(Viewport view, bool steady, double delta)
    {
        if (_choice != Automatic) return;
        var size = view.GetWindow().Size;
        if (size != _size)
        {
            if (_size != default) (_limit, _patience) = (QualityLevel.All.Length - 1, FirstPatience);
            _size = size;
            Restart();
        }
        if (!steady || delta > 1) // a pause, as while the window is moved
        {
            Restart();
            return;
        }
        var id = view.GetViewportRid();
        RenderingServer.ViewportSetMeasureRenderTime(id, true);
        if ((_time += delta) < 0) return;
        _frames++;
        _gpu += RenderingServer.ViewportGetMeasuredRenderTimeGpu(id);
        if (_time < Period || _frames < 5) return;
        double gpu = _gpu / _frames, frame = _time / _frames;
        // Something else may have kept the card busy.
        _idle = gpu < IdleGpu && Index == _limit ? _idle + _time : 0;
        if (_idle > _patience && _limit < QualityLevel.All.Length - 1) (_limit, _idle) = (_limit + 1, 0);
        (int index, _limit) = Next(Index, _limit, gpu, frame);
        if (index < Index) _patience *= 2;
        if (index != Index) Use(index);
        (_time, _gpu, _frames) = (Math.Min(_time, 0), 0, 0);
    }

    /// <summary>The level to use after a measurement, and the best one that may still be tried.</summary>
    /// <param name="gpu">Milliseconds of the graphics card for a picture.</param>
    /// <param name="frame">Seconds from picture to picture. A card that is not fully used may run slowly to save power, so that its time alone says little.</param>
    public static (int Index, int Limit) Next(int index, int limit, double gpu, double frame)
    {
        if (frame > Slow && gpu > BusyGpu && index > 0)
        {
            int steps = gpu > 45 ? 3 : gpu > 25 ? 2 : 1;
            index = Math.Max(index - steps, 0);
            return (index, steps == 1 ? index : Math.Min(limit, index + steps - 1));
        }
        return (gpu < IdleGpu && index < limit ? index + 1 : index, limit);
    }
}
