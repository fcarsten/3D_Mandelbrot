using Godot;

namespace MandelbrotFlyer.Engine;

/// <summary>
/// Sets shader parameters without creating a new name object each time. Hundreds are set per frame, and cleaning up that
/// many names made .NET stop the game for up to 20 ms every few seconds.
/// </summary>
public static class ShaderNames
{
    private static readonly Dictionary<string, StringName> Names = [];

    public static StringName Of(string name) => Names.TryGetValue(name, out var known) ? known : Names[name] = new StringName(name);

    /// <summary>Not called Set, as every Godot object has a method of that name, which would be used instead and do nothing.</summary>
    public static void SetParameter(this ShaderMaterial material, string name, Variant value) => material.SetShaderParameter(Of(name), value);
}
