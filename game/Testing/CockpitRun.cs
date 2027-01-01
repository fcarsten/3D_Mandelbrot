using Godot;
using Mandel.Engine;
using MandelbrotFlyer.Engine;

namespace MandelbrotFlyer.Testing;

/// <summary>"cockpit=&lt;folder&gt;": views from the seat of the large dragonfly in flight, by day and night, and of its head from outside.</summary>
internal sealed class CockpitRun : AutoTest
{
    private readonly record struct Shot(string Name, float Turn, float Pitch, float Forward = 0, float Right = 0, double Time = Daylight.Morning, float Outside = 0);

    private static readonly Shot[] Views =
    [
        new("ahead", 0, -0.12f), new("fast", 0, -0.12f, 1), new("left", 0.9f, -0.15f), new("right", -0.9f, -0.15f), new("up", 0, 0.45f),
        new("down", 0, -0.7f), new("lap", -0.3f, -1.25f), new("sideways", 0, -0.12f, 0, 1), new("dusk", 0, -0.12f, 1, 0, 19.3), new("night", 0, -0.12f, 1, 0, 0),
        new("front", 0, 0, Outside: 2.75f), new("side", 0, 0, Outside: 1.75f), new("nose", 0, 0, Outside: Mathf.Pi),
    ];

    private readonly string _folder;
    private int _index = -1;
    private double _time;
    private float _start;

    public CockpitRun(Main main, string folder) : base(main) => (_folder, CraftId) = (folder, Craft.Large);

    public override PilotInput NextInput() => new(_index < 0 ? 0 : Views[_index].Forward, _index < 0 ? 0 : Views[_index].Right, 0, 0, Main.Pilot.Heading, Main.Pilot.Pitch);

    public override void AfterFrame(double delta)
    {
        if (Main.Terrain.Busy && _time <= 0) return;
        _time += delta;
        var viewport = Main.GetViewport().GetViewportRid();
        if (_index < 0)
        {
            RenderingServer.ViewportSetMeasureRenderTime(viewport, true);
            GoTo(4);
            _start = Main.Me.State.Heading;
            Main.ShowOverlay(false);
        }
        else
        {
            var v = Views[_index];
            if (v.Outside != 0)
            {
                var drone = new Vector3(0, Main.Shown.Y, 0);
                var head = drone + new Vector3(0, 0, -0.9f).Rotated(Vector3.Up, Main.Shown.Heading);
                Main.Camera.Transform = new Transform3D(Basis.Identity, head + new Vector3(0, 0.25f, 2.1f).Rotated(Vector3.Up, Main.Shown.Heading + v.Outside)).LookingAt(head);
            }
            if (_time < 1.3) return;
            GD.Print($"{v.Name}: GPU {RenderingServer.ViewportGetMeasuredRenderTimeGpu(viewport):0.0} ms");
            Save($"{_folder}/{_index:00}-{v.Name}.png");
        }
        if (++_index == Views.Length)
        {
            Quit(true);
            return;
        }
        var next = Views[_index];
        _time = 1e-9;
        Main.Pilot.Cockpit = next.Outside == 0;
        Main.Pilot.Face(_start + next.Turn, next.Pitch);
        Main.Tuning.Time.Value = next.Time;
        Main.ApplyTuning();
    }
}
