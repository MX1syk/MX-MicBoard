namespace MicBoard.Audio;

/// <summary>
/// 单生产者/单消费者的交错浮点环形缓冲，用于麦克风和系统声音采集。
/// </summary>
public sealed class FloatRingBuffer
{
    private readonly float[] _buffer;
    private readonly object _gate = new();
    private int _read;
    private int _write;
    private int _count;

    public FloatRingBuffer(int capacitySamples)
    {
        _buffer = new float[Math.Max(capacitySamples, 1024)];
    }

    public int Capacity => _buffer.Length;

    public int Available
    {
        get { lock (_gate) return _count; }
    }

    public void Clear()
    {
        lock (_gate)
        {
            _read = _write = _count = 0;
        }
    }

    public void Write(ReadOnlySpan<float> data)
    {
        if (data.Length == 0) return;
        lock (_gate)
        {
            if (data.Length >= _buffer.Length)
            {
                // 只保留最后一段，避免一次写入超过容量
                data = data[^_buffer.Length..];
                _read = _write = _count = 0;
            }
            else if (_count + data.Length > _buffer.Length)
            {
                var drop = _count + data.Length - _buffer.Length;
                _read = (_read + drop) % _buffer.Length;
                _count -= drop;
            }

            var first = Math.Min(data.Length, _buffer.Length - _write);
            data[..first].CopyTo(_buffer.AsSpan(_write));
            if (first < data.Length)
                data[first..].CopyTo(_buffer);
            _write = (_write + data.Length) % _buffer.Length;
            _count += data.Length;
        }
    }

    /// <summary>读取最多 dest.Length 个采样，未填满的部分补零，返回实际读取数量。</summary>
    public int Read(Span<float> dest)
    {
        if (dest.Length == 0) return 0;
        lock (_gate)
        {
            var toRead = Math.Min(dest.Length, _count);
            if (toRead > 0)
            {
                var first = Math.Min(toRead, _buffer.Length - _read);
                _buffer.AsSpan(_read, first).CopyTo(dest);
                if (first < toRead)
                    _buffer.AsSpan(0, toRead - first).CopyTo(dest[first..]);
                _read = (_read + toRead) % _buffer.Length;
                _count -= toRead;
            }
            if (toRead < dest.Length) dest[toRead..].Clear();
            return toRead;
        }
    }

    /// <summary>丢弃多余样本，把缓冲压回目标容量。</summary>
    public void TrimTo(int targetSamples)
    {
        lock (_gate)
        {
            if (_count <= targetSamples) return;
            var drop = _count - targetSamples;
            _read = (_read + drop) % _buffer.Length;
            _count = targetSamples;
        }
    }
}
