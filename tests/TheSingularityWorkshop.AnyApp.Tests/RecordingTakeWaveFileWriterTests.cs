#if WORKSHOP_USE_REPOSITORY_SOURCES
using SingularitySFX.Core.Synthesis;
using TheSingularityWorkshop.AnyApp.Recording;
using Xunit;

namespace TheSingularityWorkshop.AnyApp.Tests;

public sealed class RecordingTakeWaveFileWriterTests
{
    [Fact]
    public void WriteMonoPcm16_WritesStandardWaveAndReportsClipping()
    {
        var root = Path.Combine(Path.GetTempPath(), "AnyAppPlaybackTests-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(root);
        try
        {
            var path = Path.Combine(root, "channel.wav");
            var signal = RenderedSignal.FromSamples(48_000, new ReadOnlyMemory<float>(new float[] { -1.2f, -0.5f, 0f, 0.5f, 1.2f }));

            var receipt = RecordingTakeWaveFileWriter.WriteMonoPcm16(path, signal);
            var bytes = File.ReadAllBytes(path);

            Assert.Equal(2, receipt.ClippedSampleCount);
            Assert.Equal(5, receipt.FrameCount);
            Assert.Equal(48_000, receipt.SampleRateHz);
            Assert.Equal(44 + 5 * sizeof(short), bytes.Length);
            Assert.Equal("RIFF", System.Text.Encoding.ASCII.GetString(bytes, 0, 4));
            Assert.Equal("WAVE", System.Text.Encoding.ASCII.GetString(bytes, 8, 4));
            Assert.Equal("data", System.Text.Encoding.ASCII.GetString(bytes, 36, 4));
            Assert.Equal(5 * sizeof(short), BitConverter.ToInt32(bytes, 40));
            Assert.Throws<IOException>(() => RecordingTakeWaveFileWriter.WriteMonoPcm16(path, signal));
        }
        finally
        {
            Directory.Delete(root, recursive: true);
        }
    }
}
#endif
