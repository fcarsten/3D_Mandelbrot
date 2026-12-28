using Godot;

namespace MandelbrotFlyer.Engine;

/// <summary>Simple sounds, calculated instead of loaded from files.</summary>
public partial class Tones : Node
{
    private const int Rate = 44100;
    private readonly Dictionary<(float, float, float), AudioStreamWav> _made = [];
    private readonly List<AudioStreamPlayer> _players = [];
    private int _next;

    public bool Muted { get; set; }

    public override void _Ready()
    {
        for (int i = 0; i < 8; i++)
        {
            var p = new AudioStreamPlayer();
            _players.Add(p);
            AddChild(p);
        }
    }

    /// <summary>Plays a soft tone that glides from one frequency to another.</summary>
    /// <param name="volume">In decibels; 0 is the loudest.</param>
    public void Play(float from, float to, float seconds, float volume = -14)
    {
        if (Muted) return;
        if (!_made.TryGetValue((from, to, seconds), out var sound)) _made[(from, to, seconds)] = sound = Make(from, to, seconds);
        var p = _players[_next++ % _players.Count];
        (p.Stream, p.VolumeDb) = (sound, volume);
        p.Play();
    }

    private static AudioStreamWav Make(float from, float to, float seconds)
    {
        int count = (int)(Rate * seconds);
        var data = new byte[count * 2];
        double phase = 0;
        for (int i = 0; i < count; i++)
        {
            double t = (double)i / count;
            phase += Math.Tau * from * Math.Pow(to / from, t) / Rate;
            double envelope = Math.Min(1, i / (Rate * 0.006)) * Math.Pow(1 - t, 2); // no clicks at either end
            double v = (Math.Sin(phase) + 0.25 * Math.Sin(2 * phase) + 0.1 * Math.Sin(3 * phase)) / 1.35 * envelope;
            BitConverter.TryWriteBytes(data.AsSpan(i * 2), (short)(v * 30000));
        }
        return new AudioStreamWav { Data = data, Format = AudioStreamWav.FormatEnum.Format16Bits, MixRate = Rate };
    }
}
