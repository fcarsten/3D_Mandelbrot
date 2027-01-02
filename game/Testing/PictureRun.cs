using Godot;
using Mandel.Engine;
using MandelbrotFlyer.Engine;

namespace MandelbrotFlyer.Testing;

/// <summary>"pictures=&lt;folder&gt;": flights with the small map in the corner, without texts, for the README.</summary>
internal sealed class PictureRun(Main main, string folder) : AutoTest(main)
{
    private readonly record struct Shot(string Name, int Place, byte Craft, bool Cockpit = false, float Pitch = -0.2f, float Turn = 0, double Time = Daylight.Morning);

    private static readonly Shot[] Shots =
    [
        new("small", 4, Craft.Small), new("small-seahorse", 1, Craft.Small, Pitch: -0.3f, Turn: 0.4f), new("small-spiral", 7, Craft.Small, Pitch: -0.35f), new("small-evening", 3, Craft.Small, Time: 18.4),
        new("large", 4, Craft.Large, Turn: -0.3f), new("large-spiral", 7, Craft.Large, Pitch: -0.35f), new("cockpit", 4, Craft.Large, true, -0.3f), new("cockpit-seahorse", 1, Craft.Large, true, -0.47f, 0.25f),
    ];

    private int _index = -1;
    private double _time;

    public override PilotInput NextInput() => new(_index < 0 ? 0 : 0.5f, 0, 0, 0, Main.Pilot.Heading, Main.Pilot.Pitch);

    public override void AfterFrame(double delta)
    {
        if (_index >= 0)
        {
            var shot = Shots[_index];
            Main.Pilot.Face(Main.Me.State.Heading, shot.Pitch);
            if (!Main.Terrain.Busy) _time += delta;
            if (_time < 2) return; // flying for a moment, so that the craft leans and the camera has settled
            Save($"{folder}/{shot.Name}.png");
        }
        if (++_index == Shots.Length)
        {
            Quit(true);
            return;
        }
        var next = Shots[_index];
        _time = 0;
        CraftId = next.Craft;
        GoTo(next.Place);
        Main.Me.State.Heading += next.Turn;
        Main.Pilot.Cockpit = next.Cockpit;
        Main.Hud.Visible = false;
        Main.Tuning.Map.Value = MapView.Small;
        Main.Tuning.Time.Value = next.Time;
        Main.ApplyTuning();
    }
}
