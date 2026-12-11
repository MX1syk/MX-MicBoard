using NAudio.Wave;

namespace MicBoard.Audio;

public sealed class BgmChannel : ISampleProvider
{
    private enum State { Stopped, Playing, Paused }

    private readonly object _gate = new();
    private WaveStream? _reader;
    private LoopingWaveStream? _loopStream;
    private ISampleProvider? _provider;
    private State _state = State.Stopped;
    private string? _path;
    private bool _loop;
    private float _volume = 0.65f;
    private float _gain;
    private float _targetGain;
    private bool _endSignaled;

    public WaveFormat WaveFormat => AudioFormat.MixFormat;
    public TimeSpan Duration { get; private set; }
    public TimeSpan Position
    {
        get
        {
            lock (_gate)
            {
                try { return _loopStream?.CurrentTime ?? TimeSpan.Zero; }
                catch { return TimeSpan.Zero; }
            }
        }
    }

    public bool IsPlaying
    {
        get { lock (_gate) return _state == State.Playing; }
    }

    public bool IsPaused
    {
        get { lock (_gate) return _state == State.Paused; }
    }

    public string? CurrentPath
    {
        get { lock (_gate) return _path; }
    }

    public bool Loop
    {
        get { lock (_gate) return _loop; }
        set { lock (_gate) { _loop = value; if (_loopStream is not null) _loopStream.Loop = value; } }
    }

    public float Volume
    {
        get => Volatile.Read(ref _volume);
        set => Volatile.Write(ref _volume, Math.Clamp(value, 0f, 2f));
    }

    public event Action? TrackEnded;
    public event Action<string>? Error;

    public bool Open(string path, bool loop, double startSeconds = 0)
    {
        lock (_gate)
        {
            try
            {
                DisposeSource();
                _reader = AudioProbe.OpenReader(path);
                Duration = _reader.TotalTime;
                _loop = loop;
                if (startSeconds > 0.05)
                {
                    var target = TimeSpan.FromSeconds(Math.Min(startSeconds, Math.Max(0, Duration.TotalSeconds - 0.05)));
                    try { _reader.CurrentTime = target; } catch { }
                }
                _loopStream = new LoopingWaveStream(_reader, loop);
                _provider = SampleChain.Create(_loopStream);
                _path = path;
                _state = State.Playing;
                _gain = 0f;
                _targetGain = 1f;
                _endSignaled = false;
                Log.Info($"BGM 打开: {path} (循环={loop})");
                return true;
            }
            catch (Exception ex)
            {
                _state = State.Stopped;
                _provider = null;
                _loopStream = null;
                _reader = null;
                _path = null;
                Log.Error("打开 BGM 失败", ex);
                Error?.Invoke(ex.Message);
                return false;
            }
        }
    }

    public void Play()
    {
        lock (_gate)
        {
            if (_provider is null) return;
            if (_state == State.Paused)
            {
                _state = State.Playing;
                _targetGain = 1f;
            }
            else if (_state == State.Stopped)
            {
                try { if (_loopStream is not null) _loopStream.Position = 0; } catch { }
                _state = State.Playing;
                _targetGain = 1f;
            }
        }
    }

    public void Pause()
    {
        lock (_gate)
        {
            if (_state != State.Playing) return;
            _state = State.Paused;
            _targetGain = 0f;
        }
    }

    public void Stop()
    {
        lock (_gate)
        {
            if (_provider is null)
            {
                _state = State.Stopped;
                return;
            }
            _state = State.Stopped;
            _targetGain = 0f;
        }
    }

    public void Seek(TimeSpan position)
    {
        lock (_gate)
        {
            if (_loopStream is null || _provider is null) return;
            try
            {
                var max = Math.Max(0, _loopStream.Length);
                var bytes = (long)(position.TotalSeconds * _loopStream.WaveFormat.AverageBytesPerSecond);
                _loopStream.Position = Math.Clamp(bytes, 0, max);
                _endSignaled = false;
            }
            catch (Exception ex)
            {
                Log.Warn($"BGM 跳转失败: {ex.Message}");
            }
        }
    }

    public void Close()
    {
        lock (_gate)
        {
            DisposeSource();
            _state = State.Stopped;
            _path = null;
            Duration = TimeSpan.Zero;
            _gain = 0;
            _targetGain = 0;
        }
    }

    public int Read(Span<float> buffer)
    {
        lock (_gate)
        {
            if (_provider is null || buffer.Length == 0)
            {
                buffer.Clear();
                return buffer.Length;
            }

            var frames = buffer.Length / AudioFormat.Channels;
            var dt = frames / (double)AudioFormat.SampleRate;
            var tau = _targetGain < _gain ? 0.055 : 0.08;
            var alpha = 1 - Math.Exp(-dt / tau);
            _gain += (float)((_targetGain - _gain) * alpha);
            _gain = Math.Clamp(_gain, 0f, 1f);

            if (_state == State.Stopped && _gain < 0.0008f)
            {
                _gain = 0;
                try { if (_loopStream is not null) _loopStream.Position = 0; } catch { }
                buffer.Clear();
                return buffer.Length;
            }

            if (_state == State.Paused && _gain < 0.0008f)
            {
                _gain = 0;
                buffer.Clear();
                return buffer.Length;
            }

            var read = _provider.Read(buffer);
            var volume = Volatile.Read(ref _volume) * _gain;
            if (read > 0 && Math.Abs(volume - 1f) > 0.0001f)
            {
                for (var i = 0; i < read; i++) buffer[i] *= volume;
            }
            else if (read == 0)
            {
                buffer.Clear();
                if (_state == State.Playing && !_loop && !_endSignaled)
                {
                    _endSignaled = true;
                    _state = State.Stopped;
                    _targetGain = 0;
                    var callback = TrackEnded;
                    if (callback is not null) Task.Run(callback);
                }
                return buffer.Length;
            }

            if (read < buffer.Length) buffer[read..].Clear();
            return buffer.Length;
        }
    }

    private void DisposeSource()
    {
        try { _loopStream?.Dispose(); } catch { }
        _loopStream = null;
        _provider = null;
        _reader = null;
    }

    public void Dispose() => Close();
}
