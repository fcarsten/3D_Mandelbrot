using Godot;

namespace MandelbrotFlyer.Engine;

/// <summary>A beam of light that marks a place from afar.</summary>
public partial class Beacon : MeshInstance3D
{
    private const float Length = 400;
    private readonly StandardMaterial3D _material = new()
    {
        Transparency = BaseMaterial3D.TransparencyEnum.Alpha,
        ShadingMode = BaseMaterial3D.ShadingModeEnum.Unshaded, DisableFog = true,
    };

    public Beacon()
    {
        Mesh = new CylinderMesh { TopRadius = 1, BottomRadius = 1, Height = Length, CapTop = false, CapBottom = false };
        MaterialOverride = _material;
        CastShadow = ShadowCastingSetting.Off;
    }

    /// <param name="foot">Lower end, in the scene. The drone is near the origin.</param>
    /// <param name="strength">0 to 1.</param>
    public void Mark(Vector3 foot, Color color, float strength = 0.45f)
    {
        Position = foot with { Y = foot.Y + Length / 2 };
        float radius = Math.Max(0.12f, foot.Length() * 0.002f); // visible at any distance
        Scale = new Vector3(radius, 1, radius);
        _material.AlbedoColor = new Color(color, strength);
    }
}
