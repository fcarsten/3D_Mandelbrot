using Godot;
using Mandel.Core;
using Mandel.Engine;

namespace MandelbrotFlyer.Engine;

/// <summary>Values behind the sliders, stored in user://tuning.cfg.</summary>
public sealed class Tuning
{
    public sealed record Slider(string Name, double Min, double Max, double Step, double Default)
    {
        public double Value { get; set; } = Default;
    }

    private const string File = "user://tuning.cfg";

    public readonly Slider Steepness = new("Steepness", 0.1, 1.5, 0.05, 0.6);
    public readonly Slider Terraces = new("Terraces", 0, 0.8, 0.05, 0.35);
    public readonly Slider Period = new("Terrace spacing", 1, 16, 0.5, 4);
    public readonly Slider Water = new("Water level", 0, 4, 0.05, 0.4);
    public readonly Slider Mist = new("Mist", 0, 1, 0.05, 0.4);
    public readonly Slider MistHeight = new("Mist height", 1, 30, 0.5, 5);
    public readonly Slider Snow = new("Snow", 0, 1, 0.05, 0.2);
    public readonly Slider Flatten = new("Tame tall hills", 0, 2, 0.1, 0.5);
    public readonly Slider Colors = new("Colour spacing", 2, 100, 1, 24);
    public readonly Slider Haze = new("Haze", 0, 3, 0.05, 1);
    public readonly Slider SunHeight = new("Sun height", 3, 85, 1, 32);
    public readonly Slider SunDirection = new("Sun direction", 0, 360, 5, 50);

    public bool Ridge { get; set; }
    public int Look { get; set; }

    public Slider[] Sliders => [Steepness, Flatten, Terraces, Period, Water, Mist, MistHeight, Snow, Colors, Haze, SunHeight, SunDirection];

    /// <summary>The part that affects where things can fly.</summary>
    public Rules Rules => new(new TerrainShape(Steepness.Value, Terraces.Value, Period.Value, Ridge), (float)Water.Value, (float)Flatten.Value,
        SafeHeight: Mist.Value > 0 ? Math.Max(10, 2 * (float)MistHeight.Value) : 10);

    public void Reset()
    {
        foreach (var s in Sliders) s.Value = s.Default;
        Ridge = false;
    }

    public void Load()
    {
        var f = new ConfigFile();
        if (f.Load(File) != Error.Ok) return;
        foreach (var s in Sliders) s.Value = Math.Clamp(f.GetValue("terrain", s.Name, s.Default).AsDouble(), s.Min, s.Max);
        Ridge = f.GetValue("terrain", "Ridge", false).AsBool();
        Look = Math.Clamp(f.GetValue("terrain", "Look", 0).AsInt32(), 0, Engine.Look.All.Length - 1);
    }

    public Error Save()
    {
        var f = new ConfigFile();
        foreach (var s in Sliders) f.SetValue("terrain", s.Name, s.Value);
        f.SetValue("terrain", "Ridge", Ridge);
        f.SetValue("terrain", "Look", Look);
        return f.Save(File);
    }
}
