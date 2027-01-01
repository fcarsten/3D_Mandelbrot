using Godot;

namespace MandelbrotFlyer.Engine;

/// <summary>The small dragonfly, about 2 units across and without a crew. Its eyes are its headlights.</summary>
public sealed class SmallDragonfly : DragonflyShape
{
    private static readonly Vector3 Eye = new(0.076f, 0.002f, -0.362f);

    public override float Size => 1.25f;
    public override Vector3 HeadPivot => new(0, 0, -0.225f);
    public override Vector3 TailStart => new(0, 0.004f, 0.065f);
    public override float TailStep => 0.103f;
    public override Vector3[] WingRoots { get; } = [new(0.060f, 0.090f, -0.160f), new(0.060f, 0.085f, -0.020f)];
    public override float Hang => 0.30f;
    public override float Ankle => 0.012f;
    public override Vector3 Lamp => new(Eye.X, 0, Eye.Z - 0.05f);

    public override LegPair[] Legs { get; } =
    [
        new(new Vector3(0.050f, -0.078f, -0.225f), new Vector2(0.185f, -0.440f), new Vector3(-0.012f, -0.062f, -0.030f), new Vector3(0.15f, -0.15f, 1), 0.175f, 0.180f, 0.050f, 0.0105f),
        new(new Vector3(0.064f, -0.086f, -0.180f), new Vector2(0.325f, -0.240f), new Vector3(-0.004f, -0.070f, -0.020f), new Vector3(0.20f, -0.20f, 1), 0.205f, 0.210f, 0.054f, 0.0110f),
        new(new Vector3(0.066f, -0.092f, -0.130f), new Vector2(0.300f, 0.135f), new Vector3(0.004f, -0.078f, -0.015f), new Vector3(0.22f, -0.22f, 1), 0.255f, 0.260f, 0.060f, 0.0115f),
    ];

    public SmallDragonfly()
    {
        MakeBody();
        MakeHead();
        MakeTail(7, t => Mathf.Lerp(0.052f, 0.023f, MathF.Pow(t, 0.75f)));
        MakeWings(new WingPlan(false, 0.38f, 0.095f), new WingPlan(true, 0.34f, 0.125f));
        for (int i = 0; i < 3; i++) MakeLeg(i);
    }

    private void MakeBody()
    {
        var center = new Vector3(0, 0, -0.10f);
        var radii = new Vector3(0.118f, 0.118f, 0.22f);
        float Radius(float z) => radii.X * MathF.Sqrt(Math.Max(0, 1 - MathF.Pow((z - center.Z) / radii.Z, 2)));
        new MeshMaker().Ellipsoid(center, radii, detail: 48)
            .Rod(new Vector3(0, 0, -0.27f), HeadPivot + new Vector3(0, 0, -0.03f), 0.050f, 0.046f, 20).AddTo(Body, White);
        var wood = new MeshMaker();
        foreach (float z in (float[])[-0.205f, -0.01f])
            wood.Ring(new Transform3D(Basis.Identity, new Vector3(0, 0, z)), Vector2.One * (Radius(z) + 0.001f), 0.0095f, 48);
        wood.Tube(t => new Vector3(0, Radius(Mathf.Lerp(-0.205f, -0.01f, t)), Mathf.Lerp(-0.205f, -0.01f, t)), _ => 0.009f, Vector3.Right, 12);
        foreach (var root in WingRoots) wood.Ball(root, 0.020f).Ball(root * new Vector3(-1, 1, 1), 0.020f);
        wood.Ellipsoid(new Vector3(0, -0.066f, -0.178f), new Vector3(0.066f, 0.044f, 0.088f), detail: 24); // carries the legs
        wood.AddTo(Body, Wood);
    }

    private void MakeHead()
    {
        Vector3 O(float x, float y, float z) => new Vector3(x, y, z) - HeadPivot;
        new MeshMaker().Ellipsoid(O(0, 0.004f, -0.275f), new Vector3(0.070f, 0.066f, 0.064f), detail: 32).AddTo(Head, White);
        new MeshMaker().Rod(O(-0.034f, -0.040f, -0.330f), O(0.034f, -0.040f, -0.330f), 0.011f, 0.011f).AddTo(Head, Wood);
        MakeLamps(Eye, 0.060f, 0.30f);
    }
}
