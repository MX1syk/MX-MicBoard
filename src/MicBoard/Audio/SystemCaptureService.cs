using System.Runtime.InteropServices;
using NAudio.CoreAudioApi;
using NAudio.Wave;
using MicBoard.Models;

namespace MicBoard.Audio;

public sealed class SystemCaptureService : IDisposable
{
    private readonly object _gate = new();
    private readonly FloatRingBuffer _ring = new(AudioFormat.SampleRate * AudioFormat.Channels * 4);
    private WasapiRecorder? _recorder;
    private MMDeviceEnumerator? _enumerator;
    private MMDevice? _device;

    public BufferedCaptureProvider Provider { get; }
    public bool IsRunning { get; private set; }
    public string Status { get; private set; } = "系统声音未开启";
    public string TargetName { get; private set; } = string.Empty;
    public float Peak { get; private set; }
    public float Rms { get; private set; }

    public event Action<string>? StatusChanged;

    public SystemCaptureService()
    {
        Provider = new BufferedCaptureProvider(_ring, prebufferMs: 30, targetMs: 100, maxMs: 300);
    }

    public async Task<bool> StartProcessAsync(ProcessOption option)
    {
        Stop();
        try
        {
            _enumerator = new MMDeviceEnumerator();
            var builder = new WasapiRecorderBuilder()
                .WithProcessLoopback((uint)option.ProcessId, ProcessLoopbackMode.IncludeTargetProcessTree)
                .WithFormat(AudioFormat.MixFormat)
                .WithBufferLength(50);
            _recorder = await builder.BuildAsync().ConfigureAwait(true);
            AttachAndStart($"程序：{option.ProcessName}");
            TargetName = option.ProcessName;
            return true;
        }
        catch (Exception ex)
        {
            Status = "按程序采集失败";
            Log.Error($"按程序采集失败: {option.ProcessName} (PID {option.ProcessId})", ex);
            StatusChanged?.Invoke(Status);
            CleanupRecorder();
            return false;
        }
    }

    public bool StartDevice(DeviceOption option)
    {
        Stop();
        try
        {
            _enumerator = new MMDeviceEnumerator();
            _device = _enumerator.GetDevice(option.Id);
            _recorder = new WasapiRecorderBuilder()
                .WithLoopbackCapture()
                .WithDevice(_device)
                .WithFormat(AudioFormat.MixFormat)
                .WithBufferLength(50)
                .WithMmcssThreadPriority("Pro Audio")
                .Build();
            AttachAndStart($"设备：{option.Name}");
            TargetName = option.Name;
            return true;
        }
        catch (Exception ex)
        {
            Status = "采集系统声音失败";
            Log.Error($"采集系统声音失败: {option.Name}", ex);
            StatusChanged?.Invoke(Status);
            CleanupRecorder();
            return false;
        }
    }

    private void AttachAndStart(string description)
    {
        if (_recorder is null) throw new InvalidOperationException("录音器未创建");
        _recorder.DataAvailable += OnDataAvailable;
        _recorder.RecordingStopped += OnRecordingStopped;
        Provider.Reset();
        _recorder.StartRecording();
        IsRunning = true;
        Status = $"正在采集 {description}";
        Log.Info($"{Status} (format={_recorder.WaveFormat})");
        StatusChanged?.Invoke(Status);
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
            Rms = MathF.Sqrt(sum / Math.Max(1, floats.Length));
        }
        catch (Exception ex)
        {
            Log.Error("处理系统声音失败", ex);
        }
    }

    private void OnRecordingStopped(object? sender, StoppedEventArgs e)
    {
        IsRunning = false;
        Status = e.Exception is null ? "系统声音已停止" : "系统声音异常停止";
        Log.Warn($"系统声音停止: {e.Exception?.Message ?? "正常停止"}");
        StatusChanged?.Invoke(Status);
    }

    public void Stop()
    {
        lock (_gate)
        {
            if (_recorder is not null)
            {
                _recorder.DataAvailable -= OnDataAvailable;
                _recorder.RecordingStopped -= OnRecordingStopped;
                try { _recorder.StopRecording(); } catch { }
                CleanupRecorder();
            }
            IsRunning = false;
            Provider.Reset();
            Status = "系统声音未开启";
            StatusChanged?.Invoke(Status);
        }
    }

    private void CleanupRecorder()
    {
        try { _recorder?.Dispose(); } catch { }
        _recorder = null;
        try { _device?.Dispose(); } catch { }
        _device = null;
        try { _enumerator?.Dispose(); } catch { }
        _enumerator = null;
    }

    private static int BytesToFloatCount(WaveFormat format, int bytes)
    {
        var bytesPerSample = format.BitsPerSample / 8;
        return bytesPerSample <= 0 ? 0 : bytes / bytesPerSample;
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

    public void Dispose()
    {
        Stop();
    }
}
