using Godot;
using Mandel.Core;
using Mandel.Engine;

namespace MandelbrotFlyer.Engine;

/// <summary>Values behind the sliders, stored in user://tuning.cfg, or in a file of its own for a <see cref="Profile"/>.</summary>
public sealed class Tuning
{
    public sealed class Slider(string name, double min, double max, double step, double normal)
    {
        public string Name => name;
        public double Min => min;
        public double Max => max;
        public double Step => step;
        public double Default { get; private set; } = normal;
        public double Value { get; set; } = normal;

        /// <summary>Keeps its default, and is not shown.</summary>
        public bool Locked { get; set; }

        public void SetDefault(double value) => Default = Value = value;
    }

    /// <summary>Set by games whose terrain has nothing to do with that of the others.</summary>
    public string? Profile { get; set; }

    private string File => Profile == null ? "user://tuning.cfg" : $"user://tuning-{Profile}.cfg";

    public readonly Slider Steepness = new("Steepness", 0.1, 1.5, 0.05, 0.6);
    public readonly Slider Crags = new("Rocks and ledges", 0, 2, 0.1, 1);
    public readonly Slider Terraces = new("Terraces", 0, 0.8, 0.05, 0.35);
    public readonly Slider Period = new("Terrace spacing", 1, 16, 0.5, 4);
    public readonly Slider Water = new("Water level", 0, 4, 0.05, 0.4);
    public readonly Slider Mist = new("Mist", 0, 1, 0.05, 0.2);
    public readonly Slider MistHeight = new("Mist height", 1, 30, 0.5, 4);
    public readonly Slider Snow = new("Snow", 0, 1, 0.05, 0.2);
    public readonly Slider Flatten = new("Tame tall hills", 0, 2, 0.1, 0.5);
    public readonly Slider Plateau = new("Plateau height", 0, 40, 1, 0);
    public readonly Slider Cave = new("Tunnel height", 0, 30, 0.5, 0);
    public readonly Slider TunnelWidth = new("Tunnel width", 3, 40, 0.5, 10);
    public readonly Slider Solid = new("Rock inside the set", 0, 1, 1, 0);
    public readonly Slider Plants = new("Plants and stones", 0, 1, 0.1, 1);
    public readonly Slider Colors = new("Colour spacing", 2, 100, 1, 24);
    public readonly Slider Haze = new("Haze", 0, 3, 0.05, 1);
    public readonly Slider Clouds = new("Clouds", 0, 2, 0.1, 1);
    public readonly Slider CloudSteps = new("Cloud quality", 8, 64, 8, 16);
    public readonly Slider Time = new("Time of day", 0, 24, 0.05, Daylight.Morning);
    public readonly Slider DayLength = new("Minutes per day", 0, 60, 1, 24); // 0: time stands still
    public readonly Slider SunDirection = new("Sun direction", 0, 360, 5, 50);
    public readonly Slider Headlight = new("Headlight at night", 0, 2, 0.1, 1);

    public readonly Slider Map = new("Map: off, small, large", 0, MapView.Sizes - 1, 1, MapView.Off);
    public readonly Slider MapLens = new("Map lens", 0, 8, 0.25, 5);
    public readonly Slider MapReach = new("Map reach", 100, 4000, 100, 2000);

    public readonly Slider Debug = new("Debug display", 0, 1, 1, 0);

    public bool Ridge { get; set; }

    /// <summary>Set by games whose places were chosen for one shape of the land: nothing that changes it can be adjusted.</summary>
    public bool LandLocked { get; private set; }

    public void LockLand()
    {
        LandLocked = true;
        foreach (var s in (Slider[])[Steepness, Flatten, Plateau, Cave, TunnelWidth, Solid, Crags, Terraces, Period, Water]) s.Locked = true;
    }

    /// <summary>For games in which the time of day is part of the rules.</summary>
    public void LockTime() => Time.Locked = DayLength.Locked = true;

    /// <summary>Mist of the orientation that is not shown. In ridge mode it hides the land below the ridges, so it starts at 0 there.</summary>
    private double _otherMist;

    /// <summary>Changes between ridge and valley. Each keeps its own mist.</summary>
    public void SwitchRidge()
    {
        Ridge = !Ridge;
        (Mist.Value, _otherMist) = (_otherMist, Mist.Value);
    }
    public int Look { get; set; }

    public Slider[] Sliders => [Steepness, Flatten, Plateau, Cave, TunnelWidth, Solid, Crags, Terraces, Period, Water, Mist, MistHeight, Snow, Plants, Colors, Haze, Clouds, CloudSteps, Time, DayLength, SunDirection, Headlight, Map, MapLens, MapReach, Debug];

    /// <summary>The part that affects where things can fly.</summary>
    public Rules Rules => new(new TerrainShape(Steepness.Value, Terraces.Value, Period.Value, Ridge, Crags.Value), (float)Water.Value, (float)Flatten.Value,
        SafeHeight: Mist.Value > 0 ? Math.Max(10, 2 * (float)MistHeight.Value) : 10, Plateau: (float)Plateau.Value,
        Cave: (float)Cave.Value, TunnelWidth: (float)TunnelWidth.Value, Solid: Solid.Value > 0.5);

    public void Reset()
    {
        foreach (var s in Sliders) s.Value = s.Default;
        Ridge = false;
        _otherMist = 0;
    }

    public void Load()
    {
        var f = new ConfigFile();
        if (f.Load(File) != Error.Ok) return;
        foreach (var s in Sliders.Where(s => !s.Locked)) s.Value = Math.Clamp(f.GetValue("terrain", s.Name, s.Default).AsDouble(), s.Min, s.Max);
        Ridge = !LandLocked && f.GetValue("terrain", "Ridge", false).AsBool();
        const string other = "Mist, other orientation";
        if (f.HasSectionKey("terrain", other)) _otherMist = Math.Clamp(f.GetValue("terrain", other).AsDouble(), Mist.Min, Mist.Max);
        else if (Ridge) (Mist.Value, _otherMist) = (0, Mist.Value); // saved by a version with the same mist for both
        Look = Math.Clamp(f.GetValue("terrain", "Look", 0).AsInt32(), 0, Engine.Look.All.Length - 1);
    }

    public Error Save()
    {
        var f = new ConfigFile();
        foreach (var s in Sliders) f.SetValue("terrain", s.Name, s.Value);
        f.SetValue("terrain", "Ridge", Ridge);
        f.SetValue("terrain", "Mist, other orientation", _otherMist);
        f.SetValue("terrain", "Look", Look);
        return f.Save(File);
    }
}
