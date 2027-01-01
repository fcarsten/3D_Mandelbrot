using Godot;

namespace MandelbrotFlyer.Engine;

/// <summary>
/// Finds a folder for pictures or videos in which this program may really write. That has to be tried out: the protection of
/// Windows against ransomware ("Controlled folder access") keeps unknown programs out of Pictures and Videos, and then reports
/// that a file was not found.
/// </summary>
public sealed class SaveFolder(OS.SystemDir usual, string key)
{
    private const string Settings = "user://capture.cfg";
    private string? _found;

    /// <summary>For tests: the places to try.</summary>
    public string[]? Places { get; set; }

    /// <summary>True if the usual place could not be used.</summary>
    public bool Elsewhere { get; private set; }

    /// <summary>The first of the possible folders that works, created if necessary; null if there is none.</summary>
    public string? Find()
    {
        if (_found != null && Works(_found)) return _found;
        var places = Places ?? [Chosen(), Inside(OS.GetSystemDir(usual)), Inside(OS.GetSystemDir(OS.SystemDir.Downloads)),
            Inside(System.Environment.GetFolderPath(System.Environment.SpecialFolder.UserProfile))];
        _found = places.FirstOrDefault(p => p != "" && Works(p));
        Elsewhere = _found != null && _found != places.First(p => p != "");
        return _found;
    }

    /// <summary>Takes a folder picked by the player and remembers it, if it works.</summary>
    public bool Choose(string folder)
    {
        if (!Works(folder)) return false;
        (_found, Elsewhere) = (folder, false);
        if (Places != null) return true;
        var f = new ConfigFile();
        f.Load(Settings); // keeps the other folder
        f.SetValue("folders", key, folder);
        f.Save(Settings);
        return true;
    }

    private string Chosen()
    {
        var f = new ConfigFile();
        return f.Load(Settings) == Error.Ok ? f.GetValue("folders", key, "").AsString() : "";
    }

    private static string Inside(string parent) => parent == "" ? "" : Path.Combine(Path.GetFullPath(parent), "Mandelbrot Flyer");

    private static bool Works(string folder)
    {
        try
        {
            Directory.CreateDirectory(folder);
            string probe = Path.Combine(folder, $"{Guid.NewGuid():N}.tmp");
            File.WriteAllBytes(probe, [1]);
            File.Delete(probe);
            return true;
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException or ArgumentException or NotSupportedException or System.Security.SecurityException)
        {
            return false;
        }
    }
}
