using NAudio.Wave;
using NAudio.Wave.SampleProviders;

namespace MicBoard.Audio;

/// <summary>把 1~N 声道转换为立体声；多声道时保留前置左右并混入其余声道。</summary>
public sealed class StereoDownmixSampleProvider : ISampleProvider
{
    private readonly ISampleProvider _source;
    private readonly int _sourceChannels;
    private float[] _temp = Array.Empty<float>();

    public StereoDownmixSampleProvider(ISampleProvider source)
    {
        _source = source;
        _sourceChannels = source.WaveFormat.Channels;
        WaveFormat = WaveFormat.CreateIeeeFloatWaveFormat(source.WaveFormat.SampleRate, 2);
    }

    public WaveFormat WaveFormat { get; }

    public int Read(Span<float> buffer)
    {
        if (buffer.Length < 2) return 0;
        var frames = buffer.Length / 2;
        var needed = frames * _sourceChannels;
        if (_temp.Length < needed) _temp = new float[needed];
        var tempSpan = _temp.AsSpan(0, needed);
        var read = _source.Read(tempSpan);
        if (read == 0) return 0;
        var readFrames = read / _sourceChannels;
        var outCount = readFrames * 2;
        for (var frame = 0; frame < readFrames; frame++)
        {
            var offset = frame * _sourceChannels;
            float rest = 0;
            if (_sourceChannels > 2)
            {
                for (var c = 2; c < _sourceChannels; c++) rest += _temp[offset + c];
                rest /= _sourceChannels - 2;
            }
            var l = _temp[offset] + rest * 0.35f;
            var r = _temp[offset + 1] + rest * 0.35f;
            buffer[frame * 2] = l;
            buffer[frame * 2 + 1] = r;
        }
        return outCount;
    }
}

public static class SampleChain
{
    public static ISampleProvider Create(WaveStream source)
    {
        var provider = source as ISampleProvider ?? source.ToSampleProvider();
        if (provider.WaveFormat.Channels == 1)
            provider = new MonoToStereoSampleProvider(provider);
        else if (provider.WaveFormat.Channels > 2)
            provider = new StereoDownmixSampleProvider(provider);

        if (provider.WaveFormat.SampleRate != AudioFormat.SampleRate)
            provider = new WdlResamplingSampleProvider(provider, AudioFormat.SampleRate);

        return provider;
    }
}

/// <summary>可循环的 WaveStream 包装器，供 BGM 流式播放使用。</summary>
public sealed class LoopingWaveStream : WaveStream
{
    private readonly WaveStream _inner;

    public LoopingWaveStream(WaveStream inner, bool loop)
    {
        _inner = inner;
        Loop = loop;
    }

    public bool Loop { get; set; }

    public override WaveFormat WaveFormat => _inner.WaveFormat;
    public override long Length => _inner.Length;

    public override long Position
    {
        get => _inner.Position;
        set => _inner.Position = value;
    }

    public override int Read(byte[] buffer, int offset, int count) => Read(buffer.AsSpan(offset, count));

    public override int Read(Span<byte> buffer)
    {
        var read = _inner.Read(buffer);
        if (read > 0 || !Loop || _inner.Length == 0) return read;
        _inner.Position = 0;
        return _inner.Read(buffer);
    }

    protected override void Dispose(bool disposing)
    {
        if (disposing) _inner.Dispose();
        base.Dispose(disposing);
    }
}

public sealed class CachedSound
{
    public float[] Samples { get; }
    public int SampleRate => AudioFormat.SampleRate;
    public int Channels => AudioFormat.Channels;
    public int FrameCount => Samples.Length / AudioFormat.Channels;

    public TimeSpan Duration => TimeSpan.FromSeconds(FrameCount / (double)AudioFormat.SampleRate);

    private CachedSound(float[] samples)
    {
        Samples = samples;
    }

    public static CachedSound Load(string path)
    {
        using var reader = AudioProbe.OpenReader(path);
        var provider = SampleChain.Create(reader);
        var estimated = (int)Math.Min(int.MaxValue - 1, Math.Max(48000, reader.TotalTime.TotalSeconds * AudioFormat.SampleRate * AudioFormat.Channels + 48000));
        var builder = new FloatArrayBuilder(estimated);
        var buffer = new float[8192];
        while (true)
        {
            var read = provider.Read(buffer);
            if (read <= 0) break;
            builder.Append(buffer.AsSpan(0, read));
            if (builder.Length > AudioFormat.SampleRate * AudioFormat.Channels * 60 * 20)
                throw new InvalidOperationException("音频超过 20 分钟，建议作为 BGM 使用。");
        }
        if (builder.Length == 0) throw new InvalidDataException("音频文件没有可播放的内容。");
        return new CachedSound(builder.ToArray());
    }

    private sealed class FloatArrayBuilder
    {
        private float[] _data;
        private int _length;

        public FloatArrayBuilder(int capacity) => _data = new float[Math.Max(1024, capacity)];

        public int Length => _length;

        public void Append(ReadOnlySpan<float> span)
        {
            if (_length + span.Length > _data.Length)
            {
                var newSize = Math.Max(_data.Length * 2, _length + span.Length);
                Array.Resize(ref _data, newSize);
            }
            span.CopyTo(_data.AsSpan(_length));
            _length += span.Length;
        }

        public float[] ToArray()
        {
            if (_length == _data.Length) return _data;
            var result = new float[_length];
            Array.Copy(_data, result, _length);
            return result;
        }
    }
}
