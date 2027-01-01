using Godot;

namespace MandelbrotFlyer.Engine;

/// <summary>Colours and light. Adding a look means adding an entry to <see cref="All"/>.</summary>
public sealed record Look(string Name)
{
    public required Color Low, High, Rock, Shore, Shallow, Deep, Peak;
    public required Color SkyTop, Horizon, Sun;
    public Color? Mist; // default: a lighter horizon

    /// <summary>False for looks with a light of their own at any time.</summary>
    public bool Day = true;

    /// <summary>Stars at any time.</summary>
    public bool Stars;

    public float SunEnergy = 1.4f, Ambient = 0.55f, Rainbow, Glow, Texture = 1, Clouds = 0.5f, Contrast = 1, Saturation = 1;

    public static readonly Look[] All =
    [
        new("Natural")
        {
            Low = new("3f5a26"), High = new("77773f"), Rock = new("6d6259"), Shore = new("c9b58a"),
            Shallow = new("2f8f8c"), Deep = new("062a40"), Peak = new("dfe6ee"),
            SkyTop = new("3a6fb5"), Horizon = new("b4cbe0"), Sun = new("ffe6c0"), SunEnergy = 2.2f, Ambient = 0.6f, Contrast = 1.08f, Saturation = 1.12f,
        },
        new("Desert dusk")
        {
            Low = new("9c5a33"), High = new("d19a5b"), Rock = new("6b3a2c"), Shore = new("e6c591"),
            Shallow = new("4c8f8a"), Deep = new("1b3047"), Peak = new("f3dcc0"),
            SkyTop = new("3b3f73"), Horizon = new("f0a878"), Sun = new("ffc890"), Ambient = 0.5f,
        },
        new("Psychedelic")
        {
            Low = new("ff3d81"), High = new("3dd6ff"), Rock = new("7a2bff"), Shore = new("fff27a"),
            Shallow = new("00e0c0"), Deep = new("2a0060"), Peak = new("ffffff"),
            SkyTop = new("4a1a8a"), Horizon = new("ff9ad0"), Sun = new("ffffff"), SunEnergy = 1.0f, Ambient = 0.35f, Rainbow = 1, Texture = 0.3f,
        },
        new("Neon night")
        {
            Low = new("1c2445"), High = new("2b2456"), Rock = new("1a1f3c"), Shore = new("1fb6ff"),
            Shallow = new("06283a"), Deep = new("02060d"), Peak = new("141b33"),
            SkyTop = new("02030a"), Horizon = new("141a3a"), Sun = new("8090ff"),
            Mist = new("1a2350"), SunEnergy = 1.3f, Ambient = 1.8f, Glow = 1, Texture = 0.3f, Clouds = 0, Day = false, Stars = true,
        },
        new("Relief model")
        {
            Low = new("a8a49c"), High = new("a8a49c"), Rock = new("a8a49c"), Shore = new("a8a49c"),
            Shallow = new("8fa9b8"), Deep = new("5d7a8c"), Peak = new("a8a49c"),
            SkyTop = new("8d9aa6"), Horizon = new("cfd5da"), Sun = new("ffffff"), SunEnergy = 1.1f, Ambient = 0.35f, Texture = 0, Clouds = 0, Day = false,
        },
    ];

    public void Apply(Terrain terrain)
    {
        (string, Variant)[] values =
        [
            ("low_color", Low), ("high_color", High), ("rock_color", Rock), ("shore_color", Shore),
            ("shallow_color", Shallow), ("deep_color", Deep), ("peak_color", Peak),
            ("rainbow", Rainbow), ("glow", Glow), ("texture_strength", Texture),
        ];
        foreach (var (name, value) in values) terrain.SetParameter(name, value);
    }
}
