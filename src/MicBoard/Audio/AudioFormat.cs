using NAudio.Wave;

namespace MicBoard.Audio;

public static class AudioFormat
{
    public const int SampleRate = 48000;
    public const int Channels = 2;
    public const int BytesPerSample = 4;
    public const int BlockAlign = Channels * BytesPerSample;

    public static WaveFormat MixFormat { get; } = WaveFormat.CreateIeeeFloatWaveFormat(SampleRate, Channels);

    public static int MsToSamples(double ms) => (int)Math.Round(SampleRate * ms / 1000.0) * Channels;
    public static int MsToFrames(double ms) => (int)Math.Round(SampleRate * ms / 1000.0);
}
