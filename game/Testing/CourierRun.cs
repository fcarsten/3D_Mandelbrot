using Godot;
using Mandel.Core;
using Mandel.Engine;
using Mandel.Games;
using MandelbrotFlyer.Engine;

namespace MandelbrotFlyer.Testing;

/// <summary>"courier=&lt;folder&gt;": pictures of the start and all settlements. With "only=&lt;name&gt;,...", just those. With "legs", a bot delivers a parcel two times and fills the tank instead.</summary>
internal sealed class CourierRun(Main main, string folder) : AutoTest(main)
{
    private readonly record struct Shot(string Name, int Settlement, float Distance, float Height, float Pitch, double Time = Daylight.Morning, double Scale = 1, string Weather = "");

    private static readonly Shot[] All =
    [
        new("0", 0, 48, 9, -0.2f), new("0-above", 0, 30, 45, -1.0f), new("0-night", 0, 30, 6, -0.12f, 22), new("1", 1, 48, 9, -0.2f), new("1-close", 1, 16, 3, -0.05f),
        new("2", 2, 48, 9, -0.2f), new("2-evening", 2, 32, 7, -0.15f, 18.6), new("0-out3", 0, 48, 20, -0.35f, Scale: 3), new("0-out10", 0, 48, 25, -0.4f, Scale: 10), new("0-in", 0, 200, 9, -0.1f, Scale: 0.6),
        .. Enumerable.Range(3, 13).Select(i => new Shot($"{i}", i, 48, 9, -0.2f)),
        new("storm", 0, 60, 16, -0.05f, Scale: 8, Weather: "storm"), new("storm-in", 0, 60, 16, -0.05f, Scale: 8, Weather: "in"),
        new("storm-ahead", 0, 250, 14, -0.1f, Scale: 4, Weather: "ahead"), new("storm-crash", 0, 250, 14, -0.1f, Scale: 4, Weather: "in"),
        new("storm-night", 0, 60, 16, -0.05f, 22, Scale: 8, Weather: "storm"), new("storm-above", 0, 300, 9, 0.15f, Weather: "above"), .. Enumerable.Range(1, 5).Select(i => new Shot($"level{i}", 0, 250, 14, 0.02f, Scale: 4, Weather: $"{i}")), new("level1-above", 0, 250, 26, -0.25f, Scale: 4, Weather: "1"), new("level3-above", 0, 90, 27, -0.25f, Scale: 12, Weather: "3"),
        new("storm-home", 0, 300, 9, 0.05f, Weather: "home"), new("storm-dome", 0, 20, 5, 0.05f, Weather: "over"), new("storm-pad", 0, 0, 0, 0.05f, Weather: "over"),
        new("dome", 0, 130, 14, -0.1f, Scale: 4), new("dome-rim", 0, 50, 10, -0.1f, Scale: 4), new("dome-above", 0, 35, 25, -0.6f, Scale: 4), new("dome-far", 0, 110, 14, -0.1f, Scale: 12), new("dome-home", 0, 80, 9, -0.1f), new("dome-night", 0, 90, 12, -0.1f, 22, Scale: 4),
        new("contract", 0, 0, 0, -0.1f, Weather: "calm"), new("contract-map", 0, 600, 12, -0.1f, Scale: 4, Weather: "calm"),
        new("call", 0, 300, 12, -0.1f, Scale: 3, Weather: "calm"), new("call-map", 0, 600, 12, -0.1f, Scale: 3, Weather: "calm"), new("call-board", 0, 0, 0, -0.1f, Weather: "calm"), new("call-load", 0, 0, 0, -0.1f, Weather: "calm"),
        new("camp", 0, 16, 3, -0.12f, Weather: "calm"), new("camp-evening", 0, 24, 5, -0.15f, 19.2, Weather: "calm"), new("camp-far", 0, 250, 12, -0.1f, Scale: 2, Weather: "calm"), new("camp-full", 0, 0, 0, -0.15f, Weather: "calm"),
        new("wind", 0, 60, 18, -0.2f, Scale: 8, Weather: "wind"),
        new("map", 0, 600, 12, -0.1f, Scale: 6, Weather: "real"), new("map-start", 0, 600, 12, -0.1f, Scale: 3, Weather: "real"), new("map-far", 0, 600, 12, -0.1f, Scale: 30, Weather: "real"), new("map-storms", 0, 600, 12, -0.1f, Scale: 6, Weather: "ahead"), new("map-calm", 0, 600, 12, -0.1f, Scale: 6, Weather: "calm"),
    ];

    private static readonly string[]? Only = OS.GetCmdlineUserArgs().FirstOrDefault(a => a.StartsWith("only="))?[5..].Split(',');
    private static readonly Shot[] Shots = [.. All.Where(s => Only?.Contains(s.Name) ?? true)];

    private readonly List<double> _times = [], _shotTimes = [];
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
        if (!Flying) return base.NextInput() with { Forward = _index >= 0 && Shots[_index].Weather == "ahead" ? 1 : 0 };
        if (Carrier.Parcels.Count == 0 && _time is < 1.5 or > 3) return base.NextInput(); // looks at the board, or fills the tank
        var input = CourierBot.Work(Main.World, Main.Me, 0, true);
        Main.Pilot.Face(input.Heading, input.Pitch);
        return input;
    }

    public override void AfterFrame(double delta)
    {
        _time += delta;
        if (Flying) Fly(delta);
        else Look(delta);
    }

    private void Look(double delta)
    {
        if (!_standing) // the start, as a player sees it, with the locked settings
        {
            if (Main.Terrain.Busy || _time < 1.5) return;
            bool ok = Main.Me.State.Phase == FlightPhase.Landed && Main.Tuning.LandLocked && Main.Pilot.Choosing;
            GD.Print($"{(ok ? "ok  " : "FAIL")} starts on the pad");
            _bad = !ok;
            Save($"{folder}/start.png");
            _standing = true;
            SetWeather("", 0, 1);
            Carrier.Plan = Plan.DayOff; // otherwise the lists would hide the offers
            Carrier.Choice = Courier.WingsLine;
            _time = 0;
            return;
        }
        if (_index < 0)
        {
            if (_time < 0.5) return;
            Save($"{folder}/board-wings.png");
        }
        if (_index >= 0)
        {
            bool weather = Shots[_index].Weather != "";
            if (_time > 1.2) _shotTimes.Add(delta * 1000);
            if (Main.Terrain.Busy || _time < (Shots[_index].Name == "storm-crash" ? 9 : weather ? 2.4 : 0.8)) return;
            Save($"{folder}/{Shots[_index].Name}.png");
            _shotTimes.Sort();
            if (weather) GD.Print($"{Shots[_index].Name}: median {_shotTimes[_shotTimes.Count / 2]:0.0} ms per frame");
        }
        _time = 0;
        _shotTimes.Clear();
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
        SetWeather(shot.Weather, Courier.PlaceOf(view.Point), Courier.PlaceOf(s.Pad));
        (Carrier.Broken, Carrier.Hull, Carrier.Energy) = (false, 1, Courier.Tank);
        Carrier.Wings = (byte)(shot.Name == "map-far" ? 2 : shot.Name is "map-start" or "storm-ahead" or "storm-crash" ? 0 : 1);
        if (shot.Name is "storm-pad" or "contract") Main.World.Place(Main.Me, s.OnPad(Settlements[1]));
        else Main.World.Place(Main.Me, start with { View = view with { Width = view.Width * shot.Scale }, Height = shot.Height, Pitch = shot.Pitch });
        Main.Pilot.Cockpit = true;
        SetCall(shot);
        if (shot.Name.StartsWith("contract") && Carrier.Duties.Count == 0)
        {
            Carrier.Plan = Plan.Demanding;
            Carrier.Duties.AddRange(Carrier.Lists[(int)Plan.Demanding]);
        }
        if (shot.Name == "contract-map") Input.ParseInputEvent(new InputEventKey { PhysicalKeycode = Key.Space, Pressed = true });
        if (shot.Name.StartsWith("map") && Carrier.Parcels.Count == 0)
        {
            Carrier.Parcels.Add(new Parcel(Job.Between(Settlements, Cargo.Living, 0, 0, 3)));
            Carrier.Parcels.Add(new Parcel(Job.Between(Settlements, Cargo.Urgent, 0, 0, 4)));
            Carrier.Parcels.Add(new Parcel(Job.Between(Settlements, Cargo.Ordinary, 2, 0, 4)));
            Input.ParseInputEvent(new InputEventKey { PhysicalKeycode = Key.Space, Pressed = true });
        }
        Main.Tuning.Time.Value = shot.Time;
        Main.ApplyTuning();
    }

    /// <summary>An emergency, for the pictures that show one.</summary>
    private void SetCall(Shot shot)
    {
        Carrier.Call = null;
        bool camp = shot.Name.StartsWith("camp");
        if (!camp && !shot.Name.StartsWith("call")) return;
        Carrier.Parcels.Clear();
        var job = new Job(camp ? Cargo.Living : Cargo.Urgent, camp ? Job.Pilot : Job.FireEngine, (byte)(camp ? 1 : shot.Name == "call-load" ? 0 : 3), (byte)(camp ? 1 : 2), 160, 260);
        var place = camp ? ((Courier)Main.World.Game).Wilds(1, Main.World.Rules)!.Value : Settlements[job.From].View;
        Carrier.Call = new Call(job, place, camp ? 200 : 27) { State = camp || shot.Name is "call-load" or "call-map" ? CallState.Accepted : CallState.Ringing };
        if (shot.Name is "call-load" or "camp-full") foreach (int i in (int[])[0, 3, 4]) Carrier.Parcels.Add(new Parcel(Job.Between(Settlements, Cargo.Ordinary, i == 4 ? 2 : i == 3 ? 0 : 1, 0, 4)));
        if (shot.Name is "call-load" or "call-board") Main.World.Place(Main.Me, Settlements[0].OnPad(Settlements[1]));
        if (camp) Main.World.Place(Main.Me, new StartPoint(place.Move(0, shot.Distance) with { Width = place.Width * shot.Scale }, shot.Height, 0, shot.Pitch, Standing: shot.Name == "camp-full"));
        if (shot.Name == "call-map") Input.ParseInputEvent(new InputEventKey { PhysicalKeycode = Key.Space, Pressed = true });
    }

    /// <summary>Calm, except in the pictures that show weather.</summary>
    private void SetWeather(string kind, System.Numerics.Complex here, System.Numerics.Complex goal)
    {
        var way = goal == here ? 1 : (goal - here) / (goal - here).Magnitude;
        var side = way * System.Numerics.Complex.ImaginaryOne;
        ((Courier)Main.World.Game).Weather.Given = kind switch
        {
            "real" => null,
            "storm" => ([new Storm(here + way * 2100 + side * 500, 0, 800, 1, 4), new Storm(here + way * 4500 - side * 1900, 0, 900, 1, 5)], []),
            "ahead" => ([new Storm(here + way * 700, 0, 500, 1, 4), new Storm(here - way * 2000, 0, 500, 1, 2)], []),
            "in" => ([new Storm(here + way * 200, 0, 800, 1, 4)], []),
            "above" => ([new Storm(here + way * 500, 0, 700, 1, 2)], []),
            "home" => ([new Storm(here + way * 700, way * -12, 600, 1, 3)], []),
            "over" => ([new Storm(here + way * 200 + side * 100, side * 10, 600, 1, 4)], []),
            [>= '1' and <= '5'] => ([new Storm(here + way * 750 + side * 150, 0, 220 + 90 * (kind[0] - '0'), 1, kind[0] - '0')], []),
            "wind" => ([], [new AirStream(here - way * 1000 - side * 900, here + way * 1000 - side * 600, here + way * 2600 + side * 2500, 1)]),
            _ => ([], []),
        };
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
