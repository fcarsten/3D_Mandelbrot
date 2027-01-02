using Godot;
using Mandel.Engine;
using Mandel.Games;
using MandelbrotFlyer.Engine;

namespace MandelbrotFlyer.Games;

/// <summary>Display and sound of <see cref="Courier"/>.</summary>
public partial class CourierView : GameView
{
    private static readonly Color[] Roofs = [new("c4553a"), new("3f8f6b"), new("d09a3c")];
    private static readonly Color Good = new("7dff9a"), Low = new("ffb35c");

    private readonly ShaderMaterial _material = new() { Shader = GD.Load<Shader>("res://shaders/building.gdshader") };
    private SettlementView[] _settlements = [];
    private double _time;
    private bool _warned;

    public override IEnumerable<ShaderMaterial> Materials => [_material];

    private Courier Game => (Courier)Host.World.Game;

    public override void Show(in DroneState me, double delta)
    {
        if (Game.Find(Host.Me.Id) is not { } carrier) return;
        _time += delta;
        if (_settlements.Length == 0)
        {
            _settlements = [.. Settlement.All.Select((s, i) => new SettlementView(s, Host.World.Rules, Roofs[i % Roofs.Length], _material))];
            foreach (var s in _settlements) AddChild(s);
        }
        _material.SetParameter("lamps", Host.Lamps);
        Host.Scatter.Clearings.Clear();
        foreach (var s in _settlements)
        {
            s.Show(Host, me, carrier.Job is not { } job ? Mark.Normal : s == _settlements[job.To] ? Mark.Goal : Mark.Minor, delta);
            Host.Scatter.Clearings.Add(s.Clearing);
        }
        ShowTexts(me, carrier);
        ShowJob(me, carrier);
        ShowBoard(carrier);
    }

    private void ShowTexts(in DroneState me, Carrier carrier)
    {
        var zone = Courier.ZoneOf(me);
        var (near, distance) = Courier.Nearest(me);
        bool low = carrier.Energy < 20;
        var bar = low ? _time % 0.6 < 0.3 ? Colors.Red : Low : Good;
        Host.Hud.SetGauge("Energy", carrier.Energy / Courier.Tank, null, bar);
        double scale = me.View.Width / Courier.HomeWidth;
        bool pad = zone == Zone.Home && distance < Courier.PadRadius;
        string where = zone switch
        {
            Zone.Travel => $"Fast travel, {scale:0.0} times out",
            Zone.Dive => $"Dive, {1 / scale:0.0} times in",
            _ => distance < Courier.NoDiving ? Settlement.All[near].Name : "Home scale",
        };
        string advice = zone != Zone.Home ? carrier.Energy <= 0 ? "The tank is empty. Back to home scale." : $"{Courier.Cost(me.View.Width):0.0} energy per second"
            : pad && me.Phase == FlightPhase.Landed ? carrier.Energy >= Courier.Tank ? "The tank is full" : carrier.Credits > 0 ? "Filling the tank" : "No money to fill the tank"
            : pad ? "Keep going down to land" : low ? "Land at a settlement to fill the tank" : "";
        Host.Hud.SetGameText($"{where}      {Money(carrier)}\n{advice}");
        Host.Hud.SetHint("Names and arrows show the way to the other settlements\nLB / Z: fast travel      RB / X: dive      Back / Enter: call the rescue");

        if (Host.Me.State.ZoomStop == ZoomStop.NotAllowed) Host.Hud.Say(Reason(zone), 0.7); // instead of the general message
        if (carrier.Energy is > 0 and < 20 && zone != Zone.Home)
        {
            if (!_warned) Host.Tones.Play(880, 660, 0.4f, -14);
            _warned = true;
        }
        else if (carrier.Energy > 30) _warned = false;
    }

    private static string Money(Carrier c) => $"{c.Credits:0} credits" + (c.Debt >= 0.5f ? $", {c.Debt:0} debt" : "");

    private static string Clock(float seconds) => $"{(int)seconds / 60}:{(int)seconds % 60:00}";

    private void ShowJob(in DroneState me, Carrier carrier)
    {
        if (carrier.Asking > 0)
        {
            Host.Hud.Say($"Call the rescue? Back / Enter again\nFull tank at {Settlement.All[carrier.Base].Name} for {Courier.RescuePrice:0} credits"
                + (carrier.Job != null ? ", and your parcel will be very late" : ""), 0.1);
        }
        if (carrier.Job is not { } job)
        {
            Host.Hud.SetStatus("", Colors.White);
            return;
        }
        bool hurt = Courier.Harm(job.Kind, me) > 0.002f, late = carrier.Left < 0;
        string left = late ? $"late by {Clock(-carrier.Left)}" : $"{Clock(carrier.Left)} left";
        string state = job.Kind is Cargo.Living or Cargo.Fragile ? $"      condition {carrier.Condition * 100:0}%" : "";
        string warning = !hurt ? "" : job.Kind == Cargo.Living ? "\nThey suffer up here. Zoom in!" : $"\nToo fast for this cargo. Stay below {Courier.FragileSpeed:0} m/s";
        Host.Hud.SetStatus($"{job.What} for {Settlement.All[job.To].Name}      {left}{state}      {Courier.Worth(carrier)} credits{warning}",
            hurt ? Low : late ? new Color("ff8f7a") : Colors.White);
    }

    private readonly Choice[] _offers = new Choice[Job.Offers];

    private void ShowBoard(Carrier carrier)
    {
        bool open = carrier.OnPad && carrier.Job == null;
        Host.Pilot.Choosing = open;
        if (open)
        {
            for (int i = 0; i < _offers.Length; i++)
            {
                var job = Game.Offer(carrier.Base, i);
                string need = job.Kind switch
                {
                    Cargo.Urgent => "Urgent: needs fast travel",
                    Cargo.Living => "Living: suffers in fast travel",
                    Cargo.Fragile => $"Fragile: no bumps, and below {Courier.FragileSpeed:0} m/s",
                    _ => "Ordinary: time for detours",
                };
                _offers[i] = new Choice($"{job.What} to {Settlement.All[job.To].Name}", $"{job.Pay} credits",
                    $"{need}      {Job.Distance(job.From, job.To) / 1000:0.0} km      {Clock(job.Time)} min", Kinds[(int)job.Kind]);
            }
        }
        Host.Choices.Show(Settlement.All[carrier.Base].Name, open ? _offers : [], carrier.Choice,
            Money(carrier) + (carrier.Debt >= 0.5f ? ". Half of each pay goes into the debt" : ""), "D-pad or arrows: choose      A / Enter: take the job");
    }

    private static readonly Color[] Kinds = [new("a8d8a0"), new("ffb35c"), new("7fd6c2"), new("b9b4ff")];

    private string Reason(Zone zone)
    {
        bool inwards = Host.Me.Input.Zoom > 0;
        if (zone != Zone.Home) return inwards ? "As deep as your dragonfly can dive" : "As far out as your dragonfly can go";
        return Game.HoldOf(Host.Me, inwards) switch
        {
            Hold.Standing => "Take off first",
            Hold.NoEnergy => "Not enough energy",
            Hold.Settlement => inwards ? "No dives near settlements" : "Leave the settlement first",
            _ => "Home scale. Let go, then press again to go on",
        };
    }

    public override void On(WorldEvent e)
    {
        if (e.Player != Host.Me.Id) return;
        switch (e)
        {
            case Visited v:
                Host.Tones.Play(523, 784, 0.5f, -12);
                Host.Hud.Say($"Welcome to {Settlement.All[v.Settlement].Name}");
                break;
            case Accepted a:
                Host.Tones.Play(440, 660, 0.3f, -12);
                Host.Hud.Say($"{a.Job.What} for {Settlement.All[a.Job.To].Name}. Follow the golden mark", 4);
                break;
            case Delivered d:
                Host.Tones.Play(523, 1047, 0.9f, -8);
                Host.Hud.Say($"Delivered{(d.Late ? " late" : "")}: {d.Pay} credits", 5);
                break;
            case Rescued:
                Host.Tones.Play(330, 440, 0.8f, -10);
                Host.Hud.Say("The rescue brought you back", 4);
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
