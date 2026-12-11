using System.IO;
using NAudio.Vorbis;
using NAudio.Wave;

namespace MicBoard.Audio;

public static class AudioProbe
{
    public static readonly string[] SupportedExtensions =
    {
        ".wav", ".mp3", ".ogg", ".flac", ".m4a", ".aac", ".wma", ".aiff", ".aif"
    };

    public static bool IsSupported(string path)
        => SupportedExtensions.Contains(Path.GetExtension(path).ToLowerInvariant());

    public static WaveStream OpenReader(string path)
    {
        var ext = Path.GetExtension(path).ToLowerInvariant();
        if (ext == ".ogg") return new VorbisWaveReader(path);
        if (ext is ".flac" or ".m4a" or ".aac" or ".wma")
            return new MediaFoundationReader(path);
        try
        {
            return new AudioFileReader(path);
        }
        catch
        {
            return new MediaFoundationReader(path);
        }
    }

    public static double GetDurationSeconds(string path)
    {
        try
        {
            using var reader = OpenReader(path);
            return reader.TotalTime.TotalSeconds;
        }
        catch (Exception ex)
        {
            Log.Warn($"读取音频时长失败: {path} :: {ex.Message}");
            return 0;
        }
    }
}
