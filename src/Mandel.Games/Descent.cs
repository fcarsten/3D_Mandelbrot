using System.Numerics;
using Mandel.Core;
using Mandel.Engine;

namespace Mandel.Games;

public sealed record OrbTaken(int Player, float Energy) : WorldEvent(Player);
public sealed record GateFound(int Player) : WorldEvent(Player);
public sealed record Pinged(int Player) : WorldEvent(Player);
public sealed record DiveStarted(int Player) : WorldEvent(Player);
public sealed record LayerReached(int Player, int Depth, bool IsRecord) : WorldEvent(Player);
public sealed record Exhausted(int Player) : WorldEvent(Player);

/// <summary>State of one player in <see cref="Descent"/>.</summary>
public sealed class Diver
{
    public int Layer;
    public float Energy = Descent.StartEnergy;
    public int Gate = -1;       // gate being dived through, or -1
    public int RevealedUntil;   // tick until which the last sonar ping shows the gates
    public int Deepest;
}

/// <summary>
/// Descent, first step: no enemies yet. Players collect energy, find gates by sonar and pay energy to dive to the
/// next layer. Energy also drains with time; without any, they are pulled up one layer.
/// </summary>
public sealed class Descent : GameMode
{
    public const float MaxEnergy = 100, StartEnergy = 25, OrbEnergy = 5, PingCost = 5;
    public const float Radius = 240;       // of a layer, in units; further out energy drains quickly
    public const float GateRadius = 12;    // within which a dive can start
    private const float FindRadius = 60, OrbRadius = 5;
    private const float Drain = 0.5f, DrainOutside = 4;    // per second
    private const int RevealTicks = 6 * World.TicksPerSecond, OrbReturns = 90 * World.TicksPerSecond;

    private readonly List<DescentLayer> _layers = [];
    private readonly SortedDictionary<int, Diver> _divers = [];
    private readonly Dictionary<int, Task<(Orb[] Orbs, Gate[] Gates)>> _building = [];

    public override string Id => "descent";

    public IReadOnlyList<DescentLayer> Layers => _layers;

    public Diver? Find(int player) => _divers.GetValueOrDefault(player);

    /// <summary>Energy for a dive from a layer.</summary>
    public static float DiveCost(int depth) => Math.Min(30 + 5 * depth, 90);

    public override void Joined(World world, Player player)
    {
        var start = StartPoint.Facing(Places.All[1], world.Rules); // seahorse valley
        if (_layers.Count == 0) _layers.Add(new DescentLayer(0, -1, start.View));
        _divers[player.Id] = new Diver();
        world.Place(player, start);
    }

    public override void Left(World world, Player player) => _divers.Remove(player.Id);

    public override ZoomRange ZoomRange(World world, Player player)
    {
        if (Find(player.Id) is not { } d || d.Layer >= _layers.Count) return Engine.ZoomRange.Free;
        var layer = _layers[d.Layer];
        return new ZoomRange(DivingThrough(d)?.Width ?? layer.Entry.Width, layer.Entry.Width);
    }

    public Gate? DivingThrough(Diver d) =>
        d.Gate >= 0 && d.Layer < _layers.Count && d.Gate < _layers[d.Layer].GateList.Length ? _layers[d.Layer].GateList[d.Gate] : null;

    /// <summary>During a dive the drone flies itself to the centre of the gate. The pilot can still look around.</summary>
    public override PilotInput Steer(World world, Player player, PilotInput input)
    {
        if (Find(player.Id) is not { } d || DivingThrough(d) is not { } gate) return input;
        var o = player.State.View.OffsetTo(gate.Center);
        var way = new Vector2((float)o.Real, (float)o.Imaginary);
        float distance = way.Length();
        if (distance > 1e-3f) way *= Math.Min(1, distance / 5) / distance;
        var s = player.State with { Heading = input.Heading };
        return input with
        {
            Forward = Vector2.Dot(way, s.Forward), Right = Vector2.Dot(way, s.Right), Climb = 0,
            Zoom = distance < 15 ? 1 : 0, Style = 0, Buttons = Buttons.None,
        };
    }

    public override void Step(World world)
    {
        BuildLayers(world);
        foreach (var p in world.Players)
        {
            var d = _divers[p.Id];
            var layer = _layers[d.Layer];
            if (DivingThrough(d) is { } gate)
            {
                if (p.State.View.Width <= gate.Width) Arrive(world, p, d, gate);
            }
            else if (layer.Ready && p.State.View.Width == layer.Entry.Width) Explore(world, p, d, layer);
        }
    }

    /// <summary>Fills new layers in the background. After loading a game this simply starts again.</summary>
    private void BuildLayers(World world)
    {
        for (int i = 0; i < _layers.Count; i++)
        {
            var layer = _layers[i];
            if (layer.Ready) continue;
            var (entry, rules) = (layer.Entry, world.Rules);
            if (!_building.TryGetValue(i, out var task)) _building[i] = Task.Run(() => DescentLayer.Build(entry, rules));
            else if (task.IsCompleted)
            {
                (layer.OrbList, layer.GateList) = task.Result;
                layer.Ready = true;
                _building.Remove(i);
            }
        }
    }

    private void Explore(World world, Player p, Diver d, DescentLayer layer)
    {
        var at = -p.State.View.OffsetTo(layer.Entry.Point); // position relative to the entry
        d.Energy -= (at.Magnitude > Radius ? DrainOutside : Drain) * World.TickSeconds;

        for (int i = 0; i < layer.OrbList.Length; i++)
        {
            ref var orb = ref layer.OrbList[i];
            if (orb.Returns != 0)
            {
                if (world.Tick < orb.Returns) continue;
                orb.Returns = 0;
            }
            var away = new Vector3(orb.X - (float)at.Real, orb.Y - p.State.Y, orb.Z - (float)at.Imaginary);
            if (away.LengthSquared() > OrbRadius * OrbRadius) continue;
            orb.Returns = world.Tick + OrbReturns;
            d.Energy = Math.Min(MaxEnergy, d.Energy + OrbEnergy);
            world.Raise(new OrbTaken(p.Id, d.Energy));
        }

        if (p.Pressed(Buttons.Special) && d.Energy > PingCost && world.Tick >= d.RevealedUntil)
        {
            d.Energy -= PingCost;
            d.RevealedUntil = world.Tick + RevealTicks;
            world.Raise(new Pinged(p.Id));
        }

        for (int i = 0; i < layer.GateList.Length; i++)
        {
            var gate = layer.GateList[i];
            double distance = p.State.View.OffsetTo(gate.Center).Magnitude;
            if (!gate.Found && distance < FindRadius)
            {
                gate.Found = true;
                world.Raise(new GateFound(p.Id));
            }
            if (distance > GateRadius || p.Input.Zoom < 0.5f || d.Energy < DiveCost(layer.Depth)) continue;
            d.Energy -= DiveCost(layer.Depth);
            d.Gate = i;
            if (gate.Layer < 0) // the next layer is prepared during the dive
            {
                gate.Layer = _layers.Count;
                _layers.Add(new DescentLayer(layer.Depth + 1, d.Layer, new Viewpoint(gate.Center, gate.Width)));
            }
            world.Raise(new DiveStarted(p.Id));
            return;
        }

        if (d.Energy > 0) return;
        if (layer.Parent >= 0) d.Layer = layer.Parent;
        d.Energy = StartEnergy;
        world.Place(p, new StartPoint(_layers[d.Layer].Entry, 15, p.State.Heading, -0.25f));
        world.Raise(new Exhausted(p.Id));
    }

    private void Arrive(World world, Player p, Diver d, Gate gate)
    {
        (d.Layer, d.Gate) = (gate.Layer, -1);
        int depth = _layers[d.Layer].Depth;
        bool record = depth > d.Deepest;
        d.Deepest = Math.Max(d.Deepest, depth);
        world.Raise(new LayerReached(p.Id, depth, record));
    }

    public override void Write(BinaryWriter w)
    {
        w.Write(_layers.Count);
        foreach (var l in _layers)
        {
            w.Write(l.Depth);
            w.Write(l.Parent);
            l.Entry.Write(w);
            w.Write(l.Ready);
            w.Write(l.OrbList.Length);
            foreach (var o in l.OrbList)
            {
                w.Write(o.X);
                w.Write(o.Y);
                w.Write(o.Z);
                w.Write(o.Returns);
            }
            w.Write(l.GateList.Length);
            foreach (var g in l.GateList)
            {
                new Viewpoint(g.Center, g.Width).Write(w);
                w.Write(g.Found);
                w.Write(g.Layer);
            }
        }
        w.Write(_divers.Count);
        foreach (var (id, d) in _divers)
        {
            w.Write(id);
            w.Write(d.Layer);
            w.Write(d.Energy);
            w.Write(d.Gate);
            w.Write(d.RevealedUntil);
            w.Write(d.Deepest);
        }
    }

    public override void Read(BinaryReader r)
    {
        static int Count(BinaryReader r, int max) => r.ReadInt32() is var n && n >= 0 && n <= max ? n : throw new InvalidDataException("Bad count");
        static float Number(BinaryReader r) => r.ReadSingle() is var v && float.IsFinite(v) ? v : throw new InvalidDataException("Bad number");
        var layers = new List<DescentLayer>();
        int count = Count(r, 10000);
        for (int i = 0; i < count; i++)
        {
            int depth = r.ReadInt32(), parent = r.ReadInt32();
            if (parent < -1 || parent >= count) throw new InvalidDataException("Bad layer");
            var layer = new DescentLayer(depth, parent, Viewpoint.Read(r)) { Ready = r.ReadBoolean(), OrbList = new Orb[Count(r, 1000)] };
            for (int j = 0; j < layer.OrbList.Length; j++) layer.OrbList[j] = new Orb(Number(r), Number(r), Number(r), r.ReadInt32());
            layer.GateList = new Gate[Count(r, 100)];
            for (int j = 0; j < layer.GateList.Length; j++)
            {
                var v = Viewpoint.Read(r);
                var gate = layer.GateList[j] = new Gate(v.Point, v.Width) { Found = r.ReadBoolean(), Layer = r.ReadInt32() };
                if (gate.Layer < -1 || gate.Layer >= count) throw new InvalidDataException("Bad gate");
            }
            layers.Add(layer);
        }
        var divers = new SortedDictionary<int, Diver>();
        for (int i = Count(r, 1000); i > 0; i--)
        {
            int id = r.ReadInt32();
            var d = new Diver { Layer = r.ReadInt32(), Energy = Number(r), Gate = r.ReadInt32(), RevealedUntil = r.ReadInt32(), Deepest = r.ReadInt32() };
            if (d.Layer < 0 || d.Layer >= count) throw new InvalidDataException("Bad layer");
            divers[id] = d;
        }
        _building.Clear();
        _layers.Clear();
        _layers.AddRange(layers);
        _divers.Clear();
        foreach (var (id, d) in divers) _divers[id] = d;
    }
}
