using System.Numerics;
using Mandel.Core;

namespace Mandel.Engine;

public enum ZoomStop : byte { None, Deepest, NothingFiner, NotAllowed }

/// <summary>
/// Complete state of a drone. A plain value: copying it is a snapshot, and
/// <see cref="Flight.Step"/> turns one into the next.
/// </summary>
public struct DroneState
{
    public Viewpoint View;       // position and scale; other players may be at another scale
    public float Y;              // height in units of the view
    public Vector3 Velocity;     // units per second
    public Vector2 Tilt;         // share of the largest tilt: x right, y forward
    public float Bank;           // extra lean into a turn, as a share of the largest tilt: positive to the right
    public float Heading, Pitch; // where the pilot looks
    public float ZoomSpeed;
    public ZoomStop ZoomStop;
    public byte Style;

    // Height hold
    public float Chosen;         // above the land, set by the pilot
    public float Land;           // smoothed land height; NaN after a jump
    public float Lift;           // extra height to clear an obstacle

    /// <summary>
    /// Counts moves made by the game instead of the pilot. Displays must not blend across one, and between
    /// computers the state with the higher count wins.
    /// </summary>
    public int Jumps;

    public readonly Vector2 Forward => new(-MathF.Sin(Heading), -MathF.Cos(Heading));
    public readonly Vector2 Right => new(MathF.Cos(Heading), -MathF.Sin(Heading));

    /// <summary>Visible sideways lean, from flying sideways and from turning.</summary>
    public readonly float Lean => Math.Clamp(Tilt.X + Bank, -1.2f, 1.2f);

    /// <summary>State between two ticks, for a display that is faster than the simulation.</summary>
    public static DroneState Between(in DroneState a, in DroneState b, float t)
    {
        if (a.Jumps != b.Jumps) return b;
        var s = b;
        var back = (a.View.Point - b.View.Point).ToComplex() * (1 - t);
        s.View = new Viewpoint(b.View.Point.Offset(back.Real, back.Imaginary), a.View.Width * Math.Pow(b.View.Width / a.View.Width, t));
        s.Y = a.Y + (b.Y - a.Y) * t;
        s.Velocity = Vector3.Lerp(a.Velocity, b.Velocity, t);
        s.Tilt = Vector2.Lerp(a.Tilt, b.Tilt, t);
        s.Bank = a.Bank + (b.Bank - a.Bank) * t;
        s.Heading = a.Heading + MathF.IEEERemainder(b.Heading - a.Heading, MathF.Tau) * t;
        s.Pitch = a.Pitch + (b.Pitch - a.Pitch) * t;
        return s;
    }

    public readonly void Write(BinaryWriter w)
    {
        WriteFixed(w, View.Point.Re);
        WriteFixed(w, View.Point.Im);
        w.Write(View.Width);
        foreach (float v in (ReadOnlySpan<float>)[Y, Velocity.X, Velocity.Y, Velocity.Z, Tilt.X, Tilt.Y, Bank, Heading, Pitch, ZoomSpeed, Chosen, Land, Lift])
            w.Write(v);
        w.Write((byte)ZoomStop);
        w.Write(Style);
        w.Write(Jumps);
    }

    public static DroneState Read(BinaryReader r)
    {
        var point = new BigComplex(ReadFixed(r), ReadFixed(r), Places.Bits);
        double width = r.ReadDouble();
        if (!(width >= Viewpoint.MinWidth && width <= Viewpoint.MaxWidth)) throw new InvalidDataException("Bad scale");
        float Next(bool mayBeNaN = false)
        {
            float v = r.ReadSingle();
            return float.IsFinite(v) || mayBeNaN && float.IsNaN(v) ? v : throw new InvalidDataException("Bad number");
        }
        var s = new DroneState
        {
            View = new Viewpoint(point, width),
            Y = Next(), Velocity = new Vector3(Next(), Next(), Next()), Tilt = new Vector2(Next(), Next()), Bank = Next(),
            Heading = Next(), Pitch = Next(), ZoomSpeed = Next(), Chosen = Next(), Land = Next(mayBeNaN: true), Lift = Next(),
            ZoomStop = (ZoomStop)r.ReadByte(), Style = r.ReadByte(), Jumps = r.ReadInt32(),
        };
        return s.Style < FlightStyle.All.Length ? s : throw new InvalidDataException("Bad flight style");
    }

    private static void WriteFixed(BinaryWriter w, BigInteger v)
    {
        var bytes = v.ToByteArray();
        w.Write((byte)bytes.Length);
        w.Write(bytes);
    }

    private static BigInteger ReadFixed(BinaryReader r)
    {
        int length = r.ReadByte();
        if (length is 0 or > Places.Bits / 8 + 2) throw new InvalidDataException("Bad position");
        var bytes = r.ReadBytes(length);
        return bytes.Length == length ? new BigInteger(bytes) : throw new EndOfStreamException();
    }
}
