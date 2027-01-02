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
            s.Show(Host, me, delta);
            Host.Scatter.Clearings.Add(s.Clearing);
        }
        ShowTexts(me, carrier);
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
            : pad && me.Phase == FlightPhase.Landed ? carrier.Energy < Courier.Tank ? "Filling the tank" : "The tank is full"
            : pad ? "Keep going down to land" : low ? "Land at a settlement to fill the tank" : "";
        Host.Hud.SetGameText($"{where}\n{advice}");
        Host.Hud.SetHint("Names and arrows show the way to the other settlements\nLB / Z: fast travel      RB / X: dive      Land between the lamps of a settlement to fill the tank");

        if (Host.Me.State.ZoomStop == ZoomStop.NotAllowed) Host.Hud.Say(Reason(zone), 0.7); // instead of the general message
        if (carrier.Energy is > 0 and < 20 && zone != Zone.Home)
        {
            if (!_warned) Host.Tones.Play(880, 660, 0.4f, -14);
            _warned = true;
        }
        else if (carrier.Energy > 30) _warned = false;
    }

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
