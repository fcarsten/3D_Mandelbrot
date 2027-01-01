using System.Runtime.InteropServices;

namespace MandelbrotFlyer.Engine;

/// <summary>
/// Writes an MP4 file (H.264 and AAC) with Media Foundation, which is part of Windows and uses the encoder of the graphics card
/// if there is one. Use it from a single thread. The interfaces of Windows are called by the position of a function in their tables.
/// </summary>
public sealed unsafe class VideoFile : IDisposable
{
    private const long Second = 10_000_000; // Media Foundation counts in 100 ns
    private readonly int _audioRate;
    private readonly uint _video, _audio;
    private nint _writer;
    private long _samples;

    /// <param name="audioRate">Samples per second, 44100 or 48000. 0 for no sound.</param>
    public VideoFile(string path, int width, int height, int framesPerSecond, int bitRate, int audioRate)
    {
        _audioRate = audioRate;
        Check(MFStartup(0x20070, 0));
        nint options = 0;
        try
        {
            Check(MFCreateAttributes(out options, 1));
            Set(options, "a634a91c-822b-41b9-a494-4de4643612b0", 1); // allow the encoder of the graphics card
            Check(MFCreateSinkWriterFromURL(path, 0, options, out _writer));

            nint Video(uint format)
            {
                nint t = MediaType("73646976-0000-0010-8000-00aa00389b71", format);
                Set(t, "e2724bb8-e676-4806-b4b2-a8d6efb44ccd", 2); // progressive
                SetPair(t, "1652c33d-d6b2-4012-b834-72030849a37d", width, height);
                SetPair(t, "c459a2e8-3d2c-4e44-b132-fee5156c7bb0", framesPerSecond, 1);
                SetPair(t, "c6376a1e-8d0a-4027-be45-6d9a0ad39bb6", 1, 1); // square pixels
                Set(t, "3e23d450-2c75-4d25-a00e-b91670d12327", 1); // BT.709 colours, as made by capture.glsl
                Set(t, "dbfbe4d7-0740-4ee0-8192-850ab0e21935", 2);
                Set(t, "5fb0fce9-be5c-4935-a811-ec838f8eed93", 5);
                Set(t, "c21b8ee5-b956-4071-8daf-325edf5cab11", 2);
                return t;
            }
            nint target = Video(0x34363248); // "H264"
            Set(target, "20332624-fb0d-4d9e-bd0d-cbf6786c102e", (uint)bitRate);
            Set(target, "ad76a80b-2d5c-4e0b-b375-64e520137036", 100); // high profile
            _video = AddStream(target, Video(0x3231564e)); // "NV12"

            if (audioRate > 0)
            {
                nint Audio(uint format, uint bytesPerSecond)
                {
                    nint t = MediaType("73647561-0000-0010-8000-00aa00389b71", format);
                    Set(t, "37e48bf5-645e-4c5b-89de-ada9e29b696a", 2);
                    Set(t, "5faeeae7-0290-4c31-9e8a-c534f68d9dba", (uint)audioRate);
                    Set(t, "f2deb57f-40fa-4764-aa33-ed4f2d1ff669", 16);
                    Set(t, "1aab75c8-cfef-451c-ab95-ac034b8e1731", bytesPerSecond);
                    if (format == 1) Set(t, "322de230-9eeb-43bd-ab7a-ff412251541d", 4);
                    return t;
                }
                _audio = AddStream(Audio(0x1610, 20000), Audio(1, (uint)audioRate * 4)); // AAC from PCM
            }
            Check(((delegate* unmanaged<nint, int>)Function(_writer, 5))(_writer)); // BeginWriting
        }
        catch
        {
            Dispose();
            throw;
        }
        finally
        {
            Release(options);
        }
    }

    /// <param name="nv12">The picture as made by capture.glsl.</param>
    /// <param name="time">Seconds since the start.</param>
    public void AddFrame(ReadOnlySpan<byte> nv12, double time, double duration) => Write(_video, nv12, (long)(time * Second), (long)(duration * Second));

    /// <summary>Seconds of sound so far.</summary>
    public double AudioSeconds => _audioRate == 0 ? double.PositiveInfinity : (double)_samples / _audioRate;

    /// <param name="stereo">Left and right in turn.</param>
    public void AddSound(ReadOnlySpan<short> stereo)
    {
        if (stereo.Length == 0 || _audioRate == 0) return;
        long start = _samples * Second / _audioRate;
        _samples += stereo.Length / 2;
        Write(_audio, MemoryMarshal.AsBytes(stereo), start, _samples * Second / _audioRate - start);
    }

    /// <summary>Completes the file. Without this it cannot be played.</summary>
    public void Finish() => Check(((delegate* unmanaged<nint, int>)Function(_writer, 11))(_writer));

    public void Dispose()
    {
        Release(_writer);
        _writer = 0;
        MFShutdown();
    }

    private void Write(uint stream, ReadOnlySpan<byte> data, long start, long duration)
    {
        nint buffer = 0, sample = 0;
        try
        {
            Check(MFCreateMemoryBuffer((uint)data.Length, out buffer));
            byte* memory;
            Check(((delegate* unmanaged<nint, byte**, uint*, uint*, int>)Function(buffer, 3))(buffer, &memory, null, null)); // Lock
            data.CopyTo(new Span<byte>(memory, data.Length));
            Check(((delegate* unmanaged<nint, int>)Function(buffer, 4))(buffer)); // Unlock
            Check(((delegate* unmanaged<nint, uint, int>)Function(buffer, 6))(buffer, (uint)data.Length)); // SetCurrentLength
            Check(MFCreateSample(out sample));
            Check(((delegate* unmanaged<nint, nint, int>)Function(sample, 42))(sample, buffer)); // AddBuffer
            Check(((delegate* unmanaged<nint, long, int>)Function(sample, 36))(sample, start)); // SetSampleTime
            Check(((delegate* unmanaged<nint, long, int>)Function(sample, 38))(sample, duration)); // SetSampleDuration
            Check(((delegate* unmanaged<nint, uint, nint, int>)Function(_writer, 6))(_writer, stream, sample)); // WriteSample
        }
        finally
        {
            Release(sample);
            Release(buffer);
        }
    }

    /// <summary>Adds a stream with the format in the file and that of the data handed in, and releases both.</summary>
    private uint AddStream(nint target, nint input)
    {
        try
        {
            uint index;
            Check(((delegate* unmanaged<nint, nint, uint*, int>)Function(_writer, 3))(_writer, target, &index));
            Check(((delegate* unmanaged<nint, uint, nint, nint, int>)Function(_writer, 4))(_writer, index, input, 0)); // SetInputMediaType
            return index;
        }
        finally
        {
            Release(target);
            Release(input);
        }
    }

    private static nint MediaType(string major, uint format)
    {
        Check(MFCreateMediaType(out nint t));
        Set(t, "48eba18e-f8c9-4687-bf11-0a74c9f96a8f", new Guid(major));
        Set(t, "f7e34c9a-42e8-4714-b74b-cb29d72c35e5", new Guid(format, 0, 0x10, 0x80, 0, 0, 0xaa, 0, 0x38, 0x9b, 0x71));
        return t;
    }

    private static void Set(nint attributes, string key, uint value)
    {
        var id = new Guid(key);
        Check(((delegate* unmanaged<nint, Guid*, uint, int>)Function(attributes, 21))(attributes, &id, value));
    }

    private static void SetPair(nint attributes, string key, int high, int low)
    {
        var id = new Guid(key);
        Check(((delegate* unmanaged<nint, Guid*, ulong, int>)Function(attributes, 22))(attributes, &id, (ulong)(uint)high << 32 | (uint)low));
    }

    private static void Set(nint attributes, string key, Guid value)
    {
        var id = new Guid(key);
        Check(((delegate* unmanaged<nint, Guid*, Guid*, int>)Function(attributes, 24))(attributes, &id, &value));
    }

    private static void* Function(nint instance, int index) => (*(void***)instance)[index];

    private static void Release(nint instance)
    {
        if (instance != 0) Marshal.Release(instance);
    }

    private static void Check(int result) => Marshal.ThrowExceptionForHR(result);

    [DllImport("mfplat.dll")] private static extern int MFStartup(uint version, uint flags);
    [DllImport("mfplat.dll")] private static extern int MFShutdown();
    [DllImport("mfplat.dll")] private static extern int MFCreateAttributes(out nint attributes, uint size);
    [DllImport("mfplat.dll")] private static extern int MFCreateMediaType(out nint type);
    [DllImport("mfplat.dll")] private static extern int MFCreateSample(out nint sample);
    [DllImport("mfplat.dll")] private static extern int MFCreateMemoryBuffer(uint length, out nint buffer);
    [DllImport("mfreadwrite.dll", CharSet = CharSet.Unicode)]
    private static extern int MFCreateSinkWriterFromURL(string url, nint stream, nint attributes, out nint writer);
}
