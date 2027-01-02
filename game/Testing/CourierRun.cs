using Godot;
using Mandel.Core;
using Mandel.Engine;
using Mandel.Games;
using MandelbrotFlyer.Engine;

namespace MandelbrotFlyer.Testing;

/// <summary>"courier=&lt;folder&gt;": pictures of the start and all settlements. With "legs", a bot delivers a parcel two times and fills the tank instead.</summary>
internal sealed class CourierRun(Main main, string folder) : AutoTest(main)
{
    private readonly record struct Shot(string Name, int Settlement, float Distance, float Height, float Pitch, double Time = Daylight.Morning, double Scale = 1);

    private static readonly Shot[] Shots =
    [
        new("0", 0, 48, 9, -0.2f), new("0-above", 0, 30, 45, -1.0f), new("0-night", 0, 30, 6, -0.12f, 22), new("1", 1, 48, 9, -0.2f), new("1-close", 1, 16, 3, -0.05f),
        new("2", 2, 48, 9, -0.2f), new("2-evening", 2, 32, 7, -0.15f, 18.6), new("0-out3", 0, 48, 20, -0.35f, Scale: 3), new("0-out10", 0, 48, 25, -0.4f, Scale: 10), new("0-in", 0, 200, 9, -0.1f, Scale: 0.6),
        .. Enumerable.Range(3, 7).Select(i => new Shot($"{i}", i, 48, 9, -0.2f)),
        new("map", 0, 600, 12, -0.1f, Scale: 6),
    ];

    private readonly List<double> _times = [];
    private readonly bool _legs = OS.GetCmdlineUserArgs().Contains("legs");
    private int _index = -1, _leg, _skip;
    private double _time, _nextPicture;
    private float _least = Courier.Tank;
    private bool _landed, _bad;

    public override string Game => "courier";

    private bool _board;
    private bool _standing; // the start was captured
    private bool Flying => _index >= Shots.Length;
    private IReadOnlyList<Settlement> Settlements => ((Courier)Main.World.Game).Settlements;
    private Carrier Carrier => ((Courier)Main.World.Game).Find(Main.Me.Id)!;
    private int _goal; // where the parcel goes

    public override PilotInput NextInput()
    {
        if (!Flying) return base.NextInput();
        if (Carrier.Parcels.Count == 0 && _time is < 1.5 or > 3) return base.NextInput(); // looks at the board, or fills the tank
        var input = CourierBot.Work(Main.World, Main.Me, 0, true);
        Main.Pilot.Face(input.Heading, input.Pitch);
        return input;
    }

    public override void AfterFrame(double delta)
    {
        _time += delta;
        if (Flying) Fly(delta);
        else Look();
    }

    private void Look()
    {
        if (!_standing) // the start, as a player sees it, with the locked settings
        {
            if (Main.Terrain.Busy || _time < 1.5) return;
            bool ok = Main.Me.State.Phase == FlightPhase.Landed && Main.Tuning.LandLocked && Main.Pilot.Choosing;
            GD.Print($"{(ok ? "ok  " : "FAIL")} starts on the pad");
            _bad = !ok;
            Save($"{folder}/start.png");
            _standing = true;
        }
        if (_index >= 0)
        {
            if (Main.Terrain.Busy || _time < 0.8) return;
            Save($"{folder}/{Shots[_index].Name}.png");
        }
        _time = 0;
        if (++_index == Shots.Length && !_legs)
        {
            Quit(!_bad);
            return;
        }
        if (_legs) _index = Shots.Length;
        if (_index == Shots.Length)
        {
            Main.Tuning.Time.Value = Daylight.Morning;
            Main.ApplyTuning();
            return;
        }
        var shot = Shots[_index];
        var s = Settlements[shot.Settlement];
        var start = s.Approach(Main.World.Rules);
        var away = start.View.OffsetTo(s.Pad);
        double share = 1 - shot.Distance * shot.Scale / away.Magnitude; // of the way from the start to the pad
        var view = start.View.Move(away.Real * share, away.Imaginary * share);
        Main.World.Place(Main.Me, start with { View = view with { Width = view.Width * shot.Scale }, Height = shot.Height, Pitch = shot.Pitch });
        Main.Pilot.Cockpit = true;
        if (shot.Name == "map")
        {
            Carrier.Parcels.Add(new Parcel(Job.Between(Settlements, Cargo.Living, 0, 0, 3)));
            Carrier.Parcels.Add(new Parcel(Job.Between(Settlements, Cargo.Urgent, 0, 0, 4)));
            Carrier.Parcels.Add(new Parcel(Job.Between(Settlements, Cargo.Ordinary, 2, 0, 4)));
            Input.ParseInputEvent(new InputEventKey { PhysicalKeycode = Key.Space, Pressed = true });
        }
        Main.Tuning.Time.Value = shot.Time;
        Main.ApplyTuning();
    }

    private void Fly(double delta)
    {
        Main.Pilot.Cockpit = false;
        if (_skip > 0) _skip--;
        else if (_time > 1) _times.Add(delta * 1000);
        if (_leg == 0 && _time > _nextPicture)
        {
            Save($"{folder}/flight{_time:00}.png");
            _nextPicture = _time + 4;
            _skip = 2;
        }
        if (!_board && _time > 1)
        {
            Save($"{folder}/board.png");
            _board = true;
            _skip = 2;
        }
        _least = Math.Min(_least, Carrier.Energy);
        if (Carrier.Parcels.Count > 0) _goal = Carrier.Parcels[0].Job.To;
        bool there = Carrier.OnPad && Carrier.Parcels.Count == 0 && Carrier.Base == _goal && _time > 3;
        if (there && !_landed) GD.Print($"ok   delivered at {Settlements[_goal].Name} after {_time:0} s, least energy {_least:0}, credits {Carrier.Credits:0}");
        _landed = there;
        if (_time > 60)
        {
            GD.Print($"FAIL on the way to {Settlements[_goal].Name}");
            _bad = true;
        }
        if (!_bad && (!there || Carrier.Energy < Courier.Tank)) return;
        if (!_bad) Save($"{folder}/landed{_leg}.png");
        (_time, _least, _landed, _skip) = (0, Courier.Tank, false, 2);
        if (!_bad && ++_leg < 2) return;
        GD.Print($"{(_bad ? "FAIL" : "ok  ")} courier: {Summary(_times)}");
        Quit(!_bad);
    }
}
