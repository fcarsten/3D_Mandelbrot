using System.Numerics;
using Mandel.Core;
using Mandel.Engine;

namespace Mandel.Games;

public enum Advice : byte { Fly, ZoomIn, ZoomOut, Arrived }

/// <summary>Way to the destination: its offset in units, and what to do next.</summary>
public readonly record struct Guidance(Place Place, Complex Offset, Advice Advice);

public sealed record Arrived(int Player, Place Place) : WorldEvent(Player);

/// <summary>
/// Free flight without any goal. Each player can choose a destination and is guided there: Next and
/// Previous choose, Action jumps there directly.
/// </summary>
public class Explore : GameMode
{
    private readonly SortedDictionary<int, (int Destination, bool Arrived)> _players = [];

    public override string Id => "explore";

    public override byte? FixedCraft => null;

    /// <summary>Place where players appear.</summary>
    protected virtual int Start => 0;

    public override void Joined(World world, Player player)
    {
        _players[player.Id] = (Start + 1, false);
        world.Place(player, StartPoint.Facing(Places.All[Start], world.Rules));
    }

    public override void Left(World world, Player player) => _players.Remove(player.Id);

    public override void Step(World world)
    {
        foreach (var p in world.Players)
        {
            var (destination, arrived) = _players[p.Id];
            int step = (p.Pressed(Buttons.Next) ? 1 : 0) - (p.Pressed(Buttons.Previous) ? 1 : 0), count = Places.All.Count;
            if (step != 0) (destination, arrived) = ((destination + step + count) % count, false);
            if (p.Pressed(Buttons.Action)) world.Place(p, StartPoint.Facing(Places.All[destination], world.Rules));
            _players[p.Id] = (destination, arrived);
            if (arrived || Guide(p) is not { Advice: Advice.Arrived } g) continue;
            _players[p.Id] = (destination, true);
            world.Raise(new Arrived(p.Id, g.Place));
        }
    }

    public Guidance? Guide(Player p)
    {
        if (!_players.TryGetValue(p.Id, out var state)) return null;
        var place = Places.All[state.Destination];
        var offset = p.State.View.OffsetTo(place.Center);
        double distance = offset.Magnitude, depth = p.State.View.Width / place.Width;
        var advice = depth is > 0.3 and < 1.5 && distance < 60 ? Advice.Arrived
            : distance > 400 || depth <= 0.3 ? Advice.ZoomOut
            : distance > 30 || depth < 1.5 ? Advice.Fly
            : Advice.ZoomIn;
        return new Guidance(place, offset, advice);
    }

    public override void Write(BinaryWriter w)
    {
        w.Write(_players.Count);
        foreach (var (id, s) in _players)
        {
            w.Write(id);
            w.Write((byte)s.Destination);
            w.Write(s.Arrived);
        }
    }

    public override void Read(BinaryReader r)
    {
        _players.Clear();
        for (int i = r.ReadInt32(); i > 0; i--)
        {
            int id = r.ReadInt32(), destination = r.ReadByte();
            if (destination >= Places.All.Count) throw new InvalidDataException("Bad destination");
            _players[id] = (destination, r.ReadBoolean());
        }
    }
}
