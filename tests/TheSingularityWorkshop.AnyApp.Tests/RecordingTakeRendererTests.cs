#if WORKSHOP_USE_REPOSITORY_SOURCES
using SingularitySFX.Core.Acoustics;
using SingularitySFX.Core.Synthesis;
using TheSingularityWorkshop.AnyApp.Recording;
using TheSingularityWorkshop.FSM_UserIO;
using TheSingularityWorkshop.Physics.Acoustics;
using Xunit;

namespace TheSingularityWorkshop.AnyApp.Tests;

public sealed class RecordingTakeRendererTests
{
    [Theory]
    [InlineData(AudioCaptureSourceKind.Microphone, "mic-endpoint")]
    [InlineData(AudioCaptureSourceKind.SystemAudio, "loopback-endpoint")]
    public void Render_ProducesEvidenceBoundTakeForOneIndependentCaptureSource(
        AudioCaptureSourceKind sourceKind, string endpointId)
    {
        var (session, request) = CreateSessionAndRequest();
        var evidence = RecordingPhysicsPropagationAdapter.Calculate(
            request, new TestResolver(CreateBinding()));
        var policy = new RecordingAudioConversionPolicy(
            session.SampleRateHz, 0, RecordingResamplingMode.RejectRateMismatch);
        var signal = RenderedSignal.FromSamples(session.SampleRateHz, new ReadOnlyMemory<float>(new float[] { 0.25f, -0.25f, 0.5f, 0f }));
        var conversion = new RecordingAudioConversionResult(
            session.Id, sourceKind, endpointId, session.SampleRateHz, 1, 32, "IeeeFloat", policy, signal);

        var take = RecordingTakeRenderer.Render(session, request, conversion, evidence);

        Assert.Equal(sourceKind, take.Source);
        Assert.Equal(endpointId, take.EndpointId);
        Assert.Equal(session.Id, take.SessionManifestId);
        Assert.Equal(2, take.RenderedAudio.ChannelCount);
        Assert.Equal(2, take.Manifest.ChannelCount);
        Assert.Equal(evidence.EvidenceSha256, take.PropagationEvidenceSha256);
        Assert.Equal(evidence.EvidenceSha256, take.Manifest.PropagationEvidenceSha256);
        Assert.Equal(64, take.Manifest.SourceSignalSha256.Length);
        Assert.Equal(64, take.Manifest.RenderedAudioSha256.Length);
    }

    [Fact]
    public void Render_RejectsConversionFromDifferentSessionManifest()
    {
        var (session, request) = CreateSessionAndRequest();
        var evidence = RecordingPhysicsPropagationAdapter.Calculate(
            request, new TestResolver(CreateBinding()));
        var conversion = CreateConversion(session, "another-session");

        var error = Assert.Throws<ArgumentException>(() =>
            RecordingTakeRenderer.Render(session, request, conversion, evidence));

        Assert.Contains("different recording-session manifest", error.Message);
    }

    [Fact]
    public void Render_RejectsEvidenceForDifferentReceiverPlacement()
    {
        var (session, request) = CreateSessionAndRequest();
        var evidence = RecordingPhysicsPropagationAdapter.Calculate(
            request, new TestResolver(CreateBinding()));
        var changedRequest = CreateRequest(sourcePosition: new AcousticPosition(3d, 5d, 5d));
        var conversion = CreateConversion(session, session.Id);

        var error = Assert.Throws<ArgumentException>(() =>
            RecordingTakeRenderer.Render(session, changedRequest, conversion, evidence));

        Assert.Contains("different source, venue, frame, or receiver placement", error.Message);
    }

    private static RecordingAudioConversionResult CreateConversion(
        RecordingSessionManifest session, string manifestId)
    {
        var policy = new RecordingAudioConversionPolicy(
            session.SampleRateHz, 0, RecordingResamplingMode.RejectRateMismatch);
        return new RecordingAudioConversionResult(
            manifestId, AudioCaptureSourceKind.Microphone, "mic-endpoint",
            session.SampleRateHz, 1, 32, "IeeeFloat", policy,
            RenderedSignal.FromSamples(session.SampleRateHz, new ReadOnlyMemory<float>(new float[] { 0.1f, 0.2f, -0.1f })));
    }

    private static (RecordingSessionManifest Session, AcousticPropagationRequest Request)
        CreateSessionAndRequest()
    {
        var provenance = new AcousticDataProvenance(
            "AnyApp recording take test", "1", "MIT",
            "Synthetic test fixture only", true, true);
        var frame = new AcousticCoordinateFrame("studio-frame-v1", "metre", "+Z", "right");
        var venue = new AcousticVenueProfile(
            "venue-studio", 3, "Illustrative test room",
            AcousticFidelity.PhysicsModel, frame, provenance);
        var microphones = new AcousticMicrophoneRig("rig-stereo",
        [
            new AcousticMicrophone("mic-left", "test", "omnidirectional",
                new AcousticPosition(5d, 5d, 5d), new AcousticPosition(0d, 0d, -1d), 0),
            new AcousticMicrophone("mic-right", "test", "omnidirectional",
                new AcousticPosition(6d, 5d, 5d), new AcousticPosition(0d, 0d, -1d), 1)
        ]);
        var session = new RecordingSessionManifest(
            "session-recording-test", 1, "score-r1", "performance-r1",
            new Dictionary<string, string> { ["source-main"] = "source-r1" },
            venue, microphones, 48_000, "stereo", 42);
        var request = new AcousticPropagationRequest(
            "source-main", new AcousticPosition(2d, 5d, 5d), 84d, 1d,
            venue, microphones);
        return (session, request);
    }

    private static AcousticPropagationRequest CreateRequest(AcousticPosition sourcePosition)
    {
        var (session, _) = CreateSessionAndRequest();
        return new AcousticPropagationRequest(
            "source-main", sourcePosition, 84d, 1d,
            session.Venue, session.MicrophoneRig);
    }

    private static AcousticRoomBinding CreateBinding()
    {
        var room = new AcousticRoomBox(
            "studio-room",
            new AcousticPosition3(0d, 0d, 0d),
            new AcousticPosition3(20d, 20d, 20d),
            xMinReflectionCoefficient: 0d,
            xMaxReflectionCoefficient: 0d,
            yMinReflectionCoefficient: 0d,
            yMaxReflectionCoefficient: 0d,
            zMinReflectionCoefficient: 0d,
            zMaxReflectionCoefficient: 0d);
        return new AcousticRoomBinding(
            "venue-studio", 3, "studio-frame-v1", "studio-geometry-r7",
            "metre", "+Z", "right", room);
    }

    private sealed class TestResolver(AcousticRoomBinding binding) : IAcousticRoomResolver
    {
        public AcousticRoomBinding? Resolve(string venueId, int venueVersion) =>
            binding.VenueId == venueId && binding.VenueVersion == venueVersion ? binding : null;
    }
}
#endif
