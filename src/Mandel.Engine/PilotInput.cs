namespace Mandel.Engine;

[Flags]
public enum Buttons : byte
{
    None = 0,
    Boost = 1,          // held
    Next = 2,           // the others are set for exactly one tick per press; games decide what they mean
    Previous = 4,
    Action = 8,
    Special = 16,
    Ghost = 32,         // held: passes through the walls of tunnels, for testing
}

/// <summary>
/// Everything a player does in one tick. The simulation gets player intentions only through this, so
/// keyboard, gamepad, test script and network are interchangeable.
/// </summary>
/// <param name="Forward">-1 to 1, like Right, Climb and Zoom (positive zooms in).</param>
/// <param name="Heading">Absolute direction in radians, so that turning is as smooth as the display.</param>
/// <param name="Style">Index into <see cref="FlightStyle.All"/>.</param>
/// <param name="CraftId">Index into <see cref="Craft.All"/>.</param>
public readonly record struct PilotInput(
    float Forward, float Right, float Climb, float Zoom, float Heading, float Pitch, byte Style = 0, Buttons Buttons = Buttons.None, byte CraftId = 0)
{
    /// <summary>Input may come from another computer, so nothing about it is trusted.</summary>
    public PilotInput Clean() => new(Limit(Forward), Limit(Right), Limit(Climb), Limit(Zoom),
        float.IsFinite(Heading) ? MathF.IEEERemainder(Heading, MathF.Tau) : 0, float.IsFinite(Pitch) ? Math.Clamp(Pitch, -1.5f, 1.5f) : 0,
        (byte)Math.Min(Style, FlightStyle.All.Length - 1), Buttons, (byte)Math.Min(CraftId, Craft.All.Length - 1));

    private static float Limit(float v) => float.IsFinite(v) ? Math.Clamp(v, -1, 1) : 0;

    public void Write(BinaryWriter w)
    {
        foreach (float v in (ReadOnlySpan<float>)[Forward, Right, Climb, Zoom, Heading, Pitch]) w.Write(v);
        w.Write(Style);
        w.Write((byte)Buttons);
        w.Write(CraftId);
    }

    public static PilotInput Read(BinaryReader r) => new PilotInput(r.ReadSingle(), r.ReadSingle(), r.ReadSingle(),
        r.ReadSingle(), r.ReadSingle(), r.ReadSingle(), r.ReadByte(), (Buttons)r.ReadByte(), r.ReadByte()).Clean();
}
