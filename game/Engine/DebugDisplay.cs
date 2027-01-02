using System.Globalization;
using Godot;
using Mandel.Core;
using Mandel.Engine;

namespace MandelbrotFlyer.Engine;

/// <summary>Speed of the program, and the exact position of the drone. Off by default; F3 or a slider shows it.</summary>
public partial class DebugDisplay : Label
{
    private const double Interval = 0.5; // seconds between changes of the frame times, to keep them readable

    private double _time, _worst, _gpu, _cpu;
    private int _frames;
    private readonly string _version = $"Version {ProjectSettings.GetSetting("application/config/version").AsString()}\n";
    private string _speed = "";

    public override void _Ready()
    {
        MouseFilter = MouseFilterEnum.Ignore;
        Visible = false;
        AddThemeFontOverride("font", new SystemFont { FontNames = ["Consolas", "monospace"] });
        AddThemeFontSizeOverride("font_size", 15);
        AddThemeStyleboxOverride("normal", new StyleBoxFlat
        {
            BgColor = new Color(0, 0, 0, 0.55f), ContentMarginLeft = 10, ContentMarginRight = 10, ContentMarginTop = 6, ContentMarginBottom = 6,
        });
    }

    /// <param name="surface">Surface height below the drone.</param>
    /// <param name="loading">Whether land is still being computed.</param>
    /// <param name="beside">Panel in the same corner; the display moves aside while it is open.</param>
    /// <param name="quality">Shown with the speed.</param>
    /// <param name="work">Milliseconds that the program itself needed for the last frame.</param>
    public void Show(bool visible, in DroneState s, float surface, bool loading, Control beside, double work, Quality quality, double delta)
    {
        var viewport = GetViewport().GetViewportRid();
        if (visible != Visible)
        {
            Visible = visible;
            if (visible) RenderingServer.ViewportSetMeasureRenderTime(viewport, true);
            (_time, _worst, _gpu, _cpu, _frames, _speed) = (0, 0, 0, 0, 0, "measuring\n");
        }
        if (!visible) return;

        _frames++;
        _time += delta;
        _worst = Math.Max(_worst, delta);
        _gpu += RenderingServer.ViewportGetMeasuredRenderTimeGpu(viewport);
        _cpu += work + RenderingServer.GetFrameSetupTimeCpu() + RenderingServer.ViewportGetMeasuredRenderTimeCpu(viewport);
        if (_time >= Interval)
        {
            _speed = Plain($"{_frames / _time:0} fps   frame {_time / _frames * 1000:0.0} ms, worst {_worst * 1000:0.0}\nGPU {_gpu / _frames:0.0} ms   CPU {_cpu / _frames:0.0} ms\nQuality {quality.Level.Name}{(quality.Choice < 0 ? ", automatic" : "")}\n");
            (_time, _worst, _gpu, _cpu, _frames) = (0, 0, 0, 0, 0);
        }

        // As many digits as it takes to tell places apart that are a tenth of a unit from each other
        var (re, im) = s.View.Point.ToDecimal(Math.Max(3, (int)Math.Ceiling(1 - Math.Log10(s.View.Unit))));
        const float degrees = 180 / MathF.PI;
        Text = _version + _speed + Plain($"Re {re}\nIm {im}\nWidth {s.View.Width:0.000e+0}\n")
            + Plain($"Height {s.Y:0.0}, above ground {s.Y - surface:0.0}\n")
            + Plain($"Heading {Mathf.PosMod(Mathf.RoundToInt(-s.Heading * degrees), 360)}°, pitch {s.Pitch * degrees:0}°, speed {s.Velocity.Length():0.0}")
            + (loading ? "\nLoading land" : "");
        Size = Vector2.Zero; // as small as the text allows
        Position = new Vector2(beside.Visible ? beside.Position.X + beside.Size.X + 14 : 14, 14);
    }

    private static string Plain(FormattableString s) => s.ToString(CultureInfo.InvariantCulture);
}
