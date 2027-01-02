using Godot;
using MandelbrotFlyer.Engine;

namespace MandelbrotFlyer.Games;

/// <summary>
/// The dome around a settlement: who flies into it is brought to home scale, who flies above it passes over. It has the same size for a player at any
/// scale from home outwards, as in the rules, see <see cref="Mandel.Games.Courier.DomeRadius"/>.
/// </summary>
internal sealed partial class DomeView : MeshInstance3D
{
    private const int Around = 64, Up = 14;
    private static ArrayMesh? _shape;
    private static ShaderMaterial? _look;

    public DomeView()
    {
        Mesh = _shape ??= Shape();
        MaterialOverride = _look ??= new ShaderMaterial { Shader = GD.Load<Shader>("res://shaders/dome.gdshader"), RenderPriority = -1 }; // behind the wings
        CastShadow = ShadowCastingSetting.Off;
    }

    public void Show(Vector3 foot, float radius, float height, Color color)
    {
        Visible = color.A > 0.01f;
        if (!Visible) return;
        Position = foot;
        Scale = new Vector3(radius, height, radius);
        SetInstanceShaderParameter(ShaderNames.Of("tint"), color);
    }

    /// <summary>Half a ball with a radius of 1, and a wall below it for places where the land falls away.</summary>
    private static ArrayMesh Shape()
    {
        var tool = new SurfaceTool();
        tool.Begin(Mesh.PrimitiveType.Triangles);
        for (int i = -1; i <= Up; i++)
        {
            var (sin, cos) = i < 0 ? (-1f, 1f) : MathF.SinCos(MathF.PI / 2 * i / Up);
            for (int k = 0; k <= Around; k++)
            {
                var (z, x) = MathF.SinCos(Mathf.Tau * k / Around);
                tool.SetNormal(i < 0 ? new Vector3(x, 0, z) : new Vector3(x * cos, sin, z * cos));
                tool.AddVertex(new Vector3(x * cos, sin, z * cos));
            }
        }
        for (int i = 0; i <= Up; i++)
            for (int k = 0; k < Around; k++)
            {
                int a = i * (Around + 1) + k, b = a + Around + 1;
                foreach (int n in (ReadOnlySpan<int>)[a, b, a + 1, a + 1, b, b + 1]) tool.AddIndex(n);
            }
        return tool.Commit();
    }
}
