using NAudio.CoreAudioApi;
using NAudio.Wave;
using MicBoard.Models;

namespace MicBoard.Audio;

public sealed class AudioEngine : IDisposable
{
    private readonly AppConfig _config;
    private WasapiPlayer? _player;
    private MMDeviceEnumerator? _outputEnumerator;
    private MMDevice? _outputDevice;
    private WasapiPlayer? _monitorPlayer;
    private MMDeviceEnumerator? _monitorEnumerator;
    private MMDevice? _monitorDevice;
    private readonly FloatRingBuffer _monitorRing = new(AudioFormat.SampleRate * AudioFormat.Channels * 3);
    private readonly BufferedCaptureProvider _monitorProvider;
    private bool _disposed;

    public AudioDeviceService Devices { get; } = new();
    public MicCaptureService Mic { get; }
    public SystemCaptureService System { get; }
    public MasterMixer Mixer { get; }
    public BgmChannel Bgm { get; } = new();
    public SoundPlaybackService Sounds { get; }
    public bool IsMonitoring => _monitorPlayer?.PlaybackState == PlaybackState.Playing;
    public string MonitorDeviceName { get; private set; } = "未选择";

    public bool IsRunning => _player?.PlaybackState == PlaybackState.Playing;
    public bool OutputIsVirtual { get; private set; }
    public string OutputDeviceName { get; private set; } = "未选择";
    public string? OutputDeviceId => _outputDevice?.ID;
    public int OutputLatencyMs => _player?.LatencyMilliseconds ?? 0;
    public bool LowLatencyActive => _player?.LowLatencyActive ?? false;
    public string? LastError { get; private set; }

    public event Action<string>? StatusChanged;
    public event Action<string>? Error;

    public AudioEngine(AppConfig config)
    {
        _config = config;
        Mic = new MicCaptureService();
        System = new SystemCaptureService();
        _monitorProvider = new BufferedCaptureProvider(_monitorRing, prebufferMs: 35, targetMs: 80, maxMs: 260);
        Mixer = new MasterMixer(Mic.Provider)
        {
            Bgm = Bgm,
            System = System.Provider,
            MonitorBuffer = _monitorRing,
            MonitorEnabled = config.MonitorEnabled,
            MonitorGain = config.MonitorVolume,
            MasterVolume = config.MasterVolume,
            MicGain = config.MicGain,
            MicMuted = config.MicMuted,
            DuckingEnabled = config.DuckingEnabled,
            DuckingLevel = config.DuckingLevel,
            SystemEnabled = false
        };
        Sounds = new SoundPlaybackService(Mixer, config);

        Mic.StatusChanged += s => StatusChanged?.Invoke(s);
        System.StatusChanged += s => StatusChanged?.Invoke(s);
        Bgm.Error += message => Error?.Invoke($"BGM：{message}");
        Sounds.Error += message => Error?.Invoke(message);
    }

    public void Start()
    {
        try
        {
            ApplyVolumes();
            StartOutput();
            StartMic();
            StartMonitor();
            StatusChanged?.Invoke("音频引擎已启动");
        }
        catch (Exception ex)
        {
            LastError = ex.Message;
            Log.Error("音频引擎启动失败", ex);
            Error?.Invoke($"音频引擎启动失败：{ex.Message}");
        }
    }

    private void StartOutput()
    {
        StopOutput();
        try
        {
            _outputEnumerator = new MMDeviceEnumerator();
            MMDevice? device = null;

            if (!string.IsNullOrWhiteSpace(_config.OutputDeviceId))
            {
                try { device = _outputEnumerator.GetDevice(_config.OutputDeviceId); } catch { }
            }

            device ??= TryGetVirtualCableRender(_outputEnumerator);

            if (device is null)
            {
                try
                {
                    device = _outputEnumerator.GetDefaultAudioEndpoint(DataFlow.Render, Role.Multimedia);
                }
                catch (Exception ex)
                {
                    throw new InvalidOperationException("没有可用的播放设备，请检查系统声音设置。", ex);
                }
            }

            _outputDevice = device;
            OutputDeviceName = device.FriendlyName;
            OutputIsVirtual = AudioDeviceService.IsVirtualName(device.FriendlyName);
            Mixer.SuppressMic = !OutputIsVirtual;
            if (string.IsNullOrWhiteSpace(_config.OutputDeviceId))
                _config.OutputDeviceId = device.ID;

            _player = new WasapiPlayerBuilder()
                .WithDevice(device)
                .WithLatency(Math.Clamp(_config.OutputLatencyMs, 10, 200))
                .WithMmcssThreadPriority("Pro Audio")
                .WithCategory(AudioStreamCategory.Media)
                .Build();
            _player.PlaybackStopped += OnPlaybackStopped;
            _player.Init(Mixer.ToWaveProvider());
            _player.Volume = 1f;
            _player.IsMuted = false;
            _player.Play();
            Log.Info($"输出设备已启动: {OutputDeviceName} ({device.ID})，延迟 {_player.LatencyMilliseconds}ms");
            StatusChanged?.Invoke($"输出：{OutputDeviceName}");
        }
        catch (Exception ex)
        {
            LastError = ex.Message;
            Log.Error("启动输出设备失败", ex);
            Error?.Invoke($"无法打开输出设备：{ex.Message}");
        }
    }

    private static MMDevice? TryGetVirtualCableRender(MMDeviceEnumerator enumerator)
    {
        try
        {
            using var devices = enumerator.EnumerateAudioEndPoints(DataFlow.Render, DeviceState.Active);
            foreach (var device in devices)
            {
                if (device.FriendlyName.Contains("CABLE Input", StringComparison.OrdinalIgnoreCase))
                    return device;
            }
        }
        catch { }
        return null;
    }

    private void StartMic()
    {
        try
        {
            var micId = _config.MicDeviceId;
            if (string.IsNullOrWhiteSpace(micId))
            {
                var devices = Devices.GetCaptureDevices();
                var chosen = devices.FirstOrDefault(d => d.IsDefault && !AudioDeviceService.IsVirtualName(d.Name))
                             ?? devices.FirstOrDefault(d => !AudioDeviceService.IsVirtualName(d.Name))
                             ?? devices.FirstOrDefault(d => d.IsDefault)
                             ?? devices.FirstOrDefault();
                micId = chosen?.Id;
                _config.MicDeviceId = micId;
            }
            Mic.Start(micId);
        }
        catch (Exception ex)
        {
            Log.Error("启动麦克风失败", ex);
            Error?.Invoke($"无法打开麦克风：{ex.Message}");
        }
    }

    public void RestartOutput()
    {
        StartOutput();
        StartMonitor();
        StatusChanged?.Invoke($"输出已切换：{OutputDeviceName}");
    }

    public void SetMicDevice(string? deviceId)
    {
        _config.MicDeviceId = deviceId;
        Mic.Start(deviceId);
    }

    public async Task<bool> StartSystemProcessAsync(ProcessOption process)
    {
        var ok = await System.StartProcessAsync(process).ConfigureAwait(true);
        if (ok)
        {
            Mixer.SystemEnabled = true;
            _config.SystemCaptureMode = "process";
            _config.SystemCaptureProcessName = process.ProcessName;
            _config.SystemCaptureDeviceId = null;
            System.Provider.Gain = _config.SystemVolume;
            StatusChanged?.Invoke($"系统声音：{process.ProcessName}");
        }
        else
        {
            Mixer.SystemEnabled = false;
            Error?.Invoke("按程序采集失败，请确认该程序正在播放声音，或改用整个输出设备。");
        }
        return ok;
    }

    public bool StartSystemDevice(DeviceOption device)
    {
        var ok = System.StartDevice(device);
        if (ok)
        {
            Mixer.SystemEnabled = true;
            _config.SystemCaptureMode = "device";
            _config.SystemCaptureDeviceId = device.Id;
            _config.SystemCaptureProcessName = null;
            System.Provider.Gain = _config.SystemVolume;
            StatusChanged?.Invoke($"系统声音：{device.Name}");
        }
        else
        {
            Mixer.SystemEnabled = false;
            Error?.Invoke("采集系统声音失败，请检查设备是否可用。");
        }
        return ok;
    }

    public void StopSystem()
    {
        Mixer.SystemEnabled = false;
        System.Stop();
        _config.SystemCaptureMode = "off";
        StatusChanged?.Invoke("系统声音已关闭");
    }

    public void ApplyVolumes()
    {
        Mixer.MasterVolume = _config.MasterVolume;
        Mixer.MicGain = _config.MicGain;
        Mixer.MicMuted = _config.MicMuted;
        Mixer.DuckingEnabled = _config.DuckingEnabled;
        Mixer.DuckingLevel = _config.DuckingLevel;
        Mixer.MonitorGain = _config.MonitorVolume;
        System.Provider.Gain = _config.SystemVolume;
        Bgm.Volume = _config.BgmVolume;
    }

    public void SetMonitorEnabled(bool enabled)
    {
        _config.MonitorEnabled = enabled;
        if (enabled) StartMonitor();
        else StopMonitor();
        Log.Info(enabled ? "本地监听已开启" : "本地监听已关闭");
    }

    public void SetMonitorDevice(string? deviceId)
    {
        _config.MonitorDeviceId = deviceId;
        if (_config.MonitorEnabled) StartMonitor();
    }

    public void StartMonitor()
    {
        StopMonitor();
        if (!_config.MonitorEnabled || !OutputIsVirtual || _outputDevice is null)
            return;

        try
        {
            _monitorEnumerator = new MMDeviceEnumerator();
            _monitorDevice = ResolveMonitorDevice(_monitorEnumerator);
            if (_monitorDevice is null)
            {
                Log.Warn("没有找到本地监听设备（耳机 / 扬声器）");
                return;
            }
            MonitorDeviceName = _monitorDevice.FriendlyName;
            _monitorRing.Clear();
            _monitorProvider.Reset();
            _monitorPlayer = new WasapiPlayerBuilder()
                .WithDevice(_monitorDevice)
                .WithLatency(40)
                .Build();
            _monitorPlayer.Init(_monitorProvider.ToWaveProvider());
            _monitorPlayer.Volume = 1f;
            _monitorPlayer.IsMuted = false;
            Mixer.MonitorEnabled = true;
            _monitorPlayer.Play();
            Log.Info($"本地监听已启动: {MonitorDeviceName}");
            _ = Task.Run(async () =>
            {
                await Task.Delay(1200);
                try
                {
                    Log.Info($"本地监听状态: player={_monitorPlayer?.PlaybackState}, ring={_monitorRing.Available}, volume={_monitorPlayer?.Volume:0.00}, muted={_monitorPlayer?.IsMuted}");
                }
                catch { }
            });
        }
        catch (Exception ex)
        {
            Log.Error("启动本地监听失败", ex);
            StopMonitor();
            Error?.Invoke($"本地监听启动失败：{ex.Message}");
        }
    }

    private MMDevice? ResolveMonitorDevice(MMDeviceEnumerator enumerator)
    {
        if (!string.IsNullOrWhiteSpace(_config.MonitorDeviceId))
        {
            try
            {
                var preferred = enumerator.GetDevice(_config.MonitorDeviceId);
                if (!AudioDeviceService.IsVirtualName(preferred.FriendlyName)) return preferred;
                preferred.Dispose();
            }
            catch { }
        }

        foreach (var role in new[] { Role.Console, Role.Multimedia })
        {
            try
            {
                var device = enumerator.GetDefaultAudioEndpoint(DataFlow.Render, role);
                if (!AudioDeviceService.IsVirtualName(device.FriendlyName)) return device;
                device.Dispose();
            }
            catch { }
        }

        try
        {
            using var devices = enumerator.EnumerateAudioEndPoints(DataFlow.Render, DeviceState.Active);
            foreach (var device in devices)
            {
                if (!AudioDeviceService.IsVirtualName(device.FriendlyName))
                    return enumerator.GetDevice(device.ID);
            }
        }
        catch { }
        return null;
    }

    public void StopMonitor()
    {
        Mixer.MonitorEnabled = false;
        _monitorRing.Clear();
        if (_monitorPlayer is not null)
        {
            try { _monitorPlayer.Stop(); } catch { }
            try { _monitorPlayer.Dispose(); } catch { }
            _monitorPlayer = null;
        }
        try { _monitorDevice?.Dispose(); } catch { }
        _monitorDevice = null;
        try { _monitorEnumerator?.Dispose(); } catch { }
        _monitorEnumerator = null;
        MonitorDeviceName = "未选择";
    }

    private void OnPlaybackStopped(object? sender, StoppedEventArgs e)
    {
        if (_disposed) return;
        if (e.Exception is not null)
        {
            Log.Error("输出设备异常停止", e.Exception);
            Error?.Invoke($"输出设备异常停止：{e.Exception.Message}");
            StatusChanged?.Invoke("输出设备已停止");
        }
    }

    private void StopOutput()
    {
        StopMonitor();
        if (_player is null) return;
        try
        {
            _player.PlaybackStopped -= OnPlaybackStopped;
            _player.Stop();
            _player.Dispose();
        }
        catch (Exception ex)
        {
            Log.Warn($"关闭输出设备时出错: {ex.Message}");
        }
        _player = null;
        try { _outputDevice?.Dispose(); } catch { }
        _outputDevice = null;
        try { _outputEnumerator?.Dispose(); } catch { }
        _outputEnumerator = null;
    }

    public void Stop()
    {
        try { Sounds.StopAll(); } catch { }
        try { Bgm.Close(); } catch { }
        try { System.Stop(); } catch { }
        try { Mic.Stop(); } catch { }
        StopOutput();
        StatusChanged?.Invoke("音频引擎已停止");
    }

    public void Dispose()
    {
        _disposed = true;
        try { Stop(); } catch { }
        try { Mic.Dispose(); } catch { }
        try { System.Dispose(); } catch { }
        try { Bgm.Dispose(); } catch { }
        try { Sounds.Dispose(); } catch { }
    }
}
