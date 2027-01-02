using System.Security.Cryptography;

namespace Mandel.Engine;

public enum SaveState { Good, Damaged, OtherVersion }

/// <summary>
/// A game in a file: a short description for a list, then the complete state of the <see cref="World"/> with a checksum. Nothing of a file is taken over
/// before it has been checked as a whole.
/// </summary>
/// <param name="Saved">In UTC.</param>
public sealed record SavedGame(SaveState State, string Summary = "", DateTime Saved = default, byte[]? Data = null)
{
    private const uint Mark = 0x5356424D; // MBVS
    private const int Most = 16 << 20;

    public static void Write(Stream to, World world, Player player)
    {
        var body = new MemoryStream();
        using (var w = new BinaryWriter(body, System.Text.Encoding.UTF8, true)) world.Write(w);
        var all = new MemoryStream();
        using (var w = new BinaryWriter(all, System.Text.Encoding.UTF8, true))
        {
            w.Write(Mark);
            w.Write(World.Version);
            w.Write(DateTime.UtcNow.Ticks);
            w.Write(world.Game.Summary(player));
            w.Write((int)body.Length);
            w.Write(body.GetBuffer(), 0, (int)body.Length);
        }
        var bytes = all.ToArray();
        to.Write(bytes);
        to.Write(SHA256.HashData(bytes));
    }

    /// <summary>Never throws because of the content.</summary>
    public static SavedGame Read(byte[] file)
    {
        const int sum = SHA256.HashSizeInBytes;
        if (file.Length is < sum + 8 or > Most) return new(SaveState.Damaged);
        if (!SHA256.HashData(file.AsSpan(..^sum)).AsSpan().SequenceEqual(file.AsSpan(^sum..))) return new(SaveState.Damaged);
        try
        {
            using var r = new BinaryReader(new MemoryStream(file, 0, file.Length - sum));
            if (r.ReadUInt32() != Mark) return new(SaveState.Damaged);
            if (r.ReadInt32() != World.Version) return new(SaveState.OtherVersion);
            var saved = new DateTime(r.ReadInt64(), DateTimeKind.Utc);
            string summary = r.ReadString();
            int length = r.ReadInt32();
            return r.ReadBytes(length) is var data && data.Length == length ? new(SaveState.Good, summary, saved, data) : new(SaveState.Damaged);
        }
        catch (Exception e) when (e is IOException or ArgumentException) { return new(SaveState.Damaged); }
    }

    /// <summary>Replaces the state of a world that has just been started with the same game.</summary>
    public void Load(World world)
    {
        world.Read(new BinaryReader(new MemoryStream(Data ?? throw new InvalidOperationException("Nothing to load"))));
        foreach (var p in world.Players) if (p.Ground != null) world.Game.Resumed(world, p);
    }
}
