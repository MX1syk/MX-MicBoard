using NAudio.Wave;

namespace MicBoard.Audio;

public sealed class SoundVoice : ISampleProvider
{
    private readonly CachedSound _sound;
    private readonly int _fadeInSamples;
    private readonly int _fadeOutSamples;
    private readonly float _pauseStep;
    private readonly object _finishGate = new();
    private int _position;
    private long _playedSamples;
    private float _volume;
    private volatile bool _loop;
    private volatile bool _stopping;
    private int _stopFadeRemaining;
    private volatile int _pauseTarget = 1; // 1 = playing, 0 = paused
    private float _pauseGain = 1f;
    private bool _finished;

    public SoundVoice(string soundId, CachedSound sound, float volume, bool loop)
    {
        SoundId = soundId;
        _sound = sound;
        _volume = Math.Clamp(volume, 0f, 2f);
        _loop = loop;
        _fadeInSamples = Math.Max(1, AudioFormat.MsToSamples(6));
        _fadeOutSamples = Math.Max(1, AudioFormat.MsToSamples(12));
        _stopFadeRemaining = _fadeOutSamples;
        _pauseStep = 1f / Math.Max(1, AudioFormat.MsToSamples(10));
    }

    public string SoundId { get; }
    public WaveFormat WaveFormat => AudioFormat.MixFormat;
    public bool Finished => _finished;
    public bool IsLooping => _loop;
    public bool IsPaused => !_finished && _pauseTarget == 0;
    public Action<SoundVoice>? FinishedCallback { get; set; }

    public void SetVolume(float volume) => Volatile.Write(ref _volume, Math.Clamp(volume, 0f, 2f));

    public void SetLoop(bool loop) => _loop = loop;

    /// <summary>10ms 内淡出并停在当前位置，再次 Resume 从同一位置继续。</summary>
    public void Pause()
    {
        if (!_finished) _pauseTarget = 0;
    }

    public void Resume()
    {
        if (!_finished) _pauseTarget = 1;
    }

    public void Stop()
    {
        if (_finished) return;
        if (_pauseTarget == 0)
        {
            FinishImmediately();
            return;
        }
        _stopping = true;
    }

    public void FinishImmediately()
    {
        _finished = true;
        _stopping = false;
        _stopFadeRemaining = 0;
        NotifyFinished();
    }

    public int Read(Span<float> buffer)
    {
        if (buffer.Length == 0) return 0;
        if (_finished)
        {
            buffer.Clear();
            return buffer.Length;
        }

        var samples = _sound.Samples;
        var filled = 0;
        var volume = Volatile.Read(ref _volume);
        var loop = _loop;

        while (filled < buffer.Length)
        {
            // 暂停且已经淡出完成：保持在当前位置，不消费源音频
            if (_pauseTarget == 0 && _pauseGain <= 0f)
                break;

            if (_position >= samples.Length)
            {
                if (loop && !_stopping)
                {
                    _position = 0;
                }
                else
                {
                    Finish();
                    break;
                }
            }

            var count = Math.Min(buffer.Length - filled, samples.Length - _position);
            var source = samples.AsSpan(_position, count);
            var target = buffer.Slice(filled, count);
            var consumed = 0;
            var held = false;

            for (var i = 0; i < count; i++)
            {
                if (_stopping && _stopFadeRemaining <= 0)
                    break;

                if (_pauseTarget == 0)
                {
                    if (_pauseGain <= 0f)
                    {
                        held = true;
                        break;
                    }
                    _pauseGain -= _pauseStep;
                    if (_pauseGain < 0f) _pauseGain = 0f;
                }
                else if (_pauseGain < 1f)
                {
                    _pauseGain += _pauseStep;
                    if (_pauseGain > 1f) _pauseGain = 1f;
                }

                var gain = _pauseGain;
                if (_playedSamples < _fadeInSamples)
                    gain *= (float)_playedSamples / _fadeInSamples;
                if (_stopping)
                {
                    gain *= (float)_stopFadeRemaining / _fadeOutSamples;
                    _stopFadeRemaining--;
                }

                target[i] = source[i] * volume * gain;
                _playedSamples++;
                consumed++;

                if (_pauseTarget == 0 && _pauseGain <= 0f)
                    break;
            }

            _position += consumed;
            filled += consumed;

            if (_stopping && _stopFadeRemaining <= 0)
            {
                Finish();
                break;
            }
            if (held || (_pauseTarget == 0 && _pauseGain <= 0f) || consumed == 0)
                break;
        }

        if (filled < buffer.Length) buffer[filled..].Clear();
        return buffer.Length;
    }

    private void Finish()
    {
        if (_finished) return;
        _finished = true;
        NotifyFinished();
    }

    private void NotifyFinished()
    {
        Action<SoundVoice>? callback;
        lock (_finishGate)
        {
            callback = FinishedCallback;
            FinishedCallback = null;
        }
        try { callback?.Invoke(this); } catch { }
    }
}
