using Godot;
using Mandel.Engine;

namespace MandelbrotFlyer.Engine;

/// <summary>A small quadcopter, 1.6 units across, built from simple shapes. Front is -z.</summary>
public partial class DroneModel : Node3D
{
    private readonly List<Node3D> _rotors = [];

    /// <summary>Accent colour, to tell players apart.</summary>
    public Color Accent { get; init; } = new("ff8a1f");

    public override void _Ready()
    {
        var shell = Material(new Color("e8eaed"), 0.35f);
        var dark = Material(new Color("23272e"), 0.6f);
        var accent = Material(Accent, 0.4f);
        Add(new BoxMesh { Size = new Vector3(0.34f, 0.13f, 0.56f) }, shell, Vector3.Zero);
        Add(new BoxMesh { Size = new Vector3(0.36f, 0.04f, 0.3f) }, accent, new Vector3(0, 0.06f, 0.04f));
        Add(new SphereMesh { Radius = 0.09f, Height = 0.18f }, dark, new Vector3(0, -0.05f, -0.27f));
        var disc = new StandardMaterial3D
        {
            AlbedoColor = new Color(0.75f, 0.8f, 0.85f, 0.18f), Transparency = BaseMaterial3D.TransparencyEnum.Alpha,
            ShadingMode = BaseMaterial3D.ShadingModeEnum.Unshaded, CullMode = BaseMaterial3D.CullModeEnum.Disabled,
        };
        foreach (int x in (int[])[-1, 1])
        {
            foreach (int z in (int[])[-1, 1])
            {
                var end = new Vector3(x * 0.5f, 0.03f, z * 0.45f);
                var arm = Add(new BoxMesh { Size = new Vector3(0.06f, 0.05f, end.Length()) }, dark, end / 2);
                arm.Rotation = new Vector3(0, Mathf.Atan2(end.X, end.Z), 0);
                Add(new CylinderMesh { TopRadius = 0.06f, BottomRadius = 0.07f, Height = 0.12f, RadialSegments = 12 }, dark, end);
                var lamp = z < 0 ? new Color("dff4ff") : new Color("ff2a2a"); // white in front, red behind
                Add(new SphereMesh { Radius = 0.035f, Height = 0.07f }, Lamp(lamp), end + new Vector3(0, -0.07f, 0));
                var rotor = new Node3D { Position = end + new Vector3(0, 0.08f, 0) };
                AddChild(rotor);
                _rotors.Add(rotor);
                rotor.AddChild(new MeshInstance3D { Mesh = new BoxMesh { Size = new Vector3(0.6f, 0.01f, 0.05f) }, MaterialOverride = dark });
                var blur = Add(new CylinderMesh { TopRadius = 0.31f, BottomRadius = 0.31f, Height = 0.004f }, disc, rotor.Position);
                blur.CastShadow = GeometryInstance3D.ShadowCastingSetting.Off;
            }
        }
    }

    /// <summary>Turns the model the way the drone flies.</summary>
    public void Pose(in DroneState s, double delta)
    {
        float tilt = FlightStyle.All[s.Style].MaxTilt;
        Rotation = new Vector3(-s.Tilt.Y * tilt, s.Heading, -s.Tilt.X * tilt);
        for (int i = 0; i < _rotors.Count; i++) _rotors[i].RotateY((i is 0 or 3 ? 1 : -1) * 47 * (float)delta);
    }

    private MeshInstance3D Add(PrimitiveMesh mesh, Material material, Vector3 at)
    {
        var node = new MeshInstance3D { Mesh = mesh, MaterialOverride = material, Position = at };
        AddChild(node);
        return node;
    }

    private static StandardMaterial3D Material(Color c, float roughness) => new() { AlbedoColor = c, Roughness = roughness };

    private static StandardMaterial3D Lamp(Color c) => new() { AlbedoColor = c, EmissionEnabled = true, Emission = c, EmissionEnergyMultiplier = 3 };
}
