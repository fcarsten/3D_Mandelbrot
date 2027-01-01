using System.Collections.Concurrent;
using System.Runtime.InteropServices;
using Godot;

namespace MandelbrotFlyer.Engine;

/// <summary>
/// Pictures (PNG) and videos (MP4) of what is on the screen. Its own messages are never part of them. The picture is converted on
/// the graphics card, fetched without waiting for it, and encoded on another thread, so that flying stays smooth.
/// </summary>
public partial class Capture : Node
{
    private const int FramesPerSecond = 60, MaxHeight = 1440, MaxWaiting = 40; // the encoder takes a moment to start
    private const double Notice = 1.2; // seconds the message at the start is shown before the recording begins
    private const float HoldSeconds = 0.8f;

    private sealed class Recording(string path, Vector2I source, Vector2I size)
    {
        public readonly string Path = path;
        public readonly Vector2I Source = source, Size = size;
        public readonly BlockingCollection<(byte[]? Picture, short[]? Sound, double Time)> Queue = [];
        public Task<string?> Encoder = null!; // result: what went wrong
        public double Time = double.NaN, Next;
        public int Underway, Taken, Lost;
        public bool Ending;
    }

    private readonly Label _message = new() { MouseFilter = Control.MouseFilterEnum.Ignore };
    private double _messageTime, _untilVideo = -1, _held = -1;
    private int _untilPicture = -1;
    private Recording? _recording;
    private AudioEffectCapture? _sound;
    private Rid _shader, _pipeline, _sampler, _buffer, _set;

    public SaveFolder Pictures { get; } = new(OS.SystemDir.Pictures, "pictures");
    public SaveFolder Videos { get; } = new(OS.SystemDir.Movies, "videos");

    /// <summary>Open while the player picks a folder.</summary>
    public FileDialog? Dialog { get; private set; }

    /// <summary>For tests: a dialog within the window, which a test can answer.</summary>
    public bool OwnDialog { get; set; }

    public bool Busy => _recording != null || _untilVideo >= 0;

    /// <summary>For tests: file saved last, and pictures in the video or lost.</summary>
    public (string Path, int Taken, int Lost) Last { get; private set; } = ("", 0, 0);

    public override void _Ready()
    {
        var layer = new CanvasLayer { Layer = 10 };
        AddChild(layer);
        layer.AddChild(_message);
        _message.AddThemeFontSizeOverride("font_size", 18);
        _message.AddThemeColorOverride("font_shadow_color", new Color(0, 0, 0, 0.75f));
        _message.AddThemeConstantOverride("shadow_outline_size", 4);
        _message.HorizontalAlignment = HorizontalAlignment.Center;
        _message.SetAnchorsAndOffsetsPreset(Control.LayoutPreset.CenterTop, Control.LayoutPresetMode.Minsize, 120);
        _message.GrowHorizontal = Control.GrowDirection.Both;
    }

    public override void _ExitTree()
    {
        if (_recording is { } r)
        {
            // Pictures that arrive when .NET has ended would crash the program. Reading waits for the graphics card, and delivers them.
            if (r.Underway > 0) RenderingServer.GetRenderingDevice().BufferGetData(_buffer, 0, 4);
            if (r.Underway > 0) GD.PushError($"{r.Underway} pictures of the video are still underway");
            r.Queue.CompleteAdding();
            r.Encoder.Wait(5000);
        }
        CleanUp();
        if (!_shader.IsValid) return;
        var rd = RenderingServer.GetRenderingDevice();
        rd.FreeRid(_sampler);
        rd.FreeRid(_shader);
    }

    /// <summary>Keeps track of the button of a gamepad: pressed shortly for a picture, longer for a video.</summary>
    public void Button(bool down)
    {
        if (down) _held = 0;
        else if (_held >= 0)
        {
            _held = -1;
            TakePicture();
        }
    }

    public void TakePicture() => _untilPicture = 3; // frames in which the message can vanish

    public void ToggleVideo()
    {
        if (_untilVideo >= 0) _untilVideo = -1;
        else if (_recording is { } r) r.Ending = true;
        else
        {
            _untilVideo = Notice;
            Say("Recording starts. F11 (or hold R3) ends it", Notice - 0.2);
        }
    }

    private void Say(string text, double seconds) => (_message.Text, _messageTime) = (text, seconds);

    /// <summary>Does something with a new file, in a folder that the player has to pick if no other works.</summary>
    private void WithFile(SaveFolder where, string ending, Action<string> use)
    {
        if (where.Find() is { } folder) use(NewFile(folder, ending));
        else if (Dialog == null)
        {
            Say("No folder works for saving. Please choose one", 6);
            Dialog = new FileDialog
            {
                FileMode = FileDialog.FileModeEnum.OpenDir, Access = FileDialog.AccessEnum.Filesystem, UseNativeDialog = !OwnDialog,
                Title = "Folder for " + (ending == ".png" ? "pictures" : "videos"), Size = new Vector2I(800, 500),
            };
            Dialog.DirSelected += chosen => Closed(() =>
            {
                if (where.Choose(chosen)) use(NewFile(chosen, ending));
                else Say($"Nothing can be saved in {chosen}", 6);
            });
            Dialog.Canceled += () => Closed(() => Say("Nothing was saved", 3));
            AddChild(Dialog);
            Dialog.PopupCentered();
        }
    }

    private void Closed(Action then)
    {
        Dialog?.QueueFree();
        Dialog = null;
        Try(then);
    }

    /// <summary>Windows may protect the usual folder; the player should know where to look.</summary>
    private static string Where(SaveFolder folder, string path) => path + (folder.Elsewhere ? "\n(Windows does not let this program write to the usual folder)" : "");

    private static string NewFile(string folder, string ending)
    {
        string name = Path.Combine(folder, $"{DateTime.Now:yyyy-MM-dd HH.mm.ss}"), path = name + ending;
        for (int i = 2; File.Exists(path); i++) path = $"{name} ({i}){ending}";
        return path;
    }

    public override void _Process(double delta)
    {
        if (_held >= 0 && (_held += delta) > HoldSeconds)
        {
            _held = -1;
            ToggleVideo();
        }
        if (_messageTime > 0 && (_messageTime -= delta) <= 0) _message.Text = "";
        _message.Visible = _untilPicture < 0 && _recording is null or { Ending: true };
        Try(() =>
        {
            if (_untilPicture >= 0 && --_untilPicture < 0) SavePicture();
            if (_untilVideo >= 0 && (_untilVideo -= delta) < 0) WithFile(Videos, ".mp4", Start);
            if (_recording != null) Record(delta);
        });
    }

    private void Try(Action action)
    {
        try
        {
            action();
        }
        catch (Exception e)
        {
            GD.PushWarning(e.ToString());
            Say($"This did not work: {e.Message}", 6);
            _recording?.Queue.CompleteAdding();
            CleanUp();
        }
    }

    private void SavePicture()
    {
        var image = GetViewport().GetTexture().GetImage(); // before a dialog may cover the view
        WithFile(Pictures, ".png", path => Task.Run(() =>
        {
            var error = image.SavePng(path);
            Callable.From(() =>
            {
                if (error == Error.Ok) Last = (path, 0, 0);
                Say(error == Error.Ok ? $"Picture saved: {Where(Pictures, path)}" : $"The picture could not be saved: {error}", 4);
            }).CallDeferred();
        }));
    }

    private void Start(string path)
    {
        var source = (Vector2I)GetViewport().GetTexture().GetSize();
        double scale = Math.Min(1, (double)MaxHeight / source.Y);
        var size = new Vector2I((int)(source.X * scale) / 4 * 4, (int)(source.Y * scale) / 2 * 2);
        int rate = (int)AudioServer.GetMixRate();
        if (rate is not (44100 or 48000)) rate = 0; // the encoder takes no others
        Prepare(source, size, scale < 1);

        var r = new Recording(path, source, size);
        r.Encoder = Task.Factory.StartNew(() => Encode(r, rate), TaskCreationOptions.LongRunning);
        if (rate > 0)
        {
            _sound = new AudioEffectCapture { BufferLength = 0.5f };
            AudioServer.AddBusEffect(0, _sound);
        }
        _recording = r;
        GetWindow().Title = "Mandelbrot Flyer - recording";
    }

    private void Prepare(Vector2I source, Vector2I size, bool scaled)
    {
        var rd = RenderingServer.GetRenderingDevice();
        if (!_shader.IsValid)
        {
            var spirv = GD.Load<RDShaderFile>("res://shaders/capture.glsl").GetSpirV();
            if (spirv.CompileErrorCompute != "") throw new InvalidOperationException(spirv.CompileErrorCompute);
            _shader = rd.ShaderCreateFromSpirV(spirv, "capture");
            _pipeline = rd.ComputePipelineCreate(_shader);
            const RenderingDevice.SamplerFilter linear = RenderingDevice.SamplerFilter.Linear;
            _sampler = rd.SamplerCreate(new RDSamplerState { MinFilter = linear, MagFilter = linear });
        }
        _buffer = rd.StorageBufferCreate((uint)(size.X * size.Y * 3 / 2));
        var picture = new RDUniform { UniformType = RenderingDevice.UniformType.SamplerWithTexture, Binding = 0 };
        picture.AddId(_sampler);
        picture.AddId(RenderingServer.TextureGetRdTexture(GetViewport().GetTexture().GetRid()));
        var target = new RDUniform { UniformType = RenderingDevice.UniformType.StorageBuffer, Binding = 1 };
        target.AddId(_buffer);
        _set = rd.UniformSetCreate([picture, target], _shader, 0);
        var pixel = Vector2.One / (scaled ? size : source); // without scaling, up to three pixels are cut off
        _push = MemoryMarshal.AsBytes<int>([size.X, size.Y, BitConverter.SingleToInt32Bits(pixel.X), BitConverter.SingleToInt32Bits(pixel.Y)]).ToArray();
    }

    private byte[] _push = [];

    private void Record(double delta)
    {
        var r = _recording!;
        if (r.Encoder.IsCompleted)
        {
            string? problem = r.Encoder.Result;
            Last = (problem == null ? r.Path : "", r.Taken, r.Lost);
            Say(problem == null ? $"Video saved: {Where(Videos, r.Path)}" : $"The video could not be saved: {problem}", 6);
            CleanUp();
            return;
        }
        if (r.Ending)
        {
            if (r.Underway == 0 && !r.Queue.IsAddingCompleted) r.Queue.CompleteAdding();
            return;
        }
        if ((Vector2I)GetViewport().GetTexture().GetSize() != r.Source)
        {
            r.Ending = true; // the size within a file cannot change
            return;
        }
        double time = r.Time = double.IsNaN(r.Time) ? 0 : r.Time + delta; // the first frame includes the preparations
        if (_sound != null && _sound.GetFramesAvailable() is > 0 and var count)
        {
            var heard = _sound.GetBuffer(count);
            var sound = new short[heard.Length * 2];
            for (int i = 0; i < heard.Length; i++)
                (sound[2 * i], sound[2 * i + 1]) = ((short)(Math.Clamp(heard[i].X, -1, 1) * 32767), (short)(Math.Clamp(heard[i].Y, -1, 1) * 32767));
            r.Queue.Add((null, sound, time));
        }
        if (time < r.Next) return;
        r.Next = Math.Max(r.Next + 1.0 / FramesPerSecond, time);
        if (r.Queue.Count + r.Underway >= MaxWaiting)
        {
            r.Lost++;
            return;
        }
        r.Underway++;
        r.Taken++;
        var rd = RenderingServer.GetRenderingDevice();
        long list = rd.ComputeListBegin();
        rd.ComputeListBindComputePipeline(list, _pipeline);
        rd.ComputeListBindUniformSet(list, _set, 0);
        rd.ComputeListSetPushConstant(list, _push, (uint)_push.Length);
        rd.ComputeListDispatch(list, (uint)(r.Size.X / 4 + 7) / 8, (uint)(r.Size.Y / 2 + 7) / 8, 1);
        rd.ComputeListEnd();
        rd.BufferGetDataAsync(_buffer, Callable.From((byte[] data) =>
        {
            r.Underway--;
            if (!r.Queue.IsAddingCompleted) r.Queue.Add((data, null, time));
        }));
    }

    /// <summary>Runs on a thread of its own.</summary>
    /// <returns>What went wrong, or null.</returns>
    private static string? Encode(Recording r, int audioRate)
    {
        try
        {
            // Foliage and water need many bits.
            int bitRate = (int)Math.Min(0.15 * r.Size.X * r.Size.Y * FramesPerSecond, 60e6);
            using var file = new VideoFile(r.Path, r.Size.X, r.Size.Y, FramesPerSecond, bitRate, audioRate);
            foreach (var (picture, sound, time) in r.Queue.GetConsumingEnumerable())
            {
                // While nothing sounds, there may be no data at all.
                double silent = time - file.AudioSeconds - (sound?.Length ?? 0) / 2.0 / Math.Max(audioRate, 1);
                if (silent > 0.1) file.AddSound(new short[(int)(silent * audioRate) * 2]);
                if (sound != null) file.AddSound(sound);
                if (picture != null) file.AddFrame(picture, time, 1.0 / FramesPerSecond);
            }
            file.Finish();
            return null;
        }
        catch (Exception e)
        {
            return e.Message;
        }
    }

    private void CleanUp()
    {
        if (_sound != null)
        {
            for (int i = AudioServer.GetBusEffectCount(0) - 1; i >= 0; i--)
                if (AudioServer.GetBusEffect(0, i) == _sound) AudioServer.RemoveBusEffect(0, i);
            _sound = null;
        }
        if (_buffer.IsValid)
        {
            RenderingServer.GetRenderingDevice().FreeRid(_buffer); // and the set with it
            _buffer = default;
        }
        if (_recording != null) GetWindow().Title = "Mandelbrot Flyer";
        _recording = null;
    }
}
