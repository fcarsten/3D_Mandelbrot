using Godot;
using Mandel.Engine;
using Mandel.Games;
using MandelbrotFlyer.Engine;

namespace MandelbrotFlyer.Games;

/// <summary>Somebody in the wilds who waits for help: a tent, a fire and a person who waves, with a beam of light to find them.</summary>
internal sealed partial class CampView : Node3D
{
    private const float Aside = 7, Near = 600; // leaves the place itself free for landing
    private readonly MeshInstance3D _tent, _person, _arm;
    private readonly Beacon _beam = new();
    private double _time;

    public CampView(Material material)
    {
        MeshInstance3D Put(Node parent, Mesh mesh)
        {
            var node = new MeshInstance3D { Mesh = mesh, MaterialOverride = material };
            parent.AddChild(node);
            return node;
        }
        _tent = Put(this, SettlementShape.Tent());
        _person = Put(this, SettlementShape.Person());
        _arm = Put(_person, SettlementShape.Arm());
        _arm.Position = new Vector3(0.24f, 1.38f, 0);
        AddChild(_beam);
    }

    public void Show(GameHost host, in DroneState me, Call? call, double delta)
    {
        Visible = call is { Person: true, State: CallState.Accepted } && host.Terrain.HasGround && Courier.ZoneOf(me) != Zone.Dive;
        if (!Visible) return;
        _time += delta;
        var middle = host.ToScene(call!.Place.Point, 0);
        float scale = (float)(Courier.HomeWidth / me.View.Width), distance = new Vector2(middle.X, middle.Z).Length();
        if (distance < 4000) middle.Y = host.Surface(middle.X, middle.Z);
        double way = me.View.OffsetTo(call.Place.Point).Magnitude / scale;
        _tent.Visible = _person.Visible = distance < Near;
        if (_person.Visible)
        {
            Stand(_tent, Aside, 0);
            Stand(_person, Aside * 0.55f, 2.2f);
            _person.Rotation = new Vector3(0, MathF.Atan2(-_person.Position.X, -_person.Position.Z), 0); // looks at the player
            _arm.Rotation = new Vector3(0, 0, -0.5f + 0.5f * MathF.Sin((float)(_time * 7 % Mathf.Tau)));
        }
        _beam.Visible = way > 40;
        _beam.Mark(middle, CourierView.Alarm, 0.5f);
        if (way > 12) host.Hud.Mark(middle with { Y = middle.Y + 3 }, $"{call.Job.What}  {(way < 995 ? $"{way:0} m" : $"{way / 1000:0.0} km")}", CourierView.Alarm);

        void Stand(Node3D node, float x, float z)
        {
            var at = middle + new Vector3(x, 0, z) * scale;
            node.Position = at with { Y = host.Surface(at.X, at.Z) };
            node.Scale = Vector3.One * scale;
        }
    }
}
