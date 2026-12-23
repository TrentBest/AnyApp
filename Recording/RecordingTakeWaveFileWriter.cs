#if WORKSHOP_USE_REPOSITORY_SOURCES
using System.IO;
using System.Buffers.Binary;
using SingularitySFX.Core.Synthesis;

namespace TheSingularityWorkshop.AnyApp.Recording;

/// <summary>Receipt for a mono PCM16 WAV derivative used for playback or explicit export.</summary>
public sealed record RecordingTakePlaybackWaveReceipt(
    string Path, int SampleRateHz, int FrameCount, int ClippedSampleCount, long LengthBytes);

/// <summary>
/// Converts one verified receiver channel to a temporary mono PCM16 WAV for the
/// Windows media playback path. The archival float32 .take package is never modified.
/// </summary>
public static class RecordingTakeWaveFileWriter
{
    public static RecordingTakePlaybackWaveReceipt WriteMonoPcm16(string path, RenderedSignal signal)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(path);
        ArgumentNullException.ThrowIfNull(signal);
        if (signal.SampleRateHz is < 8_000 or > 192_000 || signal.FrameCount <= 0)
            throw new ArgumentException("Playback requires a non-empty signal between 8 kHz and 192 kHz.", nameof(signal));

        var fullPath = Path.GetFullPath(path);
        var directory = Path.GetDirectoryName(fullPath)
            ?? throw new ArgumentException("The playback WAV path must have a parent directory.", nameof(path));
        Directory.CreateDirectory(directory);
        var dataBytes = checked(signal.FrameCount * sizeof(short));
        var clipped = 0;

        using (var stream = new FileStream(fullPath, FileMode.CreateNew, FileAccess.Write, FileShare.None))
        using (var writer = new BinaryWriter(stream, System.Text.Encoding.ASCII, leaveOpen: true))
        {
            writer.Write("RIFF"u8);
            writer.Write(checked(36 + dataBytes));
            writer.Write("WAVE"u8);
            writer.Write("fmt "u8);
            writer.Write(16);
            writer.Write((short)1); // WAVE_FORMAT_PCM
            writer.Write((short)1); // one selected receiver channel
            writer.Write(signal.SampleRateHz);
            writer.Write(checked(signal.SampleRateHz * sizeof(short)));
            writer.Write((short)sizeof(short));
            writer.Write((short)16);
            writer.Write("data"u8);
            writer.Write(dataBytes);

            Span<byte> sampleBytes = stackalloc byte[sizeof(short)];
            foreach (var sample in signal.Samples.Span)
            {
                if (!float.IsFinite(sample))
                    throw new InvalidDataException("Playback cannot contain non-finite audio samples.");
                if (sample is > 1f or < -1f) clipped++;
                var bounded = Math.Clamp(sample, -1f, 1f);
                var pcm = bounded <= -1f
                    ? short.MinValue
                    : (short)Math.Round(bounded * short.MaxValue, MidpointRounding.AwayFromZero);
                BinaryPrimitives.WriteInt16LittleEndian(sampleBytes, pcm);
                writer.Write(sampleBytes);
            }
            writer.Flush();
            stream.Flush(flushToDisk: true);
        }

        return new RecordingTakePlaybackWaveReceipt(
            fullPath, signal.SampleRateHz, signal.FrameCount, clipped, new FileInfo(fullPath).Length);
    }
}
#endif
