using System.Buffers.Binary;
using System.IO;
using TheSingularityWorkshop.AnyApp;
using TheSingularityWorkshop.AnyApp.Recording;
using TheSingularityWorkshop.FSM_UserIO;
using TheSingularityWorkshop.FSM_UserIO.WindowsAudio;
using Xunit;

namespace TheSingularityWorkshop.AnyApp.Tests;

public sealed class RecordingNativeAudioConverterTests
{
    [Fact]
    public void ConvertsSignedPcm16MonoWithExplicitNativeFormatEvidence()
    {
        var buffer = Buffer(AudioCaptureSourceKind.Microphone, 48_000, 1, 16, "Pcm",
            [0x00, 0x40, 0x00, 0xC0]);
        var result = RecordingNativeAudioConverter.Convert(
            "manifest-01", AudioCaptureSourceKind.Microphone, [buffer],
            new RecordingAudioConversionPolicy(48_000, 0, RecordingResamplingMode.RejectRateMismatch));

        Assert.Equal("manifest-01", result.SessionManifestId);
        Assert.Equal("Microphone-endpoint", result.EndpointId);
        Assert.Equal(48_000, result.NativeSampleRateHz);
        Assert.Equal(16, result.NativeBitsPerSample);
        Assert.Equal("Pcm", result.NativeEncoding);
        Assert.Equal(new[] { 0.5f, -0.5f }, result.Signal.Samples.ToArray());
    }

    [Fact]
    public void SelectsOneExplicitChannelWithoutImplicitDownmix()
    {
        var buffer = Buffer(AudioCaptureSourceKind.SystemAudio, 48_000, 2, 16, "Pcm",
            [0x00, 0x40, 0x00, 0x20, 0x00, 0xC0, 0x00, 0xE0]);
        var result = RecordingNativeAudioConverter.Convert(
            "manifest-02", AudioCaptureSourceKind.SystemAudio, [buffer],
            new RecordingAudioConversionPolicy(48_000, 1, RecordingResamplingMode.RejectRateMismatch));

        Assert.Equal(new[] { 0.25f, -0.25f }, result.Signal.Samples.ToArray());
        Assert.Equal("select-one-explicit-channel-no-downmix-v1", result.Policy.ChannelPolicy);
    }

    [Fact]
    public void DecodesIeeeFloat32AndRejectsNonFiniteSamples()
    {
        var bytes = new byte[8];
        BinaryPrimitives.WriteInt32LittleEndian(bytes.AsSpan(0, 4), BitConverter.SingleToInt32Bits(0.125f));
        BinaryPrimitives.WriteInt32LittleEndian(bytes.AsSpan(4, 4), BitConverter.SingleToInt32Bits(-0.75f));
        var buffer = Buffer(AudioCaptureSourceKind.Microphone, 48_000, 1, 32, "IeeeFloat", bytes);
        var result = RecordingNativeAudioConverter.Convert(
            "manifest-03", AudioCaptureSourceKind.Microphone, [buffer],
            new RecordingAudioConversionPolicy(48_000, 0, RecordingResamplingMode.RejectRateMismatch));
        Assert.Equal(new[] { 0.125f, -0.75f }, result.Signal.Samples.ToArray());

        var invalid = Buffer(AudioCaptureSourceKind.Microphone, 48_000, 1, 32, "IeeeFloat",
            BitConverter.GetBytes(float.NaN));
        Assert.Throws<InvalidDataException>(() => RecordingNativeAudioConverter.Convert(
            "manifest-03", AudioCaptureSourceKind.Microphone, [invalid],
            new RecordingAudioConversionPolicy(48_000, 0, RecordingResamplingMode.RejectRateMismatch)));
    }

    [Fact]
    public void LinearInterpolationIsAppliedOnlyWhenExplicitlySelected()
    {
        var buffer = Buffer(AudioCaptureSourceKind.Microphone, 8_000, 1, 16, "Pcm",
            [0x00, 0x00, 0x00, 0x40]);
        Assert.Throws<InvalidOperationException>(() => RecordingNativeAudioConverter.Convert(
            "manifest-04", AudioCaptureSourceKind.Microphone, [buffer],
            new RecordingAudioConversionPolicy(16_000, 0, RecordingResamplingMode.RejectRateMismatch)));

        var result = RecordingNativeAudioConverter.Convert(
            "manifest-04", AudioCaptureSourceKind.Microphone, [buffer],
            new RecordingAudioConversionPolicy(16_000, 0, RecordingResamplingMode.LinearInterpolation));

        Assert.Equal(16_000, result.Signal.SampleRateHz);
        Assert.Equal(4, result.Signal.FrameCount);
        Assert.Equal(new[] { 0f, 0.25f, 0.5f, 0.5f }, result.Signal.Samples.ToArray());
        Assert.Equal("linear-interpolation-v1", result.Policy.ResamplingPolicy);
    }

    [Fact]
    public void RejectsMixedSourcesChangingFormatsAndIncompleteFrames()
    {
        var microphone = Buffer(AudioCaptureSourceKind.Microphone, 48_000, 1, 16, "Pcm", [0, 0]);
        var systemAudio = Buffer(AudioCaptureSourceKind.SystemAudio, 48_000, 1, 16, "Pcm", [0, 0]);
        var changedFormat = Buffer(AudioCaptureSourceKind.Microphone, 44_100, 1, 16, "Pcm", [0, 0]);
        var incomplete = Buffer(AudioCaptureSourceKind.Microphone, 48_000, 2, 16, "Pcm", [0, 0, 0]);
        var policy = new RecordingAudioConversionPolicy(48_000, 0, RecordingResamplingMode.RejectRateMismatch);

        Assert.Throws<ArgumentException>(() => RecordingNativeAudioConverter.Convert(
            "manifest-05", AudioCaptureSourceKind.Microphone, [microphone, systemAudio], policy));
        Assert.Throws<InvalidOperationException>(() => RecordingNativeAudioConverter.Convert(
            "manifest-05", AudioCaptureSourceKind.Microphone, [microphone, changedFormat], policy));
        Assert.Throws<InvalidDataException>(() => RecordingNativeAudioConverter.Convert(
            "manifest-05", AudioCaptureSourceKind.Microphone, [incomplete], policy));
    }

    [Fact]
    public void RejectsUnknownEncodingAndOutOfRangeChannel()
    {
        var unknown = Buffer(AudioCaptureSourceKind.Microphone, 48_000, 1, 16, "Unknown", [0, 0]);
        Assert.Throws<NotSupportedException>(() => RecordingNativeAudioConverter.Convert(
            "manifest-06", AudioCaptureSourceKind.Microphone, [unknown],
            new RecordingAudioConversionPolicy(48_000, 0, RecordingResamplingMode.RejectRateMismatch)));

        var pcm = Buffer(AudioCaptureSourceKind.Microphone, 48_000, 1, 16, "Pcm", [0, 0]);
        Assert.Throws<ArgumentOutOfRangeException>(() => RecordingNativeAudioConverter.Convert(
            "manifest-06", AudioCaptureSourceKind.Microphone, [pcm],
            new RecordingAudioConversionPolicy(48_000, 1, RecordingResamplingMode.RejectRateMismatch)));
    }

    [Fact]
    public void RejectsBuffersCapturedFromDifferentNativeEndpoints()
    {
        var first = Buffer(AudioCaptureSourceKind.Microphone, 48_000, 1, 16, "Pcm", [0, 0], "mic-a");
        var second = Buffer(AudioCaptureSourceKind.Microphone, 48_000, 1, 16, "Pcm", [0, 0], "mic-b");

        Assert.Throws<InvalidOperationException>(() => RecordingNativeAudioConverter.Convert(
            "manifest-endpoints", AudioCaptureSourceKind.Microphone, [first, second],
            new RecordingAudioConversionPolicy(48_000, 0, RecordingResamplingMode.RejectRateMismatch)));
    }

    private static RecordingCapturedAudioBuffer Buffer(
        AudioCaptureSourceKind source, int rate, int channels, int bits, string encoding, byte[] bytes, string? endpointId = null) =>
        new(source, endpointId ?? $"{source}-endpoint", DateTimeOffset.UtcNow,
            new AudioCaptureBufferEventArgs(bytes, rate, channels, bits, encoding));
}
