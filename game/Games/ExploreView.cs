using Godot;
using Mandel.Engine;
using Mandel.Games;
using MandelbrotFlyer.Engine;

namespace MandelbrotFlyer.Games;

/// <summary>Display of <see cref="Explore"/>: a beam of light and a marker at the destination, and what to do next.</summary>
public partial class ExploreView : GameView
{
    private static readonly Color Gold = new("ffd36b");
    private readonly MeshInstance3D _beam = new()
    {
        Mesh = new CylinderMesh { TopRadius = 1, BottomRadius = 1, Height = 400, CapTop = false, CapBottom = false },
        MaterialOverride = new StandardMaterial3D
        {
            AlbedoColor = new Color(Gold, 0.45f), Transparency = BaseMaterial3D.TransparencyEnum.Alpha,
            ShadingMode = BaseMaterial3D.ShadingModeEnum.Unshaded, DisableFog = true,
        },
        CastShadow = GeometryInstance3D.ShadowCastingSetting.Off,
    };

    public override void _Ready() => AddChild(_beam);

    public override void Show(in DroneState me, double delta)
    {
        if (((Explore)Host.World.Game).Guide(Host.Me) is not { } g) return;
        var at = Host.ToScene(g.Place.Center, 0);
        float distance = at.Length();
        bool near = distance < 3000;
        if (near) at.Y = Host.Terrain.HasGround ? Host.Surface(at.X, at.Z) : 0;
        _beam.Visible = near && g.Advice != Advice.Arrived;
        _beam.Position = at with { Y = at.Y + 200 };
        float radius = Math.Max(0.12f, distance * 0.002f);
        _beam.Scale = new Vector3(radius, 1, radius);

        string advice = g.Advice switch
        {
            Advice.ZoomIn => "Zoom in  (RB / X)",
            Advice.ZoomOut => "Zoom out  (LB / Z)",
            Advice.Fly => "Fly to the marker",
            _ => "You are here",
        };
        Host.Hud.SetGameText($"{g.Place.Name}\n{advice}\nD-pad left, right / , .  choose     Back / Enter  jump there");
        if (g.Advice == Advice.Arrived) return;
        var mark = distance < 5000 ? at : at / distance * 5000; // keeps the direction, avoids huge numbers
        Host.Hud.Mark(mark with { Y = mark.Y + 3 }, $"{g.Place.Name}  {(distance < 1e4 ? $"{distance:0} m" : $"{distance:0.0e+0} m")}", Gold);
    }

    public override void On(WorldEvent e)
    {
        if (e is Arrived a && a.Player == Host.Me.Id) Host.Hud.Say($"Arrived: {a.Place.Name}");
    }
}
