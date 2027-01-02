using Godot;
using Mandel.Engine;
using Mandel.Games;
using MandelbrotFlyer.Engine;

namespace MandelbrotFlyer.Games;

/// <summary>How a settlement is marked from afar: as a destination, as a place to fetch a parcel of the contract, for an emergency, or weaker, or only by its beam.</summary>
internal enum Mark { Normal, Goal, Fetch, Help, Minor, BeamOnly }

/// <summary>
/// A settlement in the scene. It has a fixed size in the plane, so it shrinks when zooming out, where a beam of light stands for it. In a
/// dive it sinks away, as houses would become giants.
/// </summary>
internal sealed partial class SettlementView : Node3D
{
    private const int Posts = 10;
    private const float PadSize = SettlementKit.PadSize, Near = 1500, Close = 300;

    private static readonly Color Gold = new("ffd36b");
    private readonly Settlement _place;
    private readonly House[] _houses;
    private readonly List<(MeshInstance3D Node, float X, float Z, float Lift, bool Small)> _parts = [];
    private readonly Decal _pad;
    private readonly MeshInstance3D _wheel;
    private readonly Beacon _beam = new();
    private readonly DomeView _dome = new();
    private readonly Color _color;
    private double _time;

    public SettlementView(Settlement place, Rules rules, SettlementKit kit, Material material)
    {
        (_place, _color, _houses) = (place, kit.Color, place.Houses(rules));
        var shapes = kit.Houses;
        foreach (var h in _houses) Put(shapes[h.Kind % shapes.Length], h.X, h.Z, h.Lift, h.Turn);
        for (int i = 0; i < Posts; i++) Put(kit.Post, (PadSize + 0.7f) * MathF.Cos(Mathf.Tau * i / Posts), (PadSize + 0.7f) * MathF.Sin(Mathf.Tau * i / Posts), 0, 0, true);
        for (int i = 0; i < SettlementKit.Stones; i++)
        {
            float angle = Mathf.Tau * i / SettlementKit.Stones;
            Put(kit.Kerb, PadSize * MathF.Sin(angle), PadSize * MathF.Cos(angle), 0, angle, true);
        }
        AddChild(_pad = new Decal { TextureAlbedo = kit.Pad.Paint, TextureEmission = kit.Pad.Glow, TextureNormal = kit.Smooth, CullMask = Terrain.DecalLayer, UpperFade = 0.01f, LowerFade = 0.01f });
        var mast = Put(kit.Mast, 10, 0, 0, 0.6f);
        mast.AddChild(_wheel = new MeshInstance3D { Mesh = kit.Wheel, MaterialOverride = material, Position = new Vector3(0, SettlementShape.MastHeight - 1.2f, 0.3f) });
        AddChild(_beam);
        AddChild(_dome);

        MeshInstance3D Put(Mesh mesh, float x, float z, float lift, float turn, bool small = false)
        {
            var node = new MeshInstance3D { Mesh = mesh, MaterialOverride = material, Rotation = new Vector3(0, turn, 0) };
            AddChild(node);
            _parts.Add((node, x, z, lift, small));
            return node;
        }
    }

    public Settlement Place => _place;

    /// <summary>Distance from the viewer in the scene.</summary>
    public float Distance { get; private set; }

    /// <summary>Area without trees and, around the pad, without any plants, as in <see cref="Scatter.Clearings"/>.</summary>
    public Vector4 Clearing { get; private set; }

    public void Show(GameHost host, in DroneState me, Mark mark, double delta)
    {
        _time += delta;
        var middle = host.ToScene(_place.Pad, 0);
        float scale = (float)(_place.View.Unit / me.View.Unit), distance = new Vector2(middle.X, middle.Z).Length();
        Distance = distance;
        float size = scale * (1 - Mathf.SmoothStep(1.1f, 2, scale));
        Clearing = new Vector4(middle.X, middle.Z, (Settlement.Radius + 5) * scale, (PadSize + 0.3f) * size);
        bool ground = host.Terrain.HasGround, dive = Courier.ZoneOf(me) == Zone.Dive;
        bool shown = ground && distance < Near && size > 0.01f;
        foreach (var (node, x, z, lift, small) in _parts)
        {
            node.Visible = shown && (!small || distance < Close);
            if (!node.Visible) continue;
            var at = middle + new Vector3(x, 0, z) * scale;
            node.Position = at with { Y = host.Surface(at.X, at.Z) + lift * size };
            node.Scale = Vector3.One * size;
        }
        _pad.Visible = shown;
        if (shown)
        {
            _pad.Position = middle with { Y = host.Surface(middle.X, middle.Z) };
            _pad.Size = new Vector3(2 * PadSize, 8, 2 * PadSize) * size;
            _pad.EmissionEnergy = host.Lamps * 0.8f;
        }
        _wheel.Rotation = new Vector3(0, 0, (float)(_time * 0.9 % Mathf.Tau));

        double way = _place.Distance(me.View);
        bool home = Courier.ZoneOf(me) == Zone.Home;
        Color? special = mark switch { Mark.Goal => Gold, Mark.Fetch => CourierView.Duty, Mark.Help => CourierView.Alarm, _ => null };
        float clear = !ground || dive || distance > Near ? 0 : (1 - Mathf.SmoothStep(Near * 0.6f, Near, distance)) * (home ? Mathf.Lerp(0.12f, 0.5f, Mathf.SmoothStep(30, 60, distance)) : 1);
        _dome.Show(clear > 0 ? middle with { Y = host.Surface(middle.X, middle.Z) } : middle, Settlement.Radius, Courier.DomeHeight,
            new Color(special ?? _color.Lightened(0.45f), clear));
        _beam.Visible = ground && !dive && way > 90;
        if (!_beam.Visible) return;
        // Beyond the grids, the height does not matter.
        middle.Y = distance < 4000 ? host.Surface(middle.X, middle.Z) : 0;
        var color = special ?? _color.Lightened(0.7f);
        _beam.Mark(middle, special ?? _color.Lightened(0.35f), mark is Mark.Minor or Mark.BeamOnly ? 0.15f : 0.45f);
        if (mark == Mark.BeamOnly) return;
        host.Hud.Mark(middle with { Y = middle.Y + 6 + 12 * scale }, $"{_place.Name}  {(way < 995 ? $"{way:0} m" : $"{way / 1000:0.0} km")}", mark == Mark.Minor ? new Color(color, 0.45f) : color);
    }
}
