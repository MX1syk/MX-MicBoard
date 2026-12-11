using NAudio.Wave;

namespace MicBoard.Audio;

public sealed class MasterMixer : ISampleProvider
{
    private readonly object _voiceGate = new();
    private readonly List<SoundVoice> _voices = new();
    private float[] _scratch = new float[8192];
    private float[] _monitorScratch = new float[8192];
    private BgmChannel? _bgm;
    private BufferedCaptureProvider? _system;
    private FloatRingBuffer? _monitorBuffer;
    private float _duckGain = 1f;
    private float _masterVolume = 0.9f;
    private float _micGain = 1f;
    private volatile bool _micMuted;
    private volatile bool _suppressMic;
    private volatile bool _duckingEnabled = true;
    private float _duckingLevel = 0.35f;
    private volatile bool _systemEnabled;
    private volatile bool _monitorEnabled;
    private float _monitorGain = 0.9f;

    public MasterMixer(BufferedCaptureProvider mic)
    {
        Mic = mic;
    }

    public WaveFormat WaveFormat => AudioFormat.MixFormat;
    public BufferedCaptureProvider Mic { get; }
    public BgmChannel? Bgm
    {
        get => Volatile.Read(ref _bgm);
        set => Volatile.Write(ref _bgm, value);
    }

    public BufferedCaptureProvider? System
    {
        get => Volatile.Read(ref _system);
        set => Volatile.Write(ref _system, value);
    }

    public float MasterVolume
    {
        get => Volatile.Read(ref _masterVolume);
        set => Volatile.Write(ref _masterVolume, Math.Clamp(value, 0f, 1.5f));
    }

    public float MicGain
    {
        get => Volatile.Read(ref _micGain);
        set => Volatile.Write(ref _micGain, Math.Clamp(value, 0f, 2f));
    }

    public bool MicMuted
    {
        get => _micMuted;
        set => _micMuted = value;
    }

    public bool SuppressMic
    {
        get => _suppressMic;
        set => _suppressMic = value;
    }

    public bool SystemEnabled
    {
        get => _systemEnabled;
        set => _systemEnabled = value;
    }

    public bool MonitorEnabled
    {
        get => _monitorEnabled;
        set => _monitorEnabled = value;
    }

    public float MonitorGain
    {
        get => Volatile.Read(ref _monitorGain);
        set => Volatile.Write(ref _monitorGain, Math.Clamp(value, 0f, 1.5f));
    }

    public FloatRingBuffer? MonitorBuffer
    {
        get => Volatile.Read(ref _monitorBuffer);
        set => Volatile.Write(ref _monitorBuffer, value);
    }

    public bool DuckingEnabled
    {
        get => _duckingEnabled;
        set => _duckingEnabled = value;
    }

    public float DuckingLevel
    {
        get => Volatile.Read(ref _duckingLevel);
        set => Volatile.Write(ref _duckingLevel, Math.Clamp(value, 0f, 1f));
    }

    public float MicPeak { get; private set; }
    public float MicRms { get; private set; }
    public float OutputPeak { get; private set; }
    public int ActiveVoiceCount
    {
        get { lock (_voiceGate) return _voices.Count; }
    }

    public void AddVoice(SoundVoice voice)
    {
        lock (_voiceGate)
        {
            if (_voices.Count >= 64)
            {
                _voices[0].FinishImmediately();
                _voices.RemoveAt(0);
            }
            _voices.Add(voice);
        }
    }

    public void StopAllVoices(bool immediate = false)
    {
        lock (_voiceGate)
        {
            foreach (var voice in _voices)
            {
                if (immediate) voice.FinishImmediately();
                else voice.Stop();
            }
            if (immediate) _voices.Clear();
        }
    }

    public IReadOnlyList<SoundVoice> SnapshotVoices()
    {
        lock (_voiceGate) return _voices.ToArray();
    }

    public int Read(Span<float> buffer)
    {
        if (buffer.Length == 0) return 0;
        EnsureScratch(buffer.Length);
        buffer.Clear();
        var monitorEnabled = _monitorEnabled;
        var monitorSpan = Span<float>.Empty;
        if (monitorEnabled)
        {
            if (_monitorScratch.Length < buffer.Length) _monitorScratch = new float[buffer.Length];
            monitorSpan = _monitorScratch.AsSpan(0, buffer.Length);
            monitorSpan.Clear();
        }

        float micPeak = 0, micSum = 0;
        var micRead = 0;
        var mic = Mic;
        if (mic is not null)
        {
            var micSpan = _scratch.AsSpan(0, buffer.Length);
            mic.Read(micSpan);
            micRead = micSpan.Length;
            for (var i = 0; i < micRead; i++)
            {
                var a = Math.Abs(micSpan[i]);
                if (a > micPeak) micPeak = a;
                micSum += micSpan[i] * micSpan[i];
            }
            var gain = _micMuted || _suppressMic ? 0f : _micGain;
            if (gain > 0.0001f)
            {
                for (var i = 0; i < micRead; i++) buffer[i] += micSpan[i] * gain;
            }
        }

        MicPeak = micPeak;
        MicRms = micRead > 0 ? MathF.Sqrt(micSum / micRead) : 0f;

        if (_systemEnabled && System is { } system)
        {
            var sysSpan = _scratch.AsSpan(0, buffer.Length);
            system.Read(sysSpan);
            for (var i = 0; i < buffer.Length; i++) buffer[i] += sysSpan[i];
        }

        if (Bgm is { } bgm)
        {
            var bgmSpan = _scratch.AsSpan(0, buffer.Length);
            bgm.Read(bgmSpan);
            var targetDuck = 1f;
            if (_duckingEnabled && !_micMuted && MicRms > 0.008f)
                targetDuck = _duckingLevel;
            var frames = Math.Max(1, buffer.Length / AudioFormat.Channels);
            var dt = frames / (double)AudioFormat.SampleRate;
            var tau = targetDuck < _duckGain ? 0.12 : 0.45;
            var alpha = 1 - Math.Exp(-dt / tau);
            _duckGain += (float)((targetDuck - _duckGain) * alpha);
            _duckGain = Math.Clamp(_duckGain, 0f, 1f);
            for (var i = 0; i < buffer.Length; i++) buffer[i] += bgmSpan[i] * _duckGain;
            if (monitorEnabled)
            {
                for (var i = 0; i < buffer.Length; i++) monitorSpan[i] += bgmSpan[i] * _duckGain;
            }
        }
        else
        {
            _duckGain = 1f;
        }

        lock (_voiceGate)
        {
            for (var v = _voices.Count - 1; v >= 0; v--)
            {
                var voice = _voices[v];
                var voiceSpan = _scratch.AsSpan(0, buffer.Length);
                voice.Read(voiceSpan);
                for (var i = 0; i < buffer.Length; i++) buffer[i] += voiceSpan[i];
                if (monitorEnabled)
                {
                    for (var i = 0; i < buffer.Length; i++) monitorSpan[i] += voiceSpan[i];
                }
                if (voice.Finished) _voices.RemoveAt(v);
            }
        }

        // 本地监听：只包含 BGM + 音效，不含麦克风和系统声音，避免回授与重复
        if (monitorEnabled && _monitorBuffer is { } monitorRing)
        {
            var gain = _monitorGain;
            for (var i = 0; i < buffer.Length; i++) monitorSpan[i] = SoftClip(monitorSpan[i] * gain);
            monitorRing.Write(monitorSpan);
        }

        var master = _masterVolume;
        var peak = 0f;
        for (var i = 0; i < buffer.Length; i++)
        {
            var x = buffer[i] * master;
            x = SoftClip(x);
            buffer[i] = x;
            var a = Math.Abs(x);
            if (a > peak) peak = a;
        }
        OutputPeak = peak;
        return buffer.Length;
    }

    private void EnsureScratch(int length)
    {
        if (_scratch.Length < length) _scratch = new float[length];
    }

    private static float SoftClip(float x)
    {
        var a = Math.Abs(x);
        if (a <= 0.85f) return x;
        var sign = x < 0 ? -1f : 1f;
        return sign * (0.85f + 0.13f * (1f - MathF.Exp(-(a - 0.85f) / 0.13f)));
    }
}
