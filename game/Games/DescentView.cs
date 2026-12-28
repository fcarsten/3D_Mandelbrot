using System.Numerics;
using Godot;
using Mandel.Engine;
using Mandel.Games;
using MandelbrotFlyer.Engine;
using Vector2 = Godot.Vector2;
using Vector3 = Godot.Vector3;

namespace MandelbrotFlyer.Games;

/// <summary>Display and sound of <see cref="Descent"/>.</summary>
public partial class DescentView : GameView
{
    private static readonly Color OrbColor = new("5cf2ff"), Open = new("7dff9a"), Closed = new("ff8f6b");
    private static readonly int[] LooksByDepth = [0, 1, 3, 2]; // see Look.All; each layer has its own mood

    private readonly List<MeshInstance3D> _orbs = [];
    private readonly List<(Beacon Beam, MeshInstance3D Ring, StandardMaterial3D Material)> _gates = [];
    private readonly SphereMesh _orbMesh = new() { Radius = 0.6f, Height = 1.2f, RadialSegments = 16, Rings = 8 };
    private readonly StandardMaterial3D _orbMaterial = Glowing(OrbColor);
    private double _untilPing, _time, _sinceOrb = 10;
    private int _streak;

    private static StandardMaterial3D Glowing(Color c) => new()
    {
        AlbedoColor = c, EmissionEnabled = true, Emission = c, EmissionEnergyMultiplier = 1.6f, DisableFog = true,
    };

    private Descent Game => (Descent)Host.World.Game;

    public override void Show(in DroneState me, double delta)
    {
        if (Game.Find(Host.Me.Id) is not { } diver || diver.Layer >= Game.Layers.Count) return;
        var layer = Game.Layers[diver.Layer];
        _time += delta;
        _sinceOrb += delta;
        ShowOrbs(me, layer);

        float cost = Descent.DiveCost(layer.Depth);
        bool diving = diver.Gate >= 0;
        double nearest = ShowGates(me, layer, diver, cost, diving);
        Sonar(nearest, delta, layer.Ready && !diving);

        bool enough = diver.Energy >= cost, bottom = layer.Ready && layer.GateList.Length == 0;
        var bar = diver.Energy < 15 && _time % 0.6 < 0.3 ? Colors.Red : enough ? Open : OrbColor;
        Host.Hud.SetGauge("Energy", diver.Energy / Descent.MaxEnergy, bottom ? null : cost / Descent.MaxEnergy, bar);

        double fromEntry = me.View.OffsetTo(layer.Entry.Point).Magnitude;
        string advice = diving ? "Diving"
            : !layer.Ready ? "Scanning the land"
            : bottom ? "You have reached the bottom. Nothing lies deeper."
            : fromEntry > Descent.Radius ? "Too far out, energy drains quickly. Turn back!"
            : nearest <= Descent.GateRadius ? enough ? "Hold RB / X to dive" : $"This gate needs {cost:0} energy"
            : enough ? "Enough energy to dive. Find a gate." : "Collect energy along the rivers";
        Host.Hud.SetGameText($"Depth {layer.Depth}     deepest {diver.Deepest}\n{advice}");
        Host.Hud.SetHint($"Sonar: Y / Space  ({Descent.PingCost:0} energy, shows the way to the gates)");
    }

    private void ShowOrbs(in DroneState me, DescentLayer layer)
    {
        while (_orbs.Count < layer.OrbList.Length)
        {
            var node = new MeshInstance3D { Mesh = _orbMesh, MaterialOverride = _orbMaterial, CastShadow = GeometryInstance3D.ShadowCastingSetting.Off };
            _orbs.Add(node);
            AddChild(node);
        }
        Complex entry = me.View.OffsetTo(layer.Entry.Point);
        float scale = (float)(layer.Entry.Unit / me.View.Unit); // other than 1 only during a dive
        for (int i = 0; i < _orbs.Count; i++)
        {
            bool there = i < layer.OrbList.Length && layer.OrbList[i].Returns == 0 && scale < 8;
            _orbs[i].Visible = there;
            if (!there) continue;
            var o = layer.OrbList[i];
            float bob = 0.25f * MathF.Sin((float)_time * 2.5f + i);
            _orbs[i].Position = new Vector3((float)entry.Real + o.X * scale, (o.Y + bob) * scale, (float)entry.Imaginary + o.Z * scale);
            // Far away they are drawn larger, or they would vanish.
            _orbs[i].Scale = Vector3.One * Math.Max(1, _orbs[i].Position.Length() / 70);
        }
    }

    /// <summary>Returns the distance to the nearest gate.</summary>
    private double ShowGates(in DroneState me, DescentLayer layer, Diver diver, float cost, bool diving)
    {
        while (_gates.Count < layer.GateList.Length)
        {
            var material = Glowing(Open);
            var ring = new MeshInstance3D
            {
                Mesh = new TorusMesh { InnerRadius = 7.4f, OuterRadius = 8, Rings = 48, RingSegments = 8 },
                MaterialOverride = material, CastShadow = GeometryInstance3D.ShadowCastingSetting.Off,
            };
            var beam = new Beacon();
            AddChild(ring);
            AddChild(beam);
            _gates.Add((beam, ring, material));
        }
        double nearest = double.MaxValue;
        bool revealed = Host.World.Tick < diver.RevealedUntil;
        for (int i = 0; i < _gates.Count; i++)
        {
            var (beam, ring, material) = _gates[i];
            bool exists = i < layer.GateList.Length && (!diving || i == diver.Gate);
            float scale = (float)(layer.Entry.Unit / me.View.Unit); // in a dive the ring grows until the drone has passed through
            ring.Visible = exists && layer.GateList[i].Found && scale < 12;
            beam.Visible = ring.Visible && !diving;
            ring.Scale = Vector3.One * scale;
            if (!exists) continue;
            var gate = layer.GateList[i];
            var at = Host.ToScene(gate.Center, 0);
            double distance = new Vector2(at.X, at.Z).Length();
            nearest = Math.Min(nearest, distance);
            if (!gate.Found && !revealed) continue;
            var color = diver.Energy >= cost || diving ? Open : Closed;
            if (Host.Terrain.HasGround) at.Y = Host.Surface(at.X, at.Z);
            beam.Mark(at, color);
            ring.Position = at with { Y = at.Y + 5 + 0.5f * MathF.Sin((float)_time * 1.5f) };
            material.AlbedoColor = material.Emission = color;
            if (!diving) Host.Hud.Mark(at with { Y = at.Y + 5 }, $"Gate  {distance:0} m", color);
        }
        return nearest;
    }

    /// <summary>Pings faster and higher the closer the nearest gate is.</summary>
    private void Sonar(double distance, double delta, bool active)
    {
        _untilPing -= delta;
        if (!active || distance > 1e4 || _untilPing > 0) return;
        double near = 1 - Math.Clamp(distance / 250, 0, 1);
        _untilPing = Mathf.Lerp(2.4, 0.35, near);
        int step = (int)Math.Round(near * 12); // semitones, so that few different sounds are needed
        float frequency = 440 * MathF.Pow(2, step / 12f);
        Host.Tones.Play(frequency, frequency, 0.16f, -22);
    }

    public override void On(WorldEvent e)
    {
        if (e.Player != Host.Me.Id) return;
        switch (e)
        {
            case OrbTaken:
                _streak = _sinceOrb < 2 ? Math.Min(_streak + 1, 8) : 0; // a trail in one go makes a rising scale
                _sinceOrb = 0;
                float f = 660 * MathF.Pow(2, new[] { 0, 2, 4, 7, 9, 12, 14, 16, 19 }[_streak] / 12f);
                Host.Tones.Play(f, f * 1.02f, 0.25f, -12);
                break;
            case GateFound:
                Host.Tones.Play(523, 1047, 0.7f, -10);
                Host.Hud.Say("Gate found");
                break;
            case Pinged:
                Host.Tones.Play(1400, 900, 0.9f, -10);
                break;
            case DiveStarted:
                Host.Tones.Play(500, 60, 5, -8);
                break;
            case LayerReached l:
                Host.Tones.Play(330, 660, 1, -10);
                Host.Hud.Say(l.IsRecord ? $"Depth {l.Depth}, your deepest yet" : $"Depth {l.Depth}", 4);
                ShowLook();
                break;
            case Exhausted:
                Host.Tones.Play(400, 90, 1.2f, -8);
                Host.Hud.Say("Out of energy. Back to safety.", 4);
                ShowLook();
                break;
        }
    }

    private void ShowLook()
    {
        int depth = Game.Layers[Game.Find(Host.Me.Id)!.Layer].Depth;
        Host.UseLook(LooksByDepth[depth % LooksByDepth.Length]);
    }
}
