using NAudio.CoreAudioApi;
using NAudio.Wave;

namespace MicBoard.Audio;

public sealed class PreviewPlayer : IDisposable
{
    private readonly object _gate = new();
    private WasapiPlayer? _player;
    private WaveStream? _reader;
    private MMDeviceEnumerator? _enumerator;
    private MMDevice? _device;

    public bool IsPlaying
    {
        get { lock (_gate) return _player?.PlaybackState == PlaybackState.Playing; }
    }

    public void Play(string path, string? preferredDeviceId = null, double startSeconds = 0, double maxSeconds = 0)
    {
        lock (_gate)
        {
            StopCore();
            try
            {
                _enumerator = new MMDeviceEnumerator();
                _device = ResolveDevice(_enumerator, preferredDeviceId);
                if (_device is null) throw new InvalidOperationException("没有可用的试听设备。");
                _reader = AudioProbe.OpenReader(path);
                if (startSeconds > 0)
                {
                    try { _reader.CurrentTime = TimeSpan.FromSeconds(startSeconds); } catch { }
                }
                _player = new WasapiPlayerBuilder()
                    .WithDevice(_device)
                    .WithLatency(40)
                    .Build();
                _player.Init(_reader);
                _player.Volume = 0.85f;
                _player.Play();
            }
            catch (Exception ex)
            {
                Log.Error("试听失败", ex);
                StopCore();
                throw;
            }
        }
    }

    private static MMDevice? ResolveDevice(MMDeviceEnumerator enumerator, string? preferredDeviceId)
    {
        if (!string.IsNullOrWhiteSpace(preferredDeviceId))
        {
            try
            {
                var preferred = enumerator.GetDevice(preferredDeviceId);
                if (!AudioDeviceService.IsVirtualName(preferred.FriendlyName)) return preferred;
                preferred.Dispose();
            }
            catch { }
        }

        try
        {
            var console = enumerator.GetDefaultAudioEndpoint(DataFlow.Render, Role.Console);
            if (!AudioDeviceService.IsVirtualName(console.FriendlyName)) return console;
            console.Dispose();
        }
        catch { }

        try
        {
            using var devices = enumerator.EnumerateAudioEndPoints(DataFlow.Render, DeviceState.Active);
            foreach (var device in devices)
            {
                if (!AudioDeviceService.IsVirtualName(device.FriendlyName))
                {
                    return enumerator.GetDevice(device.ID);
                }
            }
        }
        catch { }
        return null;
    }

    public void Stop()
    {
        lock (_gate) StopCore();
    }

    private void StopCore()
    {
        try { _player?.Stop(); } catch { }
        try { _player?.Dispose(); } catch { }
        _player = null;
        try { _reader?.Dispose(); } catch { }
        _reader = null;
        try { _device?.Dispose(); } catch { }
        _device = null;
        try { _enumerator?.Dispose(); } catch { }
        _enumerator = null;
    }

    public void Dispose() => Stop();
}
