using System.IO;
using NAudio.Wave;

namespace MicBoard.Audio;

public sealed class SoundEditOptions
{
    public double TrimStartSeconds { get; set; }
    public double TrimEndSeconds { get; set; } // 0 = 到结尾
    public double FadeInSeconds { get; set; }
    public double FadeOutSeconds { get; set; }
    public double PitchSemitones { get; set; }
    public bool Normalize { get; set; }
}

public static class SoundEditorProcessor
{
    /// <summary>始终从原始文件渲染，避免多次编辑累积失真。</summary>
    public static (string Path, double DurationSeconds) Render(string sourcePath, string soundId, SoundEditOptions options)
    {
        var source = CachedSound.Load(sourcePath);
        var samples = source.Samples;
        var totalFrames = source.FrameCount;

        var startFrame = (int)Math.Clamp(options.TrimStartSeconds * AudioFormat.SampleRate, 0, Math.Max(0, totalFrames - 1));
        var endFrame = options.TrimEndSeconds > 0
            ? (int)Math.Clamp(options.TrimEndSeconds * AudioFormat.SampleRate, startFrame + 1, totalFrames)
            : totalFrames;
        if (endFrame <= startFrame) endFrame = Math.Min(totalFrames, startFrame + 1);

        var trimmedFrames = endFrame - startFrame;
        var ratio = Math.Pow(2, options.PitchSemitones / 12.0);
        if (ratio <= 0.0001) ratio = 1;
        var outputFrames = Math.Max(1, (int)Math.Round(trimmedFrames / ratio));

        var output = new float[outputFrames * 2];
        for (var i = 0; i < outputFrames; i++)
        {
            var sourceFrame = startFrame + i * ratio;
            var idx = (int)sourceFrame;
            if (idx >= endFrame - 1)
            {
                idx = endFrame - 1;
                var l = samples[idx * 2];
                var r = samples[idx * 2 + 1];
                output[i * 2] = l;
                output[i * 2 + 1] = r;
                continue;
            }
            var frac = sourceFrame - idx;
            var i0 = idx * 2;
            var i1 = (idx + 1) * 2;
            output[i * 2] = (float)(samples[i0] * (1 - frac) + samples[i1] * frac);
            output[i * 2 + 1] = (float)(samples[i0 + 1] * (1 - frac) + samples[i1 + 1] * frac);
        }

        var fadeIn = Math.Clamp((int)(options.FadeInSeconds * AudioFormat.SampleRate), 0, outputFrames / 2);
        var fadeOut = Math.Clamp((int)(options.FadeOutSeconds * AudioFormat.SampleRate), 0, outputFrames / 2);
        for (var i = 0; i < fadeIn; i++)
        {
            var g = (float)i / Math.Max(1, fadeIn);
            output[i * 2] *= g;
            output[i * 2 + 1] *= g;
        }
        for (var i = 0; i < fadeOut; i++)
        {
            var frame = outputFrames - 1 - i;
            var g = (float)i / Math.Max(1, fadeOut);
            output[frame * 2] *= g;
            output[frame * 2 + 1] *= g;
        }

        if (options.Normalize)
        {
            var peak = 0f;
            foreach (var s in output) peak = Math.Max(peak, Math.Abs(s));
            if (peak > 0.0001f)
            {
                var gain = 0.891f / peak;
                for (var i = 0; i < output.Length; i++) output[i] *= gain;
            }
        }

        Directory.CreateDirectory(AppPaths.Cache);
        var path = Path.Combine(AppPaths.Cache, $"{soundId}_{DateTime.Now:yyyyMMddHHmmssfff}.wav");
        using var writer = new WaveFileWriter(path, AudioFormat.MixFormat);
        writer.WriteSamples(output, 0, output.Length);
        return (path, outputFrames / (double)AudioFormat.SampleRate);
    }
}

public static class WaveformPeaks
{
    public static float[] Build(CachedSound sound, int buckets)
    {
        buckets = Math.Clamp(buckets, 64, 8000);
        var frames = sound.FrameCount;
        var result = new float[buckets];
        if (frames == 0) return result;
        var samples = sound.Samples;
        for (var b = 0; b < buckets; b++)
        {
            var start = (long)frames * b / buckets;
            var end = (long)frames * (b + 1) / buckets;
            if (end <= start) end = start + 1;
            var peak = 0f;
            for (var f = start; f < end && f < frames; f++)
            {
                var l = Math.Abs(samples[f * 2]);
                var r = Math.Abs(samples[f * 2 + 1]);
                var v = Math.Max(l, r);
                if (v > peak) peak = v;
            }
            result[b] = Math.Min(1f, peak);
        }
        return result;
    }
}
