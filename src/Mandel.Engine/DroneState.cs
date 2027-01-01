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
    public byte CraftId;         // index into Craft.All

    // Height hold
    public float Chosen;         // above the land, set by the pilot
    public float Land;           // smoothed land height; NaN after a jump
    public float Lift;           // extra height to clear an obstacle

    // Landing
    public FlightPhase Phase;
    public LandingStop LandingStop;
    public float Sunk;           // how much lower than the least flying height the drone is, standing or just after taking off
    public Vector2 Slope;        // of the ground it stands on: rise per distance along x and z
    public float Twist;          // direction of the body relative to the heading, which is where the pilot looks

    /// <summary>
    /// Counts moves made by the game instead of the pilot. Displays must not blend across one, and between
    /// computers the state with the higher count wins.
    /// </summary>
    public int Jumps;

    public readonly Craft Craft => Craft.All[CraftId];

    public readonly Vector2 Forward => new(-MathF.Sin(Heading), -MathF.Cos(Heading));
    public readonly Vector2 Right => new(MathF.Cos(Heading), -MathF.Sin(Heading));

    /// <summary>Visible sideways lean, from flying sideways and from turning.</summary>
    public readonly float Lean => Math.Clamp(Tilt.X + Bank, -1.2f, 1.2f);

    /// <summary>State between two ticks, for a display that is faster than the simulation.</summary>
    public static DroneState Between(in DroneState a, in DroneState b, float t)
    {
        if (a.Jumps != b.Jumps) return b;
        var s = b;
        var back = (a.View.Point - b.View.Point).ToComplex();
        // Moved to the other side of a wall: no picture from inside it.
        if (back.Magnitude / Math.Max(a.View.Unit, b.View.Unit) > 2 + 2 * Math.Max(a.Velocity.Length(), b.Velocity.Length()) * World.TickSeconds) return b;
        back *= 1 - t;
        s.View = new Viewpoint(b.View.Point.Offset(back.Real, back.Imaginary), a.View.Width * Math.Pow(b.View.Width / a.View.Width, t));
        s.Y = a.Y + (b.Y - a.Y) * t;
        s.Velocity = Vector3.Lerp(a.Velocity, b.Velocity, t);
        s.Tilt = Vector2.Lerp(a.Tilt, b.Tilt, t);
        s.Bank = a.Bank + (b.Bank - a.Bank) * t;
        s.Heading = a.Heading + MathF.IEEERemainder(b.Heading - a.Heading, MathF.Tau) * t;
        s.Pitch = a.Pitch + (b.Pitch - a.Pitch) * t;
        s.Sunk = a.Sunk + (b.Sunk - a.Sunk) * t;
        s.Slope = Vector2.Lerp(a.Slope, b.Slope, t);
        s.Twist = a.Twist + MathF.IEEERemainder(b.Twist - a.Twist, MathF.Tau) * t;
        return s;
    }

    public readonly void Write(BinaryWriter w)
    {
        View.Write(w);
        foreach (float v in (ReadOnlySpan<float>)[Y, Velocity.X, Velocity.Y, Velocity.Z, Tilt.X, Tilt.Y, Bank, Heading, Pitch, ZoomSpeed, Chosen, Land, Lift, Sunk, Slope.X, Slope.Y, Twist])
            w.Write(v);
        w.Write((byte)ZoomStop);
        w.Write((byte)Phase);
        w.Write((byte)LandingStop);
        w.Write(Style);
        w.Write(CraftId);
        w.Write(Jumps);
    }

    public static DroneState Read(BinaryReader r)
    {
        var view = Viewpoint.Read(r);
        float Next(bool mayBeNaN = false)
        {
            float v = r.ReadSingle();
            return float.IsFinite(v) || mayBeNaN && float.IsNaN(v) ? v : throw new InvalidDataException("Bad number");
        }
        var s = new DroneState
        {
            View = view,
            Y = Next(), Velocity = new Vector3(Next(), Next(), Next()), Tilt = new Vector2(Next(), Next()), Bank = Next(),
            Heading = Next(), Pitch = Next(), ZoomSpeed = Next(), Chosen = Next(), Land = Next(mayBeNaN: true), Lift = Next(),
            Sunk = Next(), Slope = new Vector2(Next(), Next()), Twist = Next(),
            ZoomStop = (ZoomStop)r.ReadByte(), Phase = (FlightPhase)r.ReadByte(), LandingStop = (LandingStop)r.ReadByte(), Style = r.ReadByte(), CraftId = r.ReadByte(), Jumps = r.ReadInt32(),
        };
        return s.Style < FlightStyle.All.Length && s.CraftId < Craft.All.Length && s.Phase <= FlightPhase.Landed ? s : throw new InvalidDataException("Bad flight style, craft or phase");
    }
}
