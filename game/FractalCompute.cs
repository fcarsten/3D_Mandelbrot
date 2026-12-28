using System.Numerics;
using System.Runtime.InteropServices;
using Godot;

namespace MandelbrotFlyer;

public enum Kernel { F32, F64, Perturb }

/// <summary>Runs shaders/fractal.glsl on a rendering device. All calls must come from that device's thread.</summary>
public sealed class FractalCompute
{
    [StructLayout(LayoutKind.Sequential)]
    private struct Params
    {
        public Vector4I Center; // raw bits: vec2 or dvec2
        public Vector2I Origin;
        public float Cell;
        public int MaxIterations;
        public int OrbitLength, Pad1, Pad2, Pad3;
    }

    private readonly RenderingDevice _rd;
    private readonly Rid[] _shaders = new Rid[3];
    private readonly Rid[] _pipelines = new Rid[3];
    private Rid _orbitBuffer;
    private int _orbitLength;

    public FractalCompute(RenderingDevice rd)
    {
        _rd = rd;
        var file = GD.Load<RDShaderFile>("res://shaders/fractal.glsl");
        string[] names = ["f32", "f64", "perturb"];
        for (int i = 0; i < names.Length; i++)
        {
            var spirv = file.GetSpirV(names[i]);
            if (spirv.CompileErrorCompute != "") throw new InvalidOperationException(spirv.CompileErrorCompute);
            _shaders[i] = rd.ShaderCreateFromSpirV(spirv, names[i]);
            _pipelines[i] = rd.ComputePipelineCreate(_shaders[i]);
        }
    }

    public Rid CreateTexture(int size)
    {
        var format = new RDTextureFormat
        {
            Width = (uint)size,
            Height = (uint)size,
            Format = RenderingDevice.DataFormat.R32G32B32A32Sfloat,
            UsageBits = RenderingDevice.TextureUsageBits.StorageBit
                | RenderingDevice.TextureUsageBits.SamplingBit
                | RenderingDevice.TextureUsageBits.CanCopyFromBit,
        };
        return _rd.TextureCreate(format, new RDTextureView());
    }

    public void SetOrbit(Complex[] orbit)
    {
        var data = new float[orbit.Length * 2];
        for (int i = 0; i < orbit.Length; i++)
        {
            data[2 * i] = (float)orbit[i].Real;
            data[2 * i + 1] = (float)orbit[i].Imaginary;
        }
        var bytes = MemoryMarshal.AsBytes(data.AsSpan()).ToArray();
        if (_orbitBuffer.IsValid) _rd.FreeRid(_orbitBuffer);
        _orbitBuffer = _rd.StorageBufferCreate((uint)bytes.Length, bytes);
        _orbitLength = orbit.Length;
    }

    public void Free()
    {
        if (_orbitBuffer.IsValid) _rd.FreeRid(_orbitBuffer);
        foreach (var shader in _shaders) _rd.FreeRid(shader); // also frees the dependent pipeline
    }

    /// <summary>Records one job covering the rows [y0, y0 + rows) of a square texture.</summary>
    /// <param name="center">Absolute position; for <see cref="Kernel.Perturb"/> that of the reference point.</param>
    public void Dispatch(Kernel kernel, Rid target, int size, Complex center, double cell, int maxIterations, int y0, int rows)
    {
        int k = (int)kernel;
        var p = new Params
        {
            Origin = new Vector2I(0, y0),
            Cell = (float)cell,
            MaxIterations = maxIterations,
            OrbitLength = _orbitLength,
        };
        if (kernel == Kernel.F64)
        {
            long re = BitConverter.DoubleToInt64Bits(center.Real), im = BitConverter.DoubleToInt64Bits(center.Imaginary);
            p.Center = new Vector4I((int)re, (int)(re >> 32), (int)im, (int)(im >> 32));
        }
        else
        {
            int re = BitConverter.SingleToInt32Bits((float)center.Real), im = BitConverter.SingleToInt32Bits((float)center.Imaginary);
            p.Center = kernel == Kernel.Perturb ? new Vector4I(0, 0, re, im) : new Vector4I(re, im, 0, 0);
        }

        var uniforms = new Godot.Collections.Array<RDUniform>();
        var image = new RDUniform { UniformType = RenderingDevice.UniformType.Image, Binding = 0 };
        image.AddId(target);
        uniforms.Add(image);
        if (kernel == Kernel.Perturb)
        {
            var orbit = new RDUniform { UniformType = RenderingDevice.UniformType.StorageBuffer, Binding = 1 };
            orbit.AddId(_orbitBuffer);
            uniforms.Add(orbit);
        }
        var set = _rd.UniformSetCreate(uniforms, _shaders[k], 0);

        var push = MemoryMarshal.AsBytes(MemoryMarshal.CreateSpan(ref p, 1)).ToArray();
        long list = _rd.ComputeListBegin();
        _rd.ComputeListBindComputePipeline(list, _pipelines[k]);
        _rd.ComputeListBindUniformSet(list, set, 0);
        _rd.ComputeListSetPushConstant(list, push, (uint)push.Length);
        _rd.ComputeListDispatch(list, (uint)(size / 8), (uint)(rows / 8), 1);
        _rd.ComputeListEnd();
        _rd.FreeRid(set); // the device defers the release until the GPU is done
    }
}
