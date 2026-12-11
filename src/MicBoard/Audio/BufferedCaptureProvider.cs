using NAudio.Wave;

namespace MicBoard.Audio;

/// <summary>从采集环形缓冲读取固定长度数据；不足时补静音，并做简单的漂移修剪。</summary>
public sealed class BufferedCaptureProvider : ISampleProvider
{
    private readonly FloatRingBuffer _ring;
    private readonly int _prebufferSamples;
    private readonly int _targetSamples;
    private readonly int _maxSamples;
    private bool _primed;

    public BufferedCaptureProvider(FloatRingBuffer ring, double prebufferMs = 40, double targetMs = 80, double maxMs = 220)
    {
        _ring = ring;
        _prebufferSamples = AudioFormat.MsToSamples(prebufferMs);
        _targetSamples = AudioFormat.MsToSamples(targetMs);
        _maxSamples = AudioFormat.MsToSamples(maxMs);
    }

    public WaveFormat WaveFormat => AudioFormat.MixFormat;
    public float Gain { get; set; } = 1f;
    public bool Muted { get; set; }

    public int Available => _ring.Available;

    public void Reset()
    {
        _primed = false;
        _ring.Clear();
    }

    public int Read(Span<float> buffer)
    {
        if (buffer.Length == 0) return 0;
        var available = _ring.Available;

        if (!_primed)
        {
            if (available < _prebufferSamples)
            {
                buffer.Clear();
                return buffer.Length;
            }
            _primed = true;
        }

        var read = _ring.Read(buffer);
        if (read == 0)
        {
            _primed = false;
            buffer.Clear();
            return buffer.Length;
        }

        if (!Muted && Math.Abs(Gain - 1f) > 0.0001f)
        {
            var gain = Gain;
            for (var i = 0; i < read; i++) buffer[i] *= gain;
        }
        else if (Muted)
        {
            buffer[..read].Clear();
        }

        // 麦克风和虚拟输出时钟轻微漂移时，避免延迟无限增长
        if (_ring.Available > _maxSamples) _ring.TrimTo(_targetSamples);
        return buffer.Length;
    }
}
