using System.Globalization;
using System.IO;
using Godot;
using Mandel.Engine;

namespace MandelbrotFlyer.Engine;

/// <summary>
/// One of the places for a saved game, in user://saves. Writing goes to another file first, and the one before is kept as ".bak", which is used if the newer
/// one is damaged. Nothing is ever deleted: starting anew renames the old game to ".old".
/// </summary>
public sealed class SaveFile(string game, int slot)
{
    public const int Slots = 3;

    /// <summary>Tests use another one.</summary>
    public static string Folder { get; set; } = ProjectSettings.GlobalizePath("user://saves");

    private string Name => Path.Combine(Folder, $"{game}-{slot}.save");

    public int Slot => slot;

    /// <summary>Null if there is no game in this place.</summary>
    public SavedGame? Read()
    {
        SavedGame? worst = null;
        foreach (string name in (string[])[Name, Name + ".bak"])
        {
            if (!File.Exists(name)) continue;
            SavedGame found;
            try { found = SavedGame.Read(File.ReadAllBytes(name)); }
            catch (Exception e) when (e is IOException or UnauthorizedAccessException) { found = new SavedGame(SaveState.Damaged); }
            if (found.State == SaveState.Good) return found;
            worst ??= found;
        }
        return worst;
    }

    /// <summary>Returns false if it did not work.</summary>
    public bool Write(World world, Player me)
    {
        try
        {
            Directory.CreateDirectory(Folder);
            using (var f = File.Create(Name + ".new")) SavedGame.Write(f, world, me);
            if (File.Exists(Name)) File.Replace(Name + ".new", Name, Name + ".bak");
            else File.Move(Name + ".new", Name);
            return true;
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException)
        {
            GD.PushWarning($"Cannot save: {e.Message}");
            return false;
        }
    }

    /// <summary>Makes room for a new game.</summary>
    public void Retire()
    {
        try
        {
            if (File.Exists(Name)) File.Move(Name, Name + ".old", true);
            if (File.Exists(Name + ".bak")) File.Move(Name + ".bak", Name + ".old.bak", true);
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException) { GD.PushWarning($"Cannot rename: {e.Message}"); }
    }

    /// <summary>The lasting <see cref="Player.Key"/> of who plays on this computer: a random number in a file next to the saved games.</summary>
    public static Guid PlayerKey()
    {
        string name = Path.Combine(Folder, "player.id");
        try
        {
            if (File.Exists(name) && Guid.TryParse(File.ReadAllText(name), out var known) && known != default) return known;
            var key = Guid.NewGuid();
            Directory.CreateDirectory(Folder);
            File.WriteAllText(name, key.ToString());
            return key;
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException)
        {
            GD.PushWarning($"Cannot store who plays here: {e.Message}");
            return Guid.NewGuid();
        }
    }

    /// <summary>When a game was saved, in words.</summary>
    public static string When(DateTime utc) => utc.ToLocalTime() is var t && t.Date == DateTime.Now.Date ? $"today at {t:HH:mm}" : t.ToString("d MMMM yyyy, HH:mm", CultureInfo.InvariantCulture);
}
