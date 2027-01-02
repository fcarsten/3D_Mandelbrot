using Godot;
using Mandel.Engine;
using Mandel.Games;
using MandelbrotFlyer.Engine;

namespace MandelbrotFlyer.Games;

/// <summary>Display and sound of <see cref="Courier"/>.</summary>
public partial class CourierView : GameView
{
    private static readonly Color[] Roofs = [new("c4553a"), new("3f8f6b"), new("d09a3c"), new("7a5a8c"), new("a8763e")];
    private static readonly Color Good = new("7dff9a"), Low = new("ffb35c");

    /// <summary>For everything about the contract.</summary>
    public static readonly Color Duty = new("62b6ff");

    /// <summary>For emergencies.</summary>
    public static readonly Color Alarm = new("ff7d70");

    private readonly ShaderMaterial _material = new() { Shader = GD.Load<Shader>("res://shaders/building.gdshader") };
    private readonly SettlementKit?[] _kits = new SettlementKit?[Roofs.Length];
    private readonly List<SettlementView> _settlements = [];
    private readonly CourierMap _map = new();
    private readonly WeatherView _weather = new();
    private CampView? _camp;
    private double _nextRing;
    private bool _inStorm;
    private double _nextAlarm;
    private bool _showMap = true, _stood;
    private (int Count, int Pay, bool Late) _delivered; // in this frame
    private double _time;
    private bool _hurried;
    private bool _warned;

    public override IEnumerable<ShaderMaterial> Materials => [_material, .. _weather.Materials];

    private Courier Game => (Courier)Host.World.Game;

    public override void Show(in DroneState me, double delta)
    {
        if (Game.Find(Host.Me.Id) is not { } carrier) return;
        _time += delta;
        if (_map.GetParent() == null)
        {
            Host.Hud.AddChild(_map);
            Host.Hud.MoveChild(_map, 0);
            AddChild(_weather);
        }
        Build();
        _material.SetParameter("lamps", Host.Lamps);
        var near = _settlements.OrderBy(s => s.Place.Distance(Host.Me.State.View)).Take(4).ToArray();
        for (int i = 0; i < _settlements.Count; i++)
        {
            var s = _settlements[i];
            bool close = s == near[0] || s == near[1];
            s.Visible = Game.AreaOf(i) <= carrier.Wings || s.Place.Distance(Host.Me.State.View) < 3000; // others are still to be discovered
            if (!s.Visible) continue;
            s.Show(Host, me, CallsFrom(i, carrier) ? Mark.Help : carrier.Parcels.Any(p => p.Job.To == i) ? Mark.Goal : carrier.Duties.Any(d => d.State == DutyState.Waiting && d.Job.From == i) ? Mark.Fetch : !close ? Mark.BeamOnly : carrier.Parcels.Count > 0 ? Mark.Minor : Mark.Normal, delta);
        }
        if (_camp == null) AddChild(_camp = new CampView(_material));
        _camp.Show(Host, me, carrier.Call, delta);
        _weather.Show(Host, Game, me, delta);
        Host.Scatter.Clearings.Clear();
        Host.Scatter.Clearings.AddRange(near.Select(s => s.Clearing));
        ShowTexts(me, carrier);
        ShowParcels(me, carrier);
        ShowCall(me, carrier);
        ShowBoard(me, carrier);
        if (_delivered.Count > 0)
            Host.Hud.Say($"Delivered{(_delivered.Count > 1 ? $" {_delivered.Count} parcels" : "")}{(_delivered.Late ? " late" : "")}: {_delivered.Pay} credits", 5);
        _delivered = default;
    }

    /// <summary>Whether a settlement is the next goal of an emergency.</summary>
    private static bool CallsFrom(int settlement, Carrier c) => c.Call is { } call
        && (call.State == CallState.Aboard ? call.Job.To == settlement : call is { State: CallState.Accepted, Person: false } && call.Job.From == settlement);

    /// <summary>What a settlement says when it calls: what has happened, and what to do.</summary>
    private (string News, string Task) Story(Job job)
    {
        string at = Game.Settlements[job.To].Name, from = Game.Settlements[job.From].Name;
        return job.Kind == Cargo.Living ? (job.Name == Job.Pilot ? $"A pilot has come down near {at}" : $"A hiker is lost near {at}", $"Find them and bring them to {at}")
            : (job.Name switch { Job.FireEngine => $"Fire in {at}!", Job.Tarpaulins => $"A storm has torn the roofs of {at}", _ => $"People are ill in {at}" }, $"Fetch {job.What.ToLowerInvariant()} from {from}");
    }

    private static string Leaving(List<Parcel> parcels) =>
        $"{string.Join(", ", parcels.Select(x => x.Job.What))}{(parcels.Sum(Courier.LeaveCost) is > 0 and var cost ? $" (-{cost} credits)" : "")}";

    /// <summary>The radio, and help on the spot. On a pad, the board shows the call.</summary>
    private void ShowCall(in DroneState me, Carrier c)
    {
        if (c.Call is not { } call) return;
        if (call.State == CallState.Ringing)
        {
            if (_time > _nextRing)
            {
                Host.Tones.Play(1320, 1320, 0.12f, -16);
                Host.Tones.Play(990, 990, 0.25f, -16);
                _nextRing = _time + 2.5;
            }
            if (c.OnPad) return;
            var (news, task) = Story(call.Job);
            double way = call.Place.OffsetTo(me.View.Point).Magnitude * call.Place.Unit / Settlement.Unit, rest = call.Place.OffsetTo(Game.Settlements[call.Job.To].Pad).Magnitude;
            Host.Hud.Say($"Radio: {news}\n{task}\n{way / 1000:0.0} km, then {rest / 1000:0.0} km, in {Clock(call.Job.Time)} min for {call.Job.Pay} credits\nD-pad right / period: help      D-pad left / comma: refuse      {call.Left:0} s", 0.1);
        }
        else if (Courier.AtPerson(me, c))
        {
            var leaving = Courier.ToLeave(c, call.Job.Size);
            Host.Hud.Say(leaving == null ? "No room in the hold" : (c.Asking > 0 ? "Sure? " : "No room in the hold. ") + $"Back / Enter{(c.Asking > 0 ? " again" : "")}: leave behind {Leaving(leaving)}", 0.1);
        }
    }

    /// <summary>Settlements may be added at any time.</summary>
    private void Build()
    {
        var all = Game.Settlements;
        for (int i = 0; i < all.Count; i++)
        {
            if (i < _settlements.Count && ReferenceEquals(_settlements[i].Place, all[i])) continue;
            var view = new SettlementView(all[i], Host.World.Rules, _kits[i % Roofs.Length] ??= new SettlementKit(Roofs[i % Roofs.Length]), _material);
            AddChild(view);
            if (i == _settlements.Count) _settlements.Add(view);
            else
            {
                _settlements[i].QueueFree();
                _settlements[i] = view;
            }
        }
    }

    public override void _UnhandledInput(InputEvent e)
    {
        if (e.IsPressed() && !e.IsEcho() && e is InputEventKey { PhysicalKeycode: Key.Space } or InputEventJoypadButton { ButtonIndex: JoyButton.Y }) _showMap = !_showMap;
    }

    private void ShowTexts(in DroneState me, Carrier carrier)
    {
        var zone = Courier.ZoneOf(me);
        var (near, distance) = Game.Nearest(me);
        bool low = carrier.Energy < 20;
        var bar = low ? _time % 0.6 < 0.3 ? Colors.Red : Low : Good;
        Host.Hud.SetGauge("Energy", carrier.Energy / Courier.Tank, null, bar);
        double scale = me.View.Width / Courier.HomeWidth;
        bool pad = zone == Zone.Home && distance < Courier.PadRadius;
        string where = zone switch
        {
            Zone.Travel => $"Fast travel, {scale:0.0} times out",
            Zone.Dive => $"Dive, {1 / scale:0.0} times in",
            _ => distance < Courier.NoDiving ? Game.Settlements[near].Name : "Home scale",
        };
        string advice = carrier.Broken ? "The craft is broken"
            : zone != Zone.Home ? carrier.Energy <= 0 ? "The tank is empty. Back to home scale." : $"{Game.CostOf(me, carrier):0.0} energy per second{Air(me)}"
            : pad && me.Phase == FlightPhase.Landed ? carrier.Energy >= Courier.Tank ? $"The tank is full{Standing(carrier)}" : carrier.Credits > 0 ? $"Filling the tank{Standing(carrier)}" : "No money to fill the tank"
            : pad ? "Keep going down to land" : low ? "Land at a settlement to fill the tank" : "";
        Host.Hud.SetGameText($"Day {Game.Day + 1}      {where}      {Money(carrier)}\n{advice}");
        Host.Hud.SetHint(carrier.OnPad ? "" : "Domes lead to settlements: fly in to arrive, above to pass over\nY / Space: map of the world   LB / Z: fast travel      RB / X: dive      Back / Enter: call the rescue");

        WarnOfStorms(me, carrier);

        if (Host.Me.State.ZoomStop == ZoomStop.NotAllowed) Host.Hud.Say(Reason(zone), 0.7); // instead of the general message
        if (carrier.Energy is > 0 and < 20 && zone != Zone.Home)
        {
            if (!_warned) Host.Tones.Play(880, 660, 0.4f, -14);
            _warned = true;
        }
        else if (carrier.Energy > 30) _warned = false;
    }

    /// <summary>Colour of the sign for a storm of a level.</summary>
    public static Color Danger(int level) => Levels[level - 1].Color;

    private static readonly (string Name, Color Color)[] Levels = [("Shower", new("f0ec9a")), ("Squall", new("ffcf33")), ("Storm", new("ff962e")), ("Severe storm", new("ff4a38")), ("Hurricane", new("d45cff"))];

    private void WarnOfStorms(in DroneState me, Carrier carrier)
    {
        Host.Map.Dangers.Clear();
        var here = Courier.PlaceOf(me.View.Point);
        float ratio = (float)(me.View.Width / Courier.HomeWidth);
        foreach (var s in Game.Weather.Storms)
            Host.Map.Dangers.Add(new Danger((float)(s.Middle.Real - here.Real) / ratio, (float)(s.Middle.Imaginary - here.Imaginary) / ratio, s.Radius / ratio, s.Strength, Danger(s.Level), $"{s.Level}"));

        if (carrier.Broken)
        {
            Host.Hud.Warn($"Crashed! Back / Enter: call the rescue, {Courier.RescuePrice + Courier.RepairPrice:0} credits", true);
            _inStorm = false;
            return;
        }
        string hull = carrier.Hull < 1 ? $"   Hull {carrier.Hull * 100:0}%" : "";
        void Warn(in Storm s, string text, bool urgent = false) => Host.Hud.Warn($"{Levels[s.Level - 1].Name}, level {s.Level}{text}{hull}", urgent, $"{s.Level}", Danger(s.Level));
        bool home = Courier.ZoneOf(me) != Zone.Travel, landed = me.Phase != FlightPhase.Flying;
        var ahead = Game.StormAhead(me, home ? 20 : 7);
        var over = Game.StormOver(here);
        bool inside = Game.StormOf(me) is { } f && f.Force > 0.1f * f.Storm.Force;
        if (inside)
        {
            var s = Game.StormOf(me)!.Value.Storm;
            Warn(s, home ? "! Land at once" : s.ToTheGround ? "! Turn away, or land" : "! Climb, or zoom in to pass below", true);
        }
        else if (landed || Game.InDome(me))
        {
            string safe = landed ? "You are safe on the ground" : "The dome protects you";
            if (over is { ToTheGround: true } o) Warn(o, $". {safe}{(o.Leaves(here) is > 0 and < 600 and var left ? $", it passes in {Clock(left)}" : "")}");
            else if (ahead is { } next) Warn(next.Storm, $" in {Clock(next.Time)}. {safe}");
            else if (hull != "" && !carrier.OnPad) Host.Hud.Warn(hull.Trim() + ". Any landing pad repairs it", false);
        }
        else if (ahead is { } next)
            Warn(next.Storm, $" in {Math.Ceiling(next.Time):0} s. " + (home ? "Land, or get away" : Courier.ClearsTop(next.Storm, carrier.Wings) ? "Go around, or climb above it"
                : next.Storm.ToTheGround ? "Go around, or land" : "Go around, or zoom in to pass below"));
        else if (home && over is { } weak) Warn(weak, " above. Do not zoom out here");
        else if (hull != "") Host.Hud.Warn(hull.Trim() + ". Any landing pad repairs it", false);
        if (inside && _time > _nextAlarm)
        {
            Host.Tones.Play(620, 460, 0.28f, -13);
            _nextAlarm = _time + 1.1;
        }
        if (inside != _inStorm && inside) _nextAlarm = Math.Min(_nextAlarm, _time);
        _inStorm = inside;
    }

    /// <summary>What the air does to the player, in words.</summary>
    private string Air(in DroneState me)
    {
        if (Game.StormAt(me) > 0.1f) return ", in a storm";
        var wind = Game.WindAt(me);
        if (wind.Length() < 2) return "";
        var (sin, cos) = MathF.SinCos(Host.Pilot.Heading);
        float along = (-wind.X * sin - wind.Y * cos) / wind.Length();
        return along > 0.5f ? ", tailwind" : along < -0.5f ? ", headwind" : ", wind from the side";
    }

    private static string Standing(Carrier c) => $"      Reputation here: {Courier.StandingOf(c, c.Base):0} of {Courier.MostStanding:0}, energy for {Courier.EnergyPriceOf(c):0.00} credits";

    private static string Money(Carrier c) => $"{c.Credits:0} credits" + (c.Debt >= 0.5f ? $", {c.Debt:0} debt" : "");

    public static string Clock(float seconds) => $"{(int)seconds / 60}:{(int)seconds % 60:00}";

    private void ShowParcels(in DroneState me, Carrier carrier)
    {
        if (carrier.Asking > 0 && !carrier.OnPad && !Courier.AtPerson(me, carrier))
        {
            Host.Hud.Say($"Call the rescue? Back / Enter again\nFull tank at {Game.Settlements[carrier.Base].Name} for {Courier.RescuePrice:0} credits"
                + (carrier.Parcels.Count > 0 ? ", and your parcels will be very late" : ""), 0.1);
        }
        if (carrier.OnPad) // the board is there
        {
            Host.Hud.SetStatus("", Colors.White);
            return;
        }
        string text = "", warning = "";
        if (carrier.Call is { State: CallState.Accepted } call)
            text = $"Emergency: {Story(call.Job).Task}   {Clock(call.Left)} left\n";
        foreach (var p in carrier.Parcels)
        {
            string left = p.Duty >= 0 ? "contract" : p.Left < 0 ? $"late by {Clock(-p.Left)}" : $"{Clock(p.Left)} left";
            string state = p.Job.Kind is Cargo.Living or Cargo.Fragile ? $"   condition {p.Condition * 100:0}%" : "";
            text += $"{(p.Duty == Parcel.ForCall ? "Emergency: " : "")}{p.Job.What} for {Game.Settlements[p.Job.To].Name}   {left}{state}   {p.Worth} credits\n";
            if (Game.Harm(p.Job.Kind, me) <= 0.002f) continue;
            warning = p.Job.Kind == Cargo.Fragile && Game.StormAt(me) > 0.05f ? $"The storm shakes the {p.Job.What.ToLowerInvariant()}"
                : p.Job.Kind == Cargo.Living ? p.Job.Person ? "Your passenger feels ill up here. Zoom in!" : $"{p.Job.What} suffer up here. Zoom in!" : $"Too fast for {p.Job.What.ToLowerInvariant()}. Stay below {Courier.FragileSpeed:0} m/s";
        }
        int missing = Courier.Missing(carrier);
        bool hurry = missing > 0 && Game.DayLeft < 180;
        if (missing > 0)
        {
            int fetch = carrier.Duties.Count(d => d.State == DutyState.Waiting);
            text += $"Contract: {carrier.Duties.Count - missing} of {carrier.Duties.Count} delivered{(fetch > 0 ? $", {fetch} to fetch" : "")}, the day ends in {Clock(Game.DayLeft)}\n";
            if (hurry && !_hurried) Host.Hud.Say("Three minutes until the day ends", 4);
        }
        _hurried = hurry;
        Host.Hud.SetStatus(text + warning, warning != "" || hurry ? Low : carrier.Parcels.Any(p => p.Duty < 0 && p.Left < 0) ? new Color("ff8f7a") : Colors.White);
    }

    private readonly List<Choice> _offers = [];

    private void ShowBoard(in DroneState me, Carrier carrier)
    {
        bool open = Host.Pilot.Choosing = carrier.OnPad;
        if (open != _stood) _showMap = _stood = open; // opens with the board, and is out of the way after taking off
        Host.Hud.PlaceMessages(open ? 0.85f : 0.5f, open ? 0 : carrier.Call is { State: CallState.Ringing } || Courier.AtPerson(me, carrier) ? -80 : -190); // longer texts go below the list of parcels
        Host.Hud.LowWarning = open;
        bool map = _showMap && Host.Terrain.HasGround;
        Host.Map.Replaced = map;
        var screen = GetViewport().GetVisibleRect().Size;
        const float gap = 14;
        float side = screen.Y * (open ? 0.6f : 0.57f);

        _offers.Clear();
        int selected = 0;
        var lines = open ? Game.Lines(carrier) : [];
        foreach (byte line in lines)
        {
            if (line == carrier.Choice) selected = _offers.Count;
            if (Other(line, carrier) is { } other)
            {
                _offers.Add(other);
                continue;
            }
            var job = JobOf(line, carrier)!.Value;
            bool duty = line >= Courier.DutyLines;
            string need = job.Kind switch
            {
                Cargo.Urgent => "Urgent: needs fast travel",
                Cargo.Living => "Living: suffers in fast travel",
                Cargo.Fragile => $"Fragile: no bumps, below {Courier.FragileSpeed:0} m/s",
                _ => "Ordinary",
            };
            bool far = Game.AreaOf(job.To) > carrier.Wings, fits = !far && carrier.Load + job.Size <= Courier.HoldSize;
            _offers.Add(new Choice($"{job.What} to {Game.Settlements[job.To].Name}", fits ? $"{job.Pay} credits" : far ? "needs better wings" : "no room",
                $"{(duty ? "Contract, " + need.ToLowerInvariant() : need)}   {Game.Settlements[job.From].Distance(Game.Settlements[job.To].View) / 1000:0.0} km   {(duty ? "until tomorrow" : $"{Clock(job.Time)} min")}   {job.Size} place{(job.Size > 1 ? "s" : "")}",
                fits ? duty ? Duty : Kinds[(int)job.Kind] : new Color("7f8a93")));
        }
        string hold = $"Hold: {carrier.Load} of {Courier.HoldSize} places";
        if (carrier.Parcels.Count > 0) hold += $" ({string.Join(", ", carrier.Parcels.Select(p => p.Job.What))})";
        bool morning = open && carrier.Plan == Plan.None;
        if (morning) hold = Yesterday(carrier);
        Host.Choices.Beside = map ? side + gap : 0;
        Host.Choices.Show(morning ? $"Day {Game.Day + 1}: choose your contract      {Money(carrier)}" : $"{Game.Settlements[carrier.Base].Name}      {Money(carrier)}", System.Runtime.InteropServices.CollectionsMarshal.AsSpan(_offers), selected, hold,
            "D-pad, arrows: choose    A / Enter: take    Y / Space: map    Take off to start" + (carrier.Debt >= 0.5f ? "    Half of each pay goes into the debt" : ""));
        if (!map)
        {
            _map.Visible = false;
            return;
        }
        var board = Host.Choices.Area;
        var at = open ? new Vector2(board.End.X + gap, board.Position.Y) : new Vector2(screen.X - side - gap, gap);
        _map.Show(Game, carrier, me, Host.Pilot.Heading, Reading(open, carrier), new Rect2(at, new Vector2(side, side)));
    }

    private Job? JobOf(int line, Carrier c) => line < Courier.Offers ? Game.Offer(c, c.Base, line)
        : line >= Courier.DutyLines && line - Courier.DutyLines < c.Duties.Count ? c.Duties[line - Courier.DutyLines].Job : null;

    /// <summary>What the map shows for the selected line.</summary>
    private Job[] Reading(bool open, Carrier c) => !open ? []
        : c.Plan == Plan.None ? c.Choice - Courier.PlanLines is >= 0 and < Contract.Lists and var i ? [.. c.Lists[i].Select(d => d.Job)] : []
        : JobOf(c.Choice, c) is { } job ? [job] : [];

    private static string Yesterday(Carrier c)
    {
        var r = c.Report;
        string text = r.Done + r.Missing > 0 ? $"Yesterday: {r.Done} of {r.Done + r.Missing} delivered{(r.Bonus > 0 ? $", bonus {r.Bonus}" : "")}{(r.Charge > 0 ? $", penalty {r.Charge} credits" : "")}    "
            : r.Charge > 0 ? $"Yesterday: a day off, {r.Charge} credits    " : "";
        return text + $"Reputation with the franchise: {c.Reputation:0} of {Courier.MostReputation:0}";
    }

    /// <summary>A line of the board that is not about a single job.</summary>
    private Choice? Other(int line, Carrier c)
    {
        if (line == Courier.CallLine)
        {
            var call = c.Call!;
            var (news, task) = Story(call.Job);
            if (call.State == CallState.Ringing) return new Choice($"Radio: {news}", $"{call.Job.Pay} credits", $"{task}, {Clock(call.Job.Time)} min   Answer within {call.Left:0} s", Alarm);
            var leaving = Courier.ToLeave(c, call.Job.Size);
            return new Choice($"Emergency: {call.Job.What} for {Game.Settlements[call.Job.To].Name}", leaving == null ? "no room" : $"{call.Job.Pay} credits",
                leaving == null ? "The hold is full of passengers" : leaving.Count == 0 ? $"{Clock(call.Left)} min left   {call.Job.Size} place{(call.Job.Size > 1 ? "s" : "")}"
                : $"{(c.Asking > 0 ? "Sure? Once more leaves" : "No room. Leaves")} behind: {Leaving(leaving)}", Alarm);
        }
        if (line == Courier.WingsLine)
        {
            var (zoom, _, price, _) = Courier.Reach[c.Wings + 1];
            int places = Enumerable.Range(0, Game.Settlements.Count).Count(i => Game.AreaOf(i) == c.Wings + 1);
            return new Choice($"Better wings: {zoom:0} times out", $"{price} credits", $"Now {Courier.Reach[c.Wings].Zoom:0} times. Opens an area with {places} more settlements. Steadier in storms",
                c.Credits >= price ? CourierMap.Gold : new Color("7f8a93"));
        }
        if (line == Courier.RestLine)
        {
            int missing = Courier.Missing(c);
            string what = c.Resting ? "Waiting for the others" : c.Asking > 0 ? "Sure? Once more to rest" : missing > 0 ? $"{missing} deliver{(missing == 1 ? "y" : "ies")} of the contract still missing" : "Nothing left to do for the contract";
            return new Choice("Rest until morning", missing > 0 ? $"-{missing * Courier.MissingPrice} credits" : "", what + (missing > 0 ? $", reputation -{missing * Courier.MissingReputation}" : ""), missing > 0 ? Low : Good);
        }
        if (line < Courier.PlanLines) return null;
        var plan = (Plan)(line - Courier.PlanLines);
        if (plan == Plan.DayOff) return new Choice("Day off", $"-{Courier.DayOffFee} credits", "No duties. Jobs on the boards are there as always", new Color("b9c7d3"));
        var jobs = c.Lists[(int)plan].Select(d => d.Job).ToArray();
        float pay = jobs.Sum(j => j.Pay), bonus = Contract.Kinds[(int)plan].Bonus;
        double km = jobs.Sum(j => Game.Settlements[j.From].Distance(Game.Settlements[j.To].View)) / 1000;
        int stops = jobs.Select(j => j.From).Concat(jobs.Select(j => j.To)).Distinct().Count();
        return new Choice($"{plan}: {jobs.Length} deliveries", $"{pay:0} credits", $"{km:0.0} km in all, {stops} settlements{(bonus > 0 ? $"   Bonus {pay * bonus:0} for all of them" : "")}", Duty);
    }

    /// <summary>Saves what was done on the pad when the program ends there.</summary>
    public override void _ExitTree()
    {
        if (Host?.World != null && Game.Find(Host.Me.Id) is { OnPad: true }) Host.Save();
    }

    /// <summary>Colours of the kinds of cargo.</summary>
    public static readonly Color[] Kinds = [new("a8d8a0"), new("ffb35c"), new("7fd6c2"), new("b9b4ff")];

    private string Reason(Zone zone)
    {
        bool inwards = Host.Me.Input.Zoom > 0;
        if (zone != Zone.Home) return inwards ? "As deep as your dragonfly can dive" : "As far out as your dragonfly can go";
        return Game.HoldOf(Host.Me, inwards) switch
        {
            Hold.Standing => "Take off first",
            Hold.NoEnergy => "Not enough energy",
            Hold.Settlement => inwards ? "No dives near settlements" : "Climb above the dome, or fly out of it",
            _ => "Home scale. Let go, then press again to go on",
        };
    }

    public override void On(WorldEvent e)
    {
        if (e.Player != Host.Me.Id) return;
        // At each landing on a pad, and after everything done there. So a flight that is cut short starts again from the last pad.
        if (e is Visited || Game.Find(e.Player) is { OnPad: true } && e is PlanChosen or CallAccepted or Boarded or Accepted or NewWings or NewDay || e is TookOff && _stood) Host.Save();
        switch (e)
        {
            case Visited v:
                Host.Tones.Play(523, 784, 0.5f, -12);
                Host.Hud.Say($"Welcome to {Game.Settlements[v.Settlement].Name}");
                break;
            case Accepted a:
                Host.Tones.Play(440, 660, 0.3f, -12);
                Host.Hud.Say($"{a.Job.What} for {Game.Settlements[a.Job.To].Name}", 2);
                break;
            case Delivered d:
                Host.Tones.Play(523, 1047, 0.9f, -8);
                _delivered = (_delivered.Count + 1, _delivered.Pay + d.Pay, _delivered.Late || d.Late);
                break;
            case CallAccepted a:
                Host.Tones.Play(660, 990, 0.3f, -12);
                Host.Hud.Say($"{Game.Settlements[a.Job.To].Name}: Thank you! {Story(a.Job).Task}", 5);
                break;
            case CallRefused r:
                Host.Tones.Play(330, 262, 0.3f, -16);
                Host.Hud.Say($"{Game.Settlements[r.Job.To].Name}: {(r.Said ? "Understood. We will ask somebody else" : "No answer? We will ask somebody else")}", 3);
                break;
            case Boarded b:
                Host.Tones.Play(440, 880, 0.4f, -12);
                Host.Hud.Say($"{b.Job.What} on board. To {Game.Settlements[b.Job.To].Name}, quickly!", 4);
                break;
            case Helped h:
                Host.Tones.Play(523, 1568, 1.4f, -8);
                Host.Hud.Say($"{Game.Settlements[h.Job.To].Name}: {(h.Job.Person ? "You brought them back!" : "You saved us!")} {h.Pay} credits\nReputation here: {Courier.StandingOf(Game.Find(e.Player)!, h.Job.To):0}", 6);
                break;
            case CallFailed f:
                Host.Tones.Play(220, 110, 1, -10);
                Host.Hud.Say($"{Game.Settlements[f.Job.To].Name}: Help comes too late.\nReputation there: {Courier.StandingOf(Game.Find(e.Player)!, f.Job.To):0}", 5);
                break;
            case NoRoom:
                Host.Tones.Play(220, 180, 0.25f, -12);
                Host.Hud.Say("No room in the hold", 2);
                break;
            case TooFar:
                Host.Tones.Play(220, 180, 0.25f, -12);
                Host.Hud.Say("Too far for your wings. Better ones open that area", 3);
                break;
            case NoMoney:
                Host.Tones.Play(220, 180, 0.25f, -12);
                Host.Hud.Say("Not enough money", 2);
                break;
            case Crashed:
                Host.Tones.Play(180, 40, 1.6f, -5);
                Host.Hud.Say("The storm has thrown you to the ground", 5);
                break;
            case NewWings w:
                Host.Tones.Play(392, 1175, 1.4f, -8);
                Host.Hud.Say($"New wings! You can now travel {Courier.Reach[w.Level].Zoom:0} times out.\nMore settlements are on your map", 6);
                break;
            case Rescued:
                Host.Tones.Play(330, 440, 0.8f, -10);
                Host.Hud.Say("The rescue brought you back", 4);
                break;
            case PlanChosen { Plan: Plan.DayOff }:
                Host.Tones.Play(440, 660, 0.3f, -12);
                Host.Hud.Say("A day off. Enjoy it!", 3);
                break;
            case PlanChosen p:
                Host.Tones.Play(440, 880, 0.5f, -10);
                Host.Hud.Say($"{Game.Find(e.Player)!.Duties.Count} deliveries until tomorrow morning.\nParcels to fetch are marked in blue", 5);
                break;
            case PlanComplete p:
                Host.Tones.Play(523, 1568, 1.4f, -8);
                Host.Hud.Say("The contract for today is complete!" + (p.Bonus > 0 ? $"\nBonus: {p.Bonus} credits" : ""), 6);
                break;
            case NewDay d:
                Host.Tones.Play(392, 784, 1.2f, -10);
                Host.Hud.Say($"Good morning! Day {Game.Day + 1}" + (d.Report.Missing > 0 ? $"\n{d.Report.Missing} deliveries missing: {d.Report.Charge} credits, reputation {d.Report.Reputation}"
                    : d.Report.Done == 0 && d.Report.Charge > 0 ? $"\nThe day off cost {d.Report.Charge} credits" : "") + (_stood ? "" : "\nChoose a contract at any settlement"), 6);
                break;
            case TankFull:
                Host.Tones.Play(660, 990, 0.35f, -14);
                break;
            case TankEmpty:
                Host.Tones.Play(400, 90, 1.2f, -8);
                Host.Hud.Say("The tank is empty", 4);
                break;
        }
    }
}
