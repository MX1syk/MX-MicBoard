using System.Diagnostics;
using System.IO;
using System.Runtime.InteropServices;
using NAudio.CoreAudioApi;
using NAudio.Wave;
using MicBoard.Models;

namespace MicBoard.Audio;

public sealed record CableTestResult(bool Success, string Message, float Rms);

public sealed class VirtualCableService
{
    public VirtualCableStatus Detect() => new AudioDeviceService().DetectVirtualCable();

    public void LaunchInstaller(string? installerPath)
    {
        if (string.IsNullOrWhiteSpace(installerPath) || !File.Exists(installerPath))
            throw new FileNotFoundException("没有找到 VB-CABLE 安装包。", installerPath);
        var psi = new ProcessStartInfo(installerPath)
        {
            UseShellExecute = true,
            Verb = "runas",
            WorkingDirectory = Path.GetDirectoryName(installerPath) ?? AppContext.BaseDirectory
        };
        Process.Start(psi);
    }

    public void OpenWindowsSoundSettings()
    {
        try
        {
            Process.Start(new ProcessStartInfo("ms-settings:sound") { UseShellExecute = true });
        }
        catch (Exception ex)
        {
            Log.Warn($"打开声音设置失败: {ex.Message}");
        }
    }

    public async Task<CableTestResult> TestAsync(VirtualCableStatus status)
    {
        if (!status.IsReady || string.IsNullOrWhiteSpace(status.RenderDeviceId) || string.IsNullOrWhiteSpace(status.CaptureDeviceId))
            return new CableTestResult(false, "虚拟声卡尚未就绪，请先安装并重启。", 0);

        try
        {
            return await Task.Run(() => RunTest(status.RenderDeviceId!, status.CaptureDeviceId!));
        }
        catch (Exception ex)
        {
            Log.Error("虚拟声卡回环测试失败", ex);
            return new CableTestResult(false, $"测试失败：{ex.Message}", 0);
        }
    }

    private static CableTestResult RunTest(string renderId, string captureId)
    {
        using var enumerator = new MMDeviceEnumerator();
        using var render = enumerator.GetDevice(renderId);
        using var capture = enumerator.GetDevice(captureId);

        var tone = new ToneSampleProvider(TimeSpan.FromSeconds(1.1), 440, 0.16f);
        var player = new WasapiPlayerBuilder()
            .WithDevice(render)
            .WithLatency(20)
            .WithMmcssThreadPriority("Pro Audio")
            .Build();
        var recorder = new WasapiRecorderBuilder()
            .WithDevice(capture)
            .WithFormat(AudioFormat.MixFormat)
            .WithBufferLength(30)
            .Build();

        var collected = new List<float>(AudioFormat.SampleRate * 2);
        recorder.DataAvailable += (buffer, _, _, _) =>
        {
            var count = buffer.Length / 4;
            if (count <= 0) return;
            var values = MemoryMarshal.Cast<byte, float>(buffer);
            lock (collected) collected.AddRange(values.ToArray());
        };

        try
        {
            recorder.StartRecording();
            player.Init(tone.ToWaveProvider());
            player.Play();
            Thread.Sleep(1300);
            player.Stop();
            recorder.StopRecording();
        }
        finally
        {
            try { player.Dispose(); } catch { }
            try { recorder.Dispose(); } catch { }
        }

        float[] samples;
        lock (collected) samples = collected.ToArray();
        if (samples.Length == 0)
            return new CableTestResult(false, "没有从 CABLE Output 收到音频，请检查设备是否被独占或安装是否正确。", 0);

        double sum = 0;
        float peak = 0;
        foreach (var s in samples)
        {
            sum += s * s;
            peak = Math.Max(peak, Math.Abs(s));
        }
        var rms = (float)Math.Sqrt(sum / samples.Length);
        var ok = rms > 0.004f || peak > 0.02f;
        return ok
            ? new CableTestResult(true, $"回环成功：RMS {rms:0.0000}，峰值 {peak:0.000}", rms)
            : new CableTestResult(false, $"收到音频但电平太低（RMS {rms:0.0000}），请检查 CABLE 设备音量。", rms);
    }

    private sealed class ToneSampleProvider : ISampleProvider
    {
        private readonly int _totalSamples; // frames
        private readonly double _freq;
        private readonly float _amp;
        private int _position;
        private double _phase;

        public ToneSampleProvider(TimeSpan duration, double frequency, float amplitude)
        {
            _totalSamples = (int)(duration.TotalSeconds * AudioFormat.SampleRate);
            _freq = frequency;
            _amp = amplitude;
        }

        public WaveFormat WaveFormat => AudioFormat.MixFormat;

        public int Read(Span<float> buffer)
        {
            if (_position >= _totalSamples) return 0;
            var frames = Math.Min(buffer.Length / AudioFormat.Channels, _totalSamples - _position);
            for (var f = 0; f < frames; f++)
            {
                var absolute = _position + f;
                var env = 1.0;
                var fade = AudioFormat.SampleRate / 100; // 10ms
                if (absolute < fade) env = absolute / (double)fade;
                else if (absolute > _totalSamples - fade) env = Math.Max(0, (_totalSamples - absolute) / (double)fade);
                var value = (float)(Math.Sin(_phase) * _amp * env);
                buffer[f * 2] = value;
                buffer[f * 2 + 1] = value;
                _phase += 2 * Math.PI * _freq / AudioFormat.SampleRate;
                if (_phase > Math.PI * 2) _phase -= Math.PI * 2;
            }
            _position += frames;
            return frames * AudioFormat.Channels;
        }
    }
}
