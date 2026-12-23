#if WORKSHOP_USE_REPOSITORY_SOURCES
using SingularitySFX.Core.Acoustics;
using SingularitySFX.Core.Synthesis;
using TheSingularityWorkshop.FSM_UserIO;

namespace TheSingularityWorkshop.AnyApp.Recording;

/// <summary>
/// One in-memory rendered take from exactly one native capture source.
/// Microphone and system-audio streams are deliberately rendered as separate takes;
/// this boundary never mixes or concatenates them.
/// </summary>
public sealed record RecordingRenderedTake(
    AudioCaptureSourceKind Source,
    string EndpointId,
    string SessionManifestId,
    RenderedSignal SourceSignal,
    MultiChannelRenderedSignal RenderedAudio,
    RenderedTakeManifest Manifest,
    string PropagationEvidenceSha256)
{
    public int NativeSampleRateHz { get; init; }
    public int NativeChannelCount { get; init; }
    public int NativeBitsPerSample { get; init; }
    public string NativeEncoding { get; init; } = string.Empty;
    public RecordingAudioConversionPolicy ConversionPolicy { get; init; } = null!;
}

/// <summary>
/// Host orchestration from one explicitly converted capture source through the
/// request-aware SFX renderer. SFX owns convolution and take reproducibility metadata;
/// AnyApp owns source/session identity and prevents cross-source mixing.
/// </summary>
public static class RecordingTakeRenderer
{
    private static readonly MultiReceiverConvolutionRenderer Renderer = new();

    public static RecordingRenderedTake Render(
        RecordingSessionManifest session,
        AcousticPropagationRequest request,
        RecordingAudioConversionResult conversion,
        AcousticPropagationEvidence propagationEvidence)
    {
        ArgumentNullException.ThrowIfNull(session);
        ArgumentNullException.ThrowIfNull(request);
        ArgumentNullException.ThrowIfNull(conversion);
        ArgumentNullException.ThrowIfNull(propagationEvidence);

        if (!string.Equals(conversion.SessionManifestId, session.Id, StringComparison.Ordinal))
            throw new ArgumentException("Converted audio belongs to a different recording-session manifest.", nameof(conversion));
        if (conversion.Signal.SampleRateHz != session.SampleRateHz ||
            conversion.Policy.TargetSampleRateHz != session.SampleRateHz)
            throw new ArgumentException("Converted audio must use the recording session sample rate.", nameof(conversion));
        if (string.IsNullOrWhiteSpace(conversion.EndpointId))
            throw new ArgumentException("Converted audio must retain its native endpoint identity.", nameof(conversion));

        var rendered = Renderer.Render(request, conversion.Signal, propagationEvidence);
        var manifest = new RenderedTakeManifest(
            session, request, conversion.Signal, rendered, propagationEvidence);

        return new RecordingRenderedTake(
            conversion.Source,
            conversion.EndpointId,
            session.Id,
            conversion.Signal,
            rendered,
            manifest,
            propagationEvidence.EvidenceSha256)
        {
            NativeSampleRateHz = conversion.NativeSampleRateHz,
            NativeChannelCount = conversion.NativeChannelCount,
            NativeBitsPerSample = conversion.NativeBitsPerSample,
            NativeEncoding = conversion.NativeEncoding,
            ConversionPolicy = conversion.Policy
        };
    }
}
#endif
