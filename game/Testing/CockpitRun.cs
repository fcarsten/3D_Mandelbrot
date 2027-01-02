using Godot;
using Mandel.Engine;
using MandelbrotFlyer.Engine;

namespace MandelbrotFlyer.Testing;

/// <summary>"cockpit=&lt;folder&gt;": views from the seat of the large dragonfly in flight, by day and night, and of its head from outside. Also checks that the sliders move eyes and instruments.</summary>
internal sealed class CockpitRun : AutoTest
{
    private readonly record struct Shot(string Name, float Turn, float Pitch, float Forward = 0, float Right = 0, double Time = Daylight.Morning, float Outside = 0, float Above = 0, float Aside = 0);

    private static readonly Shot[] Views =
    [
        new("ahead", 0, -0.12f), new("fast", 0, -0.12f, 1), new("left", 0.9f, -0.15f), new("right", -0.9f, -0.15f), new("up", 0, 0.45f),
        new("down", 0, -0.7f), new("lap", -0.3f, -1.25f), new("sideways", 0, -0.12f, 0, 1), new("dusk", 0, -0.12f, 1, 0, 19.3), new("night", 0, -0.12f, 1, 0, 0),
        new("front", 0, 0, Outside: 2.75f), new("side", 0, 0, Outside: 1.75f), new("nose", 0, 0, Outside: Mathf.Pi), new("post", 0, -0.35f, Aside: 30), new("post above", 0, 0.5f, Aside: 30), new("low sun", 0.9f, -0.3f, Time: 7), new("shadow seated", 0, 0, Time: 11, Above: 9), new("shadow", 0, 0, Time: 11, Outside: 1, Above: 9), new("fitted", 0, -0.12f),
    ];

    private readonly string _folder;
    private int _index = -1;
    private double _time;
    private float _start;
    private bool _ok = true, _sat = true;
    private Vector3 _eye;

    public CockpitRun(Main main, string folder) : base(main) => (_folder, CraftId) = (folder, Craft.Large);

    private bool Flying => _index >= 0 && _index < Views.Length;

    public override PilotInput NextInput() => new(Flying ? Views[_index].Forward : 0, Flying ? Views[_index].Right : 0, 0, 0, Main.Pilot.Heading, Main.Pilot.Pitch);

    public override void AfterFrame(double delta)
    {
        if (Main.Terrain.Busy && _time <= 0) return;
        _time += delta;
        var viewport = Main.GetViewport().GetViewportRid();
        if (_index == Views.Length)
        {
            Fitted();
            Quit(_ok);
            return;
        }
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
            if (_sat)
            {
                bool usual = Math.Abs(Main.Pilot.Pitch - Model.SeatPitch) < 1e-4f && Main.Pilot.Pitch < -0.4f;
                _ok &= usual;
                _sat = false;
                GD.Print($"{(usual ? "ok  " : "FAIL")} looks {Mathf.RadToDeg(Main.Pilot.Pitch):0} degrees up after sitting down");
            }
            Main.Pilot.Face(_start + v.Turn, v.Pitch);
            if (v.Above > 0) // the shadow on the ground must be the same with and without the pilot's view
            {
                var at = new Vector3(0, Main.Shown.Y, 0);
                for (int i = 0; i < 400 && at.Y > Main.Surface(at.X, at.Z); i++) at += Model.Light * 0.1f;
                Main.Camera.Transform = new Transform3D(Basis.Identity, at + new Vector3(0.1f, v.Above, 2)).LookingAt(at);
            }
            else if (v.Outside != 0)
            {
                var drone = new Vector3(0, Main.Shown.Y, 0);
                var head = drone + new Vector3(0, 0, -0.9f).Rotated(Vector3.Up, Main.Shown.Heading);
                Main.Camera.Transform = new Transform3D(Basis.Identity, head + new Vector3(0, 0.25f, 2.1f).Rotated(Vector3.Up, Main.Shown.Heading + v.Outside)).LookingAt(head);
            }
            if (_time < (v.Time == 7 ? 0.5 : 1)) return;
            GD.Print($"{v.Name}: GPU {RenderingServer.ViewportGetMeasuredRenderTimeGpu(viewport):0.0} ms");
            Save($"{_folder}/{_index:00}-{v.Name}.png");
        }
        if (_index == Views.Length - 1)
        {
            // One frame later without the shift, before the craft has swayed
            _eye = Model.Eye!.Value;
            var (sliders, debug) = (Main.FindChildren("*", "PanelContainer", true, false).OfType<FittingPanel>().First(), Main.FindChildren("*", "Label", true, false).OfType<DebugDisplay>().First());
            bool apart = sliders.Visible && debug.Visible && !sliders.GetGlobalRect().Intersects(debug.GetGlobalRect());
            _ok &= apart;
            GD.Print($"{(apart ? "ok  " : "FAIL")} debug display beside the sliders");
            Main.Fit.EyeUp.Value = 0;
            _index++;
            return;
        }
        _index++;
        var next = Views[_index];
        _time = 1e-9;
        Main.Pilot.Cockpit = next.Outside == 0;
        Main.Pilot.Face(_start + next.Turn, next.Pitch);
        Main.Fit.Turn.Value = next.Aside;
        Main.Fit.Angle.Value = next.Aside > 0 ? 50 : 65;
        Main.Tuning.Time.Value = next.Time;
        Main.ApplyTuning();
        if (next.Name != "fitted") return;
        (Main.Fit.EyeRight.Value, Main.Fit.EyeUp.Value, Main.Fit.EyeBack.Value, Main.Fit.Pitch.Value, Main.Fit.Angle.Value) = (0, 10, 0, -10, 75);
        (Main.Fit.PanelRight.Value, Main.Fit.PanelUp.Value, Main.Fit.PanelBack.Value, Main.Fit.PanelSize.Value) = (-5, 5, 10, 80);
        Main.ShowOverlay(true);
        Main.ShowFitting(true);
        Main.Tuning.Debug.Value = 1;
    }

    private Dragonfly Model => Main.GetChildren().OfType<Dragonfly>().First();

    private void Fitted()
    {
        float rise = _eye.Y - Model.Eye!.Value.Y;
        bool moved = Math.Abs(rise - 0.1f) < 0.01f && Main.Camera.Fov == 75;
        _ok &= moved;
        GD.Print($"{(moved ? "ok  " : "FAIL")} eyes moved up by {rise:0.00} m, view {Main.Camera.Fov} degrees");

        // Saved and read again
        var fit = Main.Fit;
        fit.File = "user://cockpit-test.cfg";
        fit.Load();
        var wanted = fit.Sliders.Select((s, i) => s.Value = Math.Clamp(s.Default + 1.5 * i, s.Min, s.Max)).ToArray();
        fit.Save(-0.2f);
        foreach (var s in fit.Sliders) s.Value = s.Default;
        fit.Load();
        bool same = fit.Sliders.Select(s => s.Value).SequenceEqual(wanted);
        string path = ProjectSettings.GlobalizePath(fit.File);
        GD.Print($"{(same ? "ok  " : "FAIL")} saved: {System.IO.File.ReadAllText(path).Replace('\n', ';')}");
        System.IO.File.Delete(path);
        _ok &= same;
    }
}
