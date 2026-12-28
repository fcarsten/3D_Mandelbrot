using MandelbrotFlyer.Engine;
using System.Numerics;
using System.Runtime.InteropServices;
using Godot;
using Mandel.Core;

namespace MandelbrotFlyer.Testing;

/// <summary>M0 measurements on a private rendering device: iteration rates and agreement with the CPU.</summary>
public static class Bench
{
    private const int Size = 512, Slabs = 8, Repeats = 5;

    public static readonly BigComplex Spiral = Fractal.Misiurewicz(new(-0.77568377, 0.13646737), 23, 2, 256);

    public static void Run()
    {
        var rd = RenderingServer.CreateLocalRenderingDevice();
        GD.Print($"device: {rd.GetDeviceName()}  api: {OS.GetName()} {RenderingServer.GetVideoAdapterApiVersion()}");
        var gpu = new FractalCompute(rd);
        var texture = gpu.CreateTexture(Size);
        var seahorse = BigComplex.From(-0.7463, 0.1102, 256);
        (string Name, BigComplex C, double Width, int Max)[] cases =
        [
            ("whole set", BigComplex.From(-0.75, 0, 256), 3, 2000),
            ("seahorse", seahorse, 5e-3, 5000),
            ("spiral", Spiral, 1e-3, 5000),
            ("spiral", Spiral, 1e-6, 5000),
            ("spiral", Spiral, 1e-9, 5000),
            ("spiral", Spiral, 1e-12, 8000),
            ("spiral", Spiral, 1e-20, 10000),
            ("spiral", Spiral, 1e-30, 10000),
        ];
        GD.Print("| Place | Width | Mean iterations | Kernel | GPU ms (512x512) | G iterations/s | Worst height error (cells) | Worst Nu error, D > 1 | Escape mismatches | Largest true D among mismatches |");
        GD.Print("|---|---|---|---|---|---|---|---|---|---|");
        foreach (var c in cases)
        {
            double cell = c.Width / Size;
            var orbit = Fractal.ReferenceOrbit(c.C, c.Max);
            gpu.SetOrbit(orbit);
            var truth = Truth(c.C, cell, c.Max);
            foreach (var kernel in Enum.GetValues<Kernel>())
            {
                double digits = cell / 0.8;
                if (kernel == Kernel.F32 && digits < 1e-7) continue;
                if (kernel == Kernel.F64 && digits < 1e-15) continue;
                var times = new List<double>();
                for (int r = 0; r <= Repeats; r++)
                {
                    double ms = 0;
                    for (int s = 0; s < Slabs; s++) // separate submissions keep every job short
                    {
                        rd.CaptureTimestamp("a");
                        var first = new Complex(-Size / 2, s * Size / Slabs - Size / 2) * cell;
                        gpu.Dispatch(kernel, texture, new Vector2I(0, s * Size / Slabs), new Vector2I(Size, Size / Slabs),
                            kernel == Kernel.Perturb ? first : first + c.C.ToComplex(), c.C.ToComplex(), cell, c.Max);
                        rd.CaptureTimestamp("b");
                        rd.Submit();
                        rd.Sync();
                        ms += (rd.GetCapturedTimestampGpuTime(1) - rd.GetCapturedTimestampGpuTime(0)) / 1e6;
                    }
                    if (r > 0) times.Add(ms); // the first pass warms up the GPU clocks
                }
                times.Sort();
                double t = times[times.Count / 2];
                var data = MemoryMarshal.Cast<byte, float>(rd.TextureGetData(texture, 0)).ToArray();
                double total = 0;
                for (int i = 2; i < data.Length; i += 4) total += data[i];
                var (dErr, nuErr, mismatch, mismatchD) = Compare(data, truth);
                GD.Print($"| {c.Name} | {c.Width:0e+0} | {total / (Size * Size):0} | {kernel} | {t:0.00} | {total / t / 1e6:0.0} | {dErr:0.0e+0} | {nuErr:0.0e+0} | {mismatch}/{truth.Length} | {mismatchD:0.0e+0} |");
            }
        }
    }

    private static (int X, int Y, Sample S)[] Truth(BigComplex c, double cell, int max)
    {
        const int grid = 12;
        var result = new (int, int, Sample)[grid * grid];
        Parallel.For(0, result.Length, new ParallelOptions { MaxDegreeOfParallelism = 12 }, i =>
        {
            int x = (i % grid) * Size / grid + 5, y = i / grid * Size / grid + 5;
            result[i] = (x, y, Fractal.Exact(c.Offset((x - Size / 2) * cell, (y - Size / 2) * cell), cell, max));
        });
        return result;
    }

    /// <summary>
    /// Points much closer to the boundary than one cell are chaotic, so their iteration count is
    /// meaningless, but their height is almost zero. Hence absolute height error is what matters.
    /// </summary>
    private static (double, double, int, double) Compare(float[] data, (int X, int Y, Sample S)[] truth)
    {
        double height = 0, nu = 0, mismatchD = 0;
        int mismatch = 0;
        foreach (var (x, y, s) in truth)
        {
            int i = (y * Size + x) * 4;
            height = Math.Max(height, Math.Abs(data[i] - s.D));
            if (data[i] > 0 != s.Escaped)
            {
                mismatch++;
                mismatchD = Math.Max(mismatchD, Math.Max(s.D, data[i]));
            }
            else if (s.D > 1)
            {
                nu = Math.Max(nu, Math.Abs(data[i + 1] - s.Nu));
            }
        }
        return (height, nu, mismatch, mismatchD);
    }
}
