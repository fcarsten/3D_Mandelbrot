using Godot;

namespace MandelbrotFlyer;

/// <summary>Simple free camera for judging the terrain. The drone replaces it in M3.</summary>
public partial class FreeCamera : Camera3D
{
    private const float Clearance = 0.6f, Range = 250, Speed = 14, LookSpeed = 1.8f;
    private float _yaw, _pitch;
    private Vector3 _velocity;

    /// <summary>Lowest allowed height of the surface at a position.</summary>
    public Func<float, float, float> Surface { get; set; } = (_, _) => 0;

    public void Reset(Vector3 position, float yaw, float pitch)
    {
        (Position, _yaw, _pitch, _velocity) = (position, yaw, pitch, Vector3.Zero);
        Rotation = new Vector3(_pitch, _yaw, 0);
        StayAbove();
    }

    public void StayAbove() =>
        Position = Position with { Y = Math.Max(Position.Y, Surface(Position.X, Position.Z) + Clearance) };

    public override void _UnhandledInput(InputEvent e)
    {
        if (e is InputEventMouseMotion m && Input.IsMouseButtonPressed(MouseButton.Right))
            Turn(-m.Relative.X * 0.003f, -m.Relative.Y * 0.003f);
    }

    private void Turn(float yaw, float pitch)
    {
        _yaw += yaw;
        _pitch = Math.Clamp(_pitch + pitch, -1.5f, 1.5f);
    }

    public override void _Process(double delta)
    {
        float dt = (float)Math.Min(delta, 0.05);
        var look = Stick(JoyAxis.RightX, JoyAxis.RightY);
        Turn(-look.X * LookSpeed * dt, -look.Y * LookSpeed * dt);
        Rotation = new Vector3(_pitch, _yaw, 0);

        var move = Stick(JoyAxis.LeftX, JoyAxis.LeftY);
        move += new Vector2(Key(Godot.Key.D) - Key(Godot.Key.A), Key(Godot.Key.S) - Key(Godot.Key.W));
        float climb = Input.GetJoyAxis(0, JoyAxis.TriggerRight) - Input.GetJoyAxis(0, JoyAxis.TriggerLeft)
            + Key(Godot.Key.E) - Key(Godot.Key.Q);
        if (Math.Abs(climb) < 0.05f) climb = 0;
        // Move level with the ground whatever the camera pitch; faster when higher up.
        float speed = Speed * (1 + Math.Max(Position.Y, 0) / 15) * (Input.IsKeyPressed(Godot.Key.Shift) ? 3 : 1);
        var target = (new Vector3(move.X, 0, move.Y).Rotated(Vector3.Up, _yaw) + Vector3.Up * climb * 0.7f) * speed;
        _velocity = _velocity.Lerp(target, 1 - MathF.Exp(-5 * dt));
        var p = Position + _velocity * dt;
        Position = new Vector3(Math.Clamp(p.X, -Range, Range), Math.Min(p.Y, 400), Math.Clamp(p.Z, -Range, Range));
        StayAbove();
    }

    private static float Key(Key k) => Input.IsPhysicalKeyPressed(k) ? 1 : 0;

    private static Vector2 Stick(JoyAxis x, JoyAxis y)
    {
        var v = new Vector2(Input.GetJoyAxis(0, x), Input.GetJoyAxis(0, y));
        float length = v.Length();
        if (length < 0.15f) return Vector2.Zero;
        float scaled = Math.Min((length - 0.15f) / 0.85f, 1);
        return v / length * scaled * scaled; // finer control near the centre
    }
}
