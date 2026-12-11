using System.Runtime.InteropServices;
using NAudio.CoreAudioApi;
using NAudio.Wave;

namespace MicBoard.Audio;

public sealed class MicCaptureService : IDisposable
{
    private readonly object _gate = new();
    private readonly FloatRingBuffer _ring = new(AudioFormat.SampleRate * AudioFormat.Channels * 3);
    private WasapiRecorder? _recorder;
    private MMDeviceEnumerator? _enumerator;
    private MMDevice? _device;
    private string? _deviceId;
    private bool _disposed;
    private bool _intentionalStop;
    private int _restarting;

    public BufferedCaptureProvider Provider { get; }
    public string? DeviceId => _deviceId;
    public string? DeviceName { get; private set; }
    public string Status { get; private set; } = "麦克风未启动";
    public bool IsRunning { get; private set; }
    public float Peak { get; private set; }
    public float Rms { get; private set; }

    public event Action<string>? StatusChanged;

    public MicCaptureService()
    {
        Provider = new BufferedCaptureProvider(_ring, prebufferMs: 45, targetMs: 85, maxMs: 240);
    }

    public void Start(string? deviceId)
    {
        lock (_gate)
        {
            StopCore();
            _intentionalStop = false;
            if (string.IsNullOrWhiteSpace(deviceId))
            {
                Status = "未选择麦克风";
                Provider.Reset();
                RaiseStatus();
                return;
            }

            try
            {
                _enumerator = new MMDeviceEnumerator();
                _device = _enumerator.GetDevice(deviceId);
                _deviceId = _device.ID;
                DeviceName = _device.FriendlyName;
                _recorder = new WasapiRecorderBuilder()
                    .WithDevice(_device)
                    .WithFormat(AudioFormat.MixFormat)
                    .WithBufferLength(30)
                    .WithMmcssThreadPriority("Pro Audio")
                    .Build();
                _recorder.DataAvailable += OnDataAvailable;
                _recorder.RecordingStopped += OnRecordingStopped;
                Provider.Reset();
                _recorder.StartRecording();
                IsRunning = true;
                Status = $"麦克风：{DeviceName}";
                Log.Info($"麦克风已启动: {DeviceName} ({_deviceId})");
            }
            catch (Exception ex)
            {
                IsRunning = false;
                Status = "麦克风启动失败";
                Log.Error("麦克风启动失败", ex);
            }
            RaiseStatus();
        }
    }

    public void Stop()
    {
        lock (_gate)
        {
            _intentionalStop = true;
            StopCore();
            Status = "麦克风已关闭";
        }
        RaiseStatus();
    }

    private void StopCore()
    {
        IsRunning = false;
        try { _recorder?.StopRecording(); } catch { }
        if (_recorder is not null)
        {
            _recorder.DataAvailable -= OnDataAvailable;
            _recorder.RecordingStopped -= OnRecordingStopped;
            try { _recorder.Dispose(); } catch { }
            _recorder = null;
        }
        try { _device?.Dispose(); } catch { }
        _device = null;
        try { _enumerator?.Dispose(); } catch { }
        _enumerator = null;
    }

    private void OnDataAvailable(ReadOnlySpan<byte> buffer, AudioClientBufferFlags flags, long devicePosition, long qpcPosition)
    {
        var format = _recorder?.WaveFormat;
        if (format is null || buffer.Length == 0) return;

        try
        {
            var floatCount = BytesToFloatCount(format, buffer.Length);
            if (floatCount <= 0) return;
            Span<float> floats = floatCount <= 8192 ? stackalloc float[8192] : new float[floatCount];
            floats = floats[..floatCount];
            if (!TryConvertToFloat(buffer, format, floats)) return;
            _ring.Write(floats);

            float peak = 0, sum = 0;
            foreach (var s in floats)
            {
                var a = Math.Abs(s);
                if (a > peak) peak = a;
                sum += s * s;
            }
            Peak = peak;
            Rms = MathF.Sqrt(sum / Math.Max(1, floats.Length / AudioFormat.Channels));
        }
        catch (Exception ex)
        {
            Log.Error("处理麦克风数据失败", ex);
        }
    }

    private static int BytesToFloatCount(WaveFormat format, int bytes)
    {
        var bytesPerSample = format.BitsPerSample / 8;
        if (bytesPerSample <= 0) return 0;
        return bytes / bytesPerSample;
    }

    private static bool TryConvertToFloat(ReadOnlySpan<byte> source, WaveFormat format, Span<float> destination)
    {
        if (format.Encoding == WaveFormatEncoding.IeeeFloat && format.BitsPerSample == 32)
        {
            var values = MemoryMarshal.Cast<byte, float>(source);
            if (values.Length < destination.Length) return false;
            values[..destination.Length].CopyTo(destination);
            return true;
        }

        if (format.Encoding == WaveFormatEncoding.Pcm && format.BitsPerSample == 16)
        {
            var values = MemoryMarshal.Cast<byte, short>(source);
            if (values.Length < destination.Length) return false;
            for (var i = 0; i < destination.Length; i++) destination[i] = values[i] / 32768f;
            return true;
        }

        if (format.Encoding == WaveFormatEncoding.Pcm && format.BitsPerSample == 24)
        {
            if (source.Length < destination.Length * 3) return false;
            for (var i = 0; i < destination.Length; i++)
            {
                var b = source.Slice(i * 3, 3);
                var v = b[0] | (b[1] << 8) | (b[2] << 16);
                if ((v & 0x800000) != 0) v |= unchecked((int)0xFF000000);
                destination[i] = v / 8388608f;
            }
            return true;
        }

        if (format.Encoding == WaveFormatEncoding.Pcm && format.BitsPerSample == 32)
        {
            var values = MemoryMarshal.Cast<byte, int>(source);
            if (values.Length < destination.Length) return false;
            for (var i = 0; i < destination.Length; i++) destination[i] = values[i] / 2147483648f;
            return true;
        }

        return false;
    }

    private void OnRecordingStopped(object? sender, StoppedEventArgs e)
    {
        if (_disposed || _intentionalStop) return;
        Log.Warn($"麦克风录音停止: {e.Exception?.Message ?? "设备断开或驱动停止"}");
        IsRunning = false;
        Status = e.Exception is null ? "麦克风已停止，正在重连…" : "麦克风异常，正在重连…";
        RaiseStatus();
        if (Interlocked.Exchange(ref _restarting, 1) == 1) return;
        var id = _deviceId;
        _ = Task.Run(async () =>
        {
            await Task.Delay(1500);
            Interlocked.Exchange(ref _restarting, 0);
            if (!_disposed && !_intentionalStop) Start(id);
        });
    }

    private void RaiseStatus() => StatusChanged?.Invoke(Status);

    public void Dispose()
    {
        _disposed = true;
        _intentionalStop = true;
        lock (_gate) StopCore();
    }
}
