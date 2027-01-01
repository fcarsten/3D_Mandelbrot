using System.Runtime.InteropServices;
using Godot;
using Mandel.Core;

namespace MandelbrotFlyer.Engine;

/// <summary>Runs shaders/shape.glsl: fractal samples to height, normal and colour input.</summary>
public sealed class ShapeCompute
{
    private readonly RenderingDevice _rd;
    private readonly Rid _shader, _pipeline;
    private readonly Dictionary<Rid, Rid> _sets = []; // by target; freed together with the textures

    public ShapeCompute(RenderingDevice rd)
    {
        _rd = rd;
        var spirv = GD.Load<RDShaderFile>("res://shaders/shape.glsl").GetSpirV();
        if (spirv.CompileErrorCompute != "") throw new InvalidOperationException(spirv.CompileErrorCompute);
        _shader = rd.ShaderCreateFromSpirV(spirv, "shape");
        _pipeline = rd.ComputePipelineCreate(_shader);
    }

    public void Dispatch(Rid field, Rid shape, Rid tint, Vector2I texel, Vector2I count, TerrainShape s, double cell, Spot first)
    {
        if (!_sets.TryGetValue(shape, out var set))
        {
            var uniforms = new Godot.Collections.Array<RDUniform>();
            Rid[] images = [field, shape, tint];
            for (int i = 0; i < images.Length; i++)
            {
                var u = new RDUniform { UniformType = RenderingDevice.UniformType.Image, Binding = i };
                u.AddId(images[i]);
                uniforms.Add(u);
            }
            _sets[shape] = set = _rd.UniformSetCreate(uniforms, _shader, 0);
        }
        float[] values =
        [
            (float)(s.Ridge ? -s.Steepness : s.Steepness), (float)s.Terraces, (float)s.Period,
            (float)(TerrainShape.PlaneDistanceLimit / cell),
            BitConverter.Int32BitsToSingle(texel.X), BitConverter.Int32BitsToSingle(texel.Y),
            BitConverter.Int32BitsToSingle((int)first.X), BitConverter.Int32BitsToSingle((int)first.Y),
            BitConverter.Int32BitsToSingle(first.Level), (float)s.Crags, 0, 0,
        ];
        var push = MemoryMarshal.AsBytes(values.AsSpan()).ToArray();
        long list = _rd.ComputeListBegin();
        _rd.ComputeListBindComputePipeline(list, _pipeline);
        _rd.ComputeListBindUniformSet(list, set, 0);
        _rd.ComputeListSetPushConstant(list, push, (uint)push.Length);
        _rd.ComputeListDispatch(list, (uint)(count.X / 8), (uint)(count.Y / 8), 1);
        _rd.ComputeListEnd();
    }

    public void Free() => _rd.FreeRid(_shader);
}
