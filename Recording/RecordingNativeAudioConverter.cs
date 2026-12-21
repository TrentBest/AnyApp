#if WORKSHOP_USE_REPOSITORY_SOURCES
using System.Buffers.Binary;
using System.IO;
using SingularitySFX.Core.Synthesis;
using TheSingularityWorkshop.AnyApp;
using TheSingularityWorkshop.FSM_UserIO;

namespace TheSingularityWorkshop.AnyApp.Recording;

public enum RecordingResamplingMode
{
    RejectRateMismatch = 0,
    LinearInterpolation = 1
}

/// <summary>
/// Explicit host conversion policy for one native source stream. A single channel is selected;
/// the host never silently downmixes a multichannel endpoint.
/// </summary>
public sealed record RecordingAudioConversionPolicy
{
    public RecordingAudioConversionPolicy(int targetSampleRateHz, int selectedChannelIndex, RecordingResamplingMode resamplingMode)
    {
        if (targetSampleRateHz is < 8_000 or > 192_000)
            throw new ArgumentOutOfRangeException(nameof(targetSampleRateHz));
        if (selectedChannelIndex < 0)
            throw new ArgumentOutOfRangeException(nameof(selectedChannelIndex));
        if (!Enum.IsDefined(resamplingMode))
            throw new ArgumentOutOfRangeException(nameof(resamplingMode));
        TargetSampleRateHz = targetSampleRateHz;
        SelectedChannelIndex = selectedChannelIndex;
        ResamplingMode = resamplingMode;
    }

    public int TargetSampleRateHz { get; }
    public int SelectedChannelIndex { get; }
    public RecordingResamplingMode ResamplingMode { get; }
    public string SampleInterpretation => "native-pcm-or-ieeefloat-fullscale-v1";
    public string ChannelPolicy => "select-one-explicit-channel-no-downmix-v1";
    public string ResamplingPolicy => ResamplingMode switch
    {
        RecordingResamplingMode.RejectRateMismatch => "reject-rate-mismatch-v1",
        RecordingResamplingMode.LinearInterpolation => "linear-interpolation-v1",
        _ => throw new InvalidOperationException("Unknown resampling policy.")
    };
}

/// <summary>Converted mono SFX signal plus the exact host policy and native format evidence.</summary>
public sealed record RecordingAudioConversionResult(
    string SessionManifestId,
    AudioCaptureSourceKind Source,
    string EndpointId,
    int NativeSampleRateHz,
    int NativeChannelCount,
    int NativeBitsPerSample,
    string NativeEncoding,
    RecordingAudioConversionPolicy Policy,
    RenderedSignal Signal);

/// <summary>
/// Converts callback buffers from one independent native capture source into an SFX mono signal.
/// It performs no implicit channel mixing, normalization, or format guessing.
/// </summary>
public static class RecordingNativeAudioConverter
{
    public static RecordingAudioConversionResult Convert(
        string sessionManifestId,
        AudioCaptureSourceKind source,
        IReadOnlyList<RecordingCapturedAudioBuffer> buffers,
        RecordingAudioConversionPolicy policy)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(sessionManifestId);
        ArgumentNullException.ThrowIfNull(buffers);
        ArgumentNullException.ThrowIfNull(policy);
        if (!Enum.IsDefined(source))
            throw new ArgumentOutOfRangeException(nameof(source));
        if (buffers.Count == 0)
            throw new ArgumentException("At least one captured buffer is required.", nameof(buffers));

        var first = buffers[0] ?? throw new ArgumentException("Captured buffers cannot contain null entries.", nameof(buffers));
        if (first.Source != source)
            throw new ArgumentException("Every buffer must belong to the explicitly selected source.", nameof(buffers));

        var endpointId = first.EndpointId;
        var nativeRate = first.SampleRateHz;
        var channels = first.ChannelCount;
        var bits = first.BitsPerSample;
        var encoding = first.Encoding;
        if (nativeRate is < 8_000 or > 192_000)
            throw new NotSupportedException($"Native sample rate {nativeRate} Hz is outside the supported range.");
        if (policy.SelectedChannelIndex >= channels)
            throw new ArgumentOutOfRangeException(nameof(policy), "Selected channel does not exist in the native source format.");

        var bytesPerSample = ValidateEncoding(encoding, bits);
        var bytesPerFrame = checked(bytesPerSample * channels);
        var decoded = new List<float>();
        var maximumNativeFrames = checked(nativeRate * (int)SineToneRenderer.MaximumDurationSeconds);

        foreach (var buffer in buffers)
        {
            if (buffer is null)
                throw new ArgumentException("Captured buffers cannot contain null entries.", nameof(buffers));
            if (buffer.Source != source)
                throw new ArgumentException("Captured buffers from different source kinds cannot be merged.", nameof(buffers));
            if (!string.Equals(buffer.EndpointId, endpointId, StringComparison.Ordinal))
                throw new InvalidOperationException("Buffers from different native endpoints cannot be merged.");
            if (buffer.SampleRateHz != nativeRate || buffer.ChannelCount != channels ||
                buffer.BitsPerSample != bits || !string.Equals(buffer.Encoding, encoding, StringComparison.Ordinal))
                throw new InvalidOperationException("Native format changed during capture; split or explicitly reconcile the source before conversion.");

            var bytes = buffer.Payload.Span;
            if (bytes.Length == 0 || bytes.Length % bytesPerFrame != 0)
                throw new InvalidDataException("Native audio buffer is empty or does not contain complete interleaved frames.");

            for (var offset = 0; offset < bytes.Length; offset += bytesPerFrame)
            {
                var sampleOffset = offset + policy.SelectedChannelIndex * bytesPerSample;
                var sample = DecodeSample(bytes.Slice(sampleOffset, bytesPerSample), encoding, bits);
                if (!float.IsFinite(sample))
                    throw new InvalidDataException("Native audio contains a non-finite decoded sample.");
                decoded.Add(sample);
            }

            if (decoded.Count > maximumNativeFrames)
                throw new InvalidDataException("Captured source exceeds the SFX signal duration bound.");
        }

        if (nativeRate != policy.TargetSampleRateHz &&
            policy.ResamplingMode == RecordingResamplingMode.RejectRateMismatch)
            throw new InvalidOperationException("Native and target sample rates differ and the selected policy forbids resampling.");

        var converted = nativeRate == policy.TargetSampleRateHz
            ? decoded.ToArray()
            : ResampleLinear(decoded, nativeRate, policy.TargetSampleRateHz);

        var signal = RenderedSignal.FromSamples(policy.TargetSampleRateHz, converted);
        return new RecordingAudioConversionResult(
            sessionManifestId, source, endpointId, nativeRate, channels, bits, encoding, policy, signal);
    }

    private static int ValidateEncoding(string encoding, int bitsPerSample)
    {
        return encoding switch
        {
            "Pcm" when bitsPerSample is 8 or 16 or 24 or 32 => bitsPerSample / 8,
            "IeeeFloat" when bitsPerSample is 32 or 64 => bitsPerSample / 8,
            _ => throw new NotSupportedException($"Native encoding '{encoding}' at {bitsPerSample} bits is not supported.")
        };
    }

    private static float DecodeSample(ReadOnlySpan<byte> bytes, string encoding, int bitsPerSample)
    {
        if (encoding == "IeeeFloat")
        {
            return bitsPerSample switch
            {
                32 => BitConverter.Int32BitsToSingle(BinaryPrimitives.ReadInt32LittleEndian(bytes)),
                64 => (float)BitConverter.Int64BitsToDouble(BinaryPrimitives.ReadInt64LittleEndian(bytes)),
                _ => throw new NotSupportedException($"IEEE float at {bitsPerSample} bits is not supported.")
            };
        }

        return bitsPerSample switch
        {
            8 => (bytes[0] - 128) / 128f,
            16 => BinaryPrimitives.ReadInt16LittleEndian(bytes) / 32768f,
            24 => DecodePcm24(bytes),
            32 => BinaryPrimitives.ReadInt32LittleEndian(bytes) / 2_147_483_648f,
            _ => throw new NotSupportedException($"PCM at {bitsPerSample} bits is not supported.")
        };
    }

    private static float DecodePcm24(ReadOnlySpan<byte> bytes)
    {
        var value = bytes[0] | (bytes[1] << 8) | (bytes[2] << 16);
        if ((value & 0x0080_0000) != 0)
            value |= unchecked((int)0xFF00_0000);
        return value / 8_388_608f;
    }

    private static float[] ResampleLinear(IReadOnlyList<float> source, int sourceRateHz, int targetRateHz)
    {
        var targetFrameCount = checked((int)Math.Round(
            (double)source.Count * targetRateHz / sourceRateHz,
            MidpointRounding.AwayFromZero));
        var maximumTargetFrames = checked(targetRateHz * (int)SineToneRenderer.MaximumDurationSeconds);
        if (targetFrameCount is < 1 || targetFrameCount > maximumTargetFrames)
            throw new InvalidDataException("Resampled signal exceeds the SFX frame bound.");

        var output = new float[targetFrameCount];
        var sourceFramesPerTargetFrame = (double)sourceRateHz / targetRateHz;
        for (var targetFrame = 0; targetFrame < output.Length; targetFrame++)
        {
            var sourcePosition = targetFrame * sourceFramesPerTargetFrame;
            var leftFrame = Math.Min((int)Math.Floor(sourcePosition), source.Count - 1);
            var rightFrame = Math.Min(leftFrame + 1, source.Count - 1);
            var fraction = sourcePosition - leftFrame;
            var sample = source[leftFrame] + ((source[rightFrame] - source[leftFrame]) * (float)fraction);
            if (!float.IsFinite(sample))
                throw new InvalidDataException($"Resampling produced a non-finite sample at frame {targetFrame}.");
            output[targetFrame] = sample;
        }
        return output;
    }
}
#endif
