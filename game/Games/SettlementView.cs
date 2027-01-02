using Godot;
using Mandel.Engine;
using Mandel.Games;
using MandelbrotFlyer.Engine;

namespace MandelbrotFlyer.Games;

/// <summary>
/// A settlement in the scene. It has a fixed size in the plane, so it shrinks when zooming out, where a beam of light stands for it. In a
/// dive it sinks away, as houses would become giants.
/// </summary>
internal sealed partial class SettlementView : Node3D
{
    private const int Posts = 10;
    private const float PadSize = 6, Near = 1500;

    private readonly Settlement _place;
    private readonly House[] _houses;
    private readonly List<(MeshInstance3D Node, float X, float Z, float Lift)> _parts = [];
    private readonly MeshInstance3D _wheel;
    private readonly Beacon _beam = new();
    private readonly Color _color;
    private double _time;

    public SettlementView(Settlement place, Rules rules, Color color, Material material)
    {
        (_place, _color, _houses) = (place, color, place.Houses(rules));
        var shapes = SettlementShape.Houses(color);
        foreach (var h in _houses) Put(shapes[h.Kind % shapes.Length], h.X, h.Z, h.Lift, h.Turn);
        var post = SettlementShape.Post();
        for (int i = 0; i < Posts; i++) Put(post, PadSize * MathF.Cos(Mathf.Tau * i / Posts), PadSize * MathF.Sin(Mathf.Tau * i / Posts), 0, 0);
        var mast = Put(SettlementShape.Mast(), 8.5f, 0, 0, 0.6f);
        mast.AddChild(_wheel = new MeshInstance3D { Mesh = SettlementShape.Wheel(), MaterialOverride = material, Position = new Vector3(0, SettlementShape.MastHeight - 1.2f, 0.3f) });
        AddChild(_beam);

        MeshInstance3D Put(Mesh mesh, float x, float z, float lift, float turn)
        {
            var node = new MeshInstance3D { Mesh = mesh, MaterialOverride = material, Rotation = new Vector3(0, turn, 0) };
            AddChild(node);
            _parts.Add((node, x, z, lift));
            return node;
        }
    }

    /// <summary>Area without trees, in the scene: middle and radius.</summary>
    public Vector3 Clearing { get; private set; }

    public void Show(GameHost host, in DroneState me, double delta)
    {
        _time += delta;
        var middle = host.ToScene(_place.Pad, 0);
        float scale = (float)(_place.View.Unit / me.View.Unit), distance = new Vector2(middle.X, middle.Z).Length();
        Clearing = new Vector3(middle.X, middle.Z, (Settlement.Radius + 5) * scale);
        bool ground = host.Terrain.HasGround, dive = Courier.ZoneOf(me) == Zone.Dive;
        float size = scale * (1 - Mathf.SmoothStep(1.1f, 2, scale));
        bool shown = ground && distance < Near && size > 0.01f;
        foreach (var (node, x, z, lift) in _parts)
        {
            node.Visible = shown;
            if (!shown) continue;
            var at = middle + new Vector3(x, 0, z) * scale;
            node.Position = at with { Y = host.Surface(at.X, at.Z) + lift * size };
            node.Scale = Vector3.One * size;
        }
        _wheel.Rotation = new Vector3(0, 0, (float)(_time * 0.9 % Mathf.Tau));

        double way = _place.Distance(me.View);
        _beam.Visible = ground && !dive && way > 90;
        if (!_beam.Visible) return;
        // Beyond the grids, the height does not matter.
        middle.Y = distance < 4000 ? host.Surface(middle.X, middle.Z) : 0;
        _beam.Mark(middle, _color.Lightened(0.35f));
        host.Hud.Mark(middle with { Y = middle.Y + 6 + 12 * scale }, $"{_place.Name}  {(way < 995 ? $"{way:0} m" : $"{way / 1000:0.0} km")}", _color.Lightened(0.7f));
    }
}
