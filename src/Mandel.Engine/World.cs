using Mandel.Core;

namespace Mandel.Engine;

/// <summary>Something that happened in a tick, for sound, effects and messages. Not part of the state.</summary>
public abstract record WorldEvent(int Player);

public sealed record Bumped(int Player, float Speed) : WorldEvent(Player);

public sealed record TouchedDown(int Player) : WorldEvent(Player);

public sealed record TookOff(int Player) : WorldEvent(Player);

public sealed class Player(int id, string name, IGround? ground, Guid key = default)
{
    /// <summary>Number in this session, given by the host.</summary>
    public int Id { get; } = id;

    /// <summary>
    /// Says who this is in every session, so that games can recognise those who come back. Known only to the host, and empty for who cannot come back.
    /// Whoever knows it can take the place of its owner, so <see cref="World.Write"/> does not send it to the others.
    /// </summary>
    public Guid Key { get; } = key;
    public string Name { get; } = name;

    /// <summary>Set if this computer flies the drone. Otherwise its state arrives from elsewhere.</summary>
    public IGround? Ground { get; } = ground;

    public PilotInput Input { get; internal set; }

    /// <summary>State after the latest tick, and the tick before.</summary>
    public DroneState State, Previous;

    /// <summary>Speed of a collision in the latest tick, otherwise 0. Known only where the drone is flown; over a network it would have to be sent along.</summary>
    public float Impact { get; internal set; }

    public bool Pressed(Buttons b) => (Input.Buttons & b) != 0;
}

/// <summary>
/// The whole state of a running game, independent of graphics, input devices and network. It advances in
/// ticks of fixed length.
/// </summary>
/// <remarks>
/// Prepared for several computers: each one flies its own drones, against the ground exactly as it draws
/// it, and one of them, the host, runs the rules of the game. <see cref="WriteDrone"/> carries a drone to
/// the host, <see cref="Write"/> everything to the others.
/// </remarks>
public sealed class World(GameMode game, bool isHost = true)
{
    public const int TicksPerSecond = 60;
    public const float TickSeconds = 1f / TicksPerSecond;
    internal const int Version = 18;
    private const int MaxPlayers = 64;

    private readonly SortedDictionary<int, Player> _players = [];
    private readonly List<WorldEvent> _events = [];

    public GameMode Game { get; } = game;
    public bool IsHost { get; } = isHost;
    public int Tick { get; private set; }
    public Rules Rules { get; set; } = Rules.Default;
    public IReadOnlyCollection<Player> Players => _players.Values;

    public Player? Find(int id) => _players.GetValueOrDefault(id);

    /// <param name="id">Given by the host.</param>
    /// <param name="ground">Set if this computer flies the drone.</param>
    /// <param name="key">See <see cref="Player.Key"/>.</param>
    public Player Add(int id, string name, IGround? ground, Guid key = default)
    {
        if (key != default && _players.Values.Any(o => o.Key == key)) throw new ArgumentException("This player is already here");
        var p = new Player(id, name, ground, key);
        // A valid place in any case, until the host has chosen one.
        p.State = p.Previous = new DroneState { View = new Viewpoint(Places.All[0].Center, Places.All[0].Width), Chosen = 50, Land = float.NaN };
        _players.Add(id, p);
        if (IsHost) Game.Joined(this, p);
        return p;
    }

    public void Remove(int id)
    {
        if (!_players.Remove(id, out var p) || !IsHost) return;
        Game.Left(this, p);
    }

    /// <summary>Puts a drone somewhere else.</summary>
    public void Place(Player p, StartPoint start)
    {
        p.State = p.Previous = new DroneState
        {
            View = start.View, Y = start.Height, Chosen = start.Height, Heading = start.Heading, Pitch = start.Pitch,
            Phase = start.Standing ? FlightPhase.Landing : FlightPhase.Flying,
            Land = float.NaN, Style = Game.FixedStyle ?? p.State.Style, CraftId = Game.FixedCraft ?? p.State.CraftId, Jumps = p.State.Jumps + 1,
        };
    }

    public void Raise(WorldEvent e) => _events.Add(e);

    /// <summary>Returns the events since the last call.</summary>
    public WorldEvent[] TakeEvents()
    {
        WorldEvent[] events = [.. _events];
        _events.Clear();
        return events;
    }

    /// <summary>Advances by one tick.</summary>
    /// <param name="input">Input by player number. Without any, a drone hovers.</param>
    public void Step(IReadOnlyDictionary<int, PilotInput> input)
    {
        Tick++;
        Game.Advance(this);
        foreach (var p in _players.Values)
        {
            p.Input = input.TryGetValue(p.Id, out var given) ? given.Clean()
                : new PilotInput(0, 0, 0, 0, p.State.Heading, p.State.Pitch, p.State.Style, CraftId: p.State.CraftId);
            if (Game.FixedStyle is { } style) p.Input = p.Input with { Style = style };
            if (Game.FixedCraft is { } craft) p.Input = p.Input with { CraftId = craft };
            if (p.Ground == null) continue;
            p.Previous = p.State;
            p.State = Flight.Step(p.State, Game.Steer(this, p, p.Input).Clean(), p.Ground, Rules, Game.ZoomRange(this, p), out float impact, Game.Wind(this, p));
            p.Impact = impact;
            if (impact > 0) Raise(new Bumped(p.Id, impact));
            bool stands = p.State.Phase == FlightPhase.Landed, stood = p.Previous.Phase == FlightPhase.Landed;
            if (stands && !stood) Raise(new TouchedDown(p.Id));
            if (stood && p.State.Phase == FlightPhase.Flying) Raise(new TookOff(p.Id));
        }
        if (IsHost) Game.Step(this);
    }

    /// <summary>Writes one drone, for the host.</summary>
    public static void WriteDrone(BinaryWriter w, Player p) => p.State.Write(w);

    /// <summary>
    /// Takes over the state of a drone flown elsewhere. The sender may not know yet that the game has moved the
    /// drone; such old states are ignored.
    /// </summary>
    public void ReadDrone(BinaryReader r, Player p)
    {
        var s = DroneState.Read(r);
        if (p.Ground == null && s.Jumps == p.State.Jumps) (p.Previous, p.State) = (p.State, s);
    }

    /// <summary>Writes the complete state.</summary>
    public void Write(BinaryWriter w)
    {
        w.Write(Version);
        w.Write(Game.Id);
        w.Write(Tick);
        w.Write(Rules.Shape.Steepness);
        w.Write(Rules.Shape.Terraces);
        w.Write(Rules.Shape.Period);
        w.Write(Rules.Shape.Ridge);
        w.Write(Rules.Shape.Crags);
        w.Write(Rules.Water);
        w.Write(Rules.Flatten);
        w.Write(Rules.SafeHeight);
        w.Write(Rules.Plateau);
        w.Write(Rules.Cave);
        w.Write(Rules.TunnelWidth);
        w.Write(Rules.Solid);
        w.Write(_players.Count);
        foreach (var p in _players.Values)
        {
            w.Write(p.Id);
            w.Write(p.Name);
            p.State.Write(w);
        }
        Game.Write(w);
    }

    /// <summary>
    /// Takes over a complete state. Drones flown here keep their own, usually newer state, unless the game has
    /// moved them.
    /// </summary>
    public void Read(BinaryReader r)
    {
        if (r.ReadInt32() != Version) throw new InvalidDataException("Written by another version");
        if (r.ReadString() != Game.Id) throw new InvalidDataException("State of another game");
        Tick = r.ReadInt32();
        Rules = new Rules(new TerrainShape(r.ReadDouble(), r.ReadDouble(), r.ReadDouble(), r.ReadBoolean(), r.ReadDouble()), r.ReadSingle(), r.ReadSingle(), r.ReadSingle(), r.ReadSingle(),
            r.ReadSingle(), r.ReadSingle(), r.ReadBoolean());
        int count = r.ReadInt32();
        if (count is < 0 or > MaxPlayers) throw new InvalidDataException("Too many players");
        var present = new HashSet<int>();
        for (int i = 0; i < count; i++)
        {
            int id = r.ReadInt32();
            string name = r.ReadString();
            var s = DroneState.Read(r);
            present.Add(id);
            if (!_players.TryGetValue(id, out var p)) _players.Add(id, p = new Player(id, name, null) { State = s });
            if (p.Ground == null) (p.Previous, p.State) = (p.State, s);
            else if (s.Jumps > p.State.Jumps) p.State = p.Previous = s;
        }
        foreach (int id in _players.Keys.Where(k => !present.Contains(k) && _players[k].Ground == null).ToArray()) _players.Remove(id);
        Game.Read(r);
    }

    /// <summary>Writes the complete state with everything that only the host knows.</summary>
    internal void Save(BinaryWriter w)
    {
        Write(w);
        foreach (var p in _players.Values) w.Write(p.Key.ToByteArray());
        Game.WriteAbsent(w);
    }

    /// <summary>
    /// Goes on with a saved game. Everybody in it counts as having left, and those who are here now join again, so a game can be continued by
    /// some of its players, whatever their numbers were.
    /// </summary>
    /// <param name="owner">Number of the player who saved. Someone here whom the game does not know takes their place, for example after moving the file to
    /// another computer.</param>
    internal void Load(BinaryReader r, int owner)
    {
        var here = _players.Values.Where(p => p.Ground != null).ToArray();
        _players.Clear();
        Read(r);
        var saved = _players.Values.Select(p => new Player(p.Id, p.Name, null, new Guid(r.ReadBytes(16)))).ToArray();
        Game.ReadAbsent(r);
        bool known = here.Any(p => saved.Any(s => s.Key == p.Key) || Game.Remembers(p.Key));
        foreach (var p in saved) Game.Left(this, !known && p.Id == owner && here.Length > 0 ? new Player(p.Id, p.Name, null, here[0].Key) : p);
        _players.Clear();
        foreach (var p in here)
        {
            _players.Add(p.Id, p);
            Game.Joined(this, p);
        }
    }
}

/// <summary>Converts display frames into ticks.</summary>
public sealed class TickClock
{
    private const int MaxTicks = 6; // after a long pause time is lost rather than caught up
    private double _time;

    /// <summary>How far the display is between the last two ticks, 0 to 1.</summary>
    public float Fraction => (float)(_time * World.TicksPerSecond);

    /// <summary>Returns the number of ticks to run for a frame.</summary>
    public int Advance(double seconds)
    {
        _time += seconds;
        int due = (int)(_time * World.TicksPerSecond);
        _time = Math.Max(0, _time - due * (double)World.TickSeconds);
        return Math.Min(due, MaxTicks);
    }
}
