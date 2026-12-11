using NAudio.Wave;

namespace MicBoard.Audio;

public sealed class SoundVoice : ISampleProvider
{
    private readonly CachedSound _sound;
    private readonly int _fadeInSamples;
    private readonly int _fadeOutSamples;
    private readonly object _finishGate = new();
    private int _position;
    private long _playedSamples;
    private float _volume;
    private volatile bool _loop;
    private volatile bool _stopping;
    private int _stopFadeRemaining;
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
    }

    public string SoundId { get; }
    public WaveFormat WaveFormat => AudioFormat.MixFormat;
    public bool Finished => _finished;
    public bool IsLooping => _loop;
    public Action<SoundVoice>? FinishedCallback { get; set; }

    public void SetVolume(float volume) => Volatile.Write(ref _volume, Math.Clamp(volume, 0f, 2f));

    public void SetLoop(bool loop) => _loop = loop;

    public void Stop()
    {
        if (_finished) return;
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

            for (var i = 0; i < count; i++)
            {
                if (_stopping && _stopFadeRemaining <= 0)
                    break;

                var gain = 1f;
                if (_playedSamples < _fadeInSamples)
                    gain = (float)_playedSamples / _fadeInSamples;
                if (_stopping)
                {
                    gain *= (float)_stopFadeRemaining / _fadeOutSamples;
                    _stopFadeRemaining--;
                }

                target[i] = source[i] * volume * gain;
                _playedSamples++;
                consumed++;
            }

            _position += consumed;
            filled += consumed;

            if (_stopping && _stopFadeRemaining <= 0)
            {
                Finish();
                break;
            }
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
