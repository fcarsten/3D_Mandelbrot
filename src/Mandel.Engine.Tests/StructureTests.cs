using System.Runtime.CompilerServices;
using Mandel.Engine;
using Xunit;

/// <summary>Keeps the engine reusable: it must know neither the games built on it nor Godot.</summary>
public class StructureTests
{
    [Fact]
    public void EngineLibraryKnowsNoGamesAndNoGodot()
    {
        var used = typeof(World).Assembly.GetReferencedAssemblies().Select(a => a.Name!);
        Assert.DoesNotContain(used, n => n.Contains("Godot") || n.Contains("Games"));
    }

    [Fact]
    public void EngineDisplayKnowsNoGames()
    {
        string folder = Path.Combine(Path.GetDirectoryName(Here())!, "../../game/Engine");
        var files = Directory.GetFiles(folder, "*.cs", SearchOption.AllDirectories);
        Assert.NotEmpty(files);
        Assert.All(files, f => Assert.DoesNotMatch(@"\b(Mandel|MandelbrotFlyer)\.Games\b|using .*Games;", File.ReadAllText(f)));
    }

    private static string Here([CallerFilePath] string path = "") => path;
}
