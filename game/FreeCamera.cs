using System.Numerics;
using Godot;
using Vector2 = Godot.Vector2;
using Vector3 = Godot.Vector3;

namespace MandelbrotFlyer;

/// <summary>
/// Simple free camera. It stays at x = z = 0 and reports how far to move the world instead. The drone
/// replaces it in M3.
/// </summary>
public partial class FreeCamera : Camera3D
{
    private const float Clearance = 0.6f, Ceiling = 150, Speed = 16, LookSpeed = 1.8f;
    private float _yaw, _pitch;
    private float _chosenHeight; // what the pilot set; terrain only lifts the camera temporarily
    private Vector3 _velocity;

    /// <summary>Set by tests to fly without a person: x = right, y = forward.</summary>
    public Vector2? Autopilot { get; set; }

    /// <summary>Unit vector of the view direction in the complex plane.</summary>
    public Complex Heading => new(-Math.Sin(_yaw), -Math.Cos(_yaw));

    public bool FlyingForward => _velocity.X * Heading.Real + _velocity.Z * Heading.Imaginary > Speed * 0.3;

    public void Reset(float height, float yaw, float pitch)
    {
        (Position, _yaw, _pitch, _velocity) = (new Vector3(0, height, 0), yaw, pitch, Vector3.Zero);
        _chosenHeight = height;
        Rotation = new Vector3(_pitch, _yaw, 0);
    }

    public override void _UnhandledInput(InputEvent e)
    {
        if (e is InputEventMouseMotion m && Input.IsMouseButtonPressed(MouseButton.Right))
            Turn(-m.Relative.X * 0.003f, -m.Relative.Y * 0.003f);
    }

    public void Turn(float yaw, float pitch)
    {
        _yaw += yaw;
        _pitch = Math.Clamp(_pitch + pitch, -1.5f, 1.5f);
        Rotation = new Vector3(_pitch, _yaw, 0);
    }

    /// <summary>Applies the controls and returns the horizontal movement in units.</summary>
    public Vector2 Fly(double delta)
    {
        float dt = (float)Math.Min(delta, 0.05);
        var look = Stick(JoyAxis.RightX, JoyAxis.RightY);
        Turn(-look.X * LookSpeed * dt, -look.Y * LookSpeed * dt);

        var move = Stick(JoyAxis.LeftX, JoyAxis.LeftY)
            + new Vector2(Pressed(Key.D) - Pressed(Key.A), Pressed(Key.S) - Pressed(Key.W));
        float climb = Input.GetJoyAxis(0, JoyAxis.TriggerRight) - Input.GetJoyAxis(0, JoyAxis.TriggerLeft)
            + Pressed(Key.E) - Pressed(Key.Q);
        if (Math.Abs(climb) < 0.05f) climb = 0;
        float speed = Speed * (1 + Math.Max(Position.Y, 0) / 30) * (Input.IsKeyPressed(Key.Shift) ? 3 : 1);
        if (Autopilot is { } auto) (move, climb, speed) = (new Vector2(auto.X, -auto.Y), 0, Speed);
        // Move level with the ground whatever the camera pitch.
        var target = (new Vector3(move.X, 0, move.Y).Rotated(Vector3.Up, _yaw) + Vector3.Up * climb * 0.7f) * speed;
        _velocity = _velocity.Lerp(target, 1 - MathF.Exp(-5 * dt));
        if (climb != 0 || Math.Abs(_velocity.Y) > 0.1f)
            Position = Position with { Y = _chosenHeight = Math.Min(Position.Y + _velocity.Y * dt, Ceiling) };
        return new Vector2(_velocity.X, _velocity.Z) * dt;
    }

    /// <summary>
    /// Lifts the camera over the ground, starting early for ground that rises ahead, and returns it to
    /// the height the pilot chose once the ground allows.
    /// </summary>
    public void StayAbove(float ground, float groundAhead, double delta)
    {
        float y = Position.Y, target = Math.Max(_chosenHeight, Math.Max(ground, groundAhead) + Clearance);
        float rate = target > y ? 4 : 1; // down gently, to glide over a row of hills
        y = Mathf.Lerp(y, target, 1 - MathF.Exp(-rate * (float)delta));
        Position = Position with { Y = Math.Max(y, ground + Clearance) };
    }

    private static float Pressed(Key k) => Input.IsPhysicalKeyPressed(k) ? 1 : 0;

    private static Vector2 Stick(JoyAxis x, JoyAxis y)
    {
        var v = new Vector2(Input.GetJoyAxis(0, x), Input.GetJoyAxis(0, y));
        float length = v.Length();
        if (length < 0.15f) return Vector2.Zero;
        float scaled = Math.Min((length - 0.15f) / 0.85f, 1);
        return v / length * scaled * scaled; // finer control near the centre
    }
}
