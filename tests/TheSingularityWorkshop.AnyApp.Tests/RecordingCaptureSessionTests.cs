using TheSingularityWorkshop.AnyApp;
using TheSingularityWorkshop.FSM_UserIO;
using TheSingularityWorkshop.FSM_UserIO.WindowsAudio;
using System.IO;
using SingularitySFX.Core.Acoustics;
using Xunit;

namespace TheSingularityWorkshop.AnyApp.Tests;

public sealed class RecordingCaptureSessionTests
{
    [Fact]
    public void ConstructionAndMissingConsentNeverStartAnySource()
    {
        var microphone = new FakeSource(AudioCaptureSourceKind.Microphone);
        using var session = new RecordingCaptureSession(CreateManifest(), [microphone]);

        Assert.Equal(RecordingCaptureSessionState.Created, session.State);
        Assert.Equal(0, microphone.StartCount);
        Assert.Throws<UnauthorizedAccessException>(() => session.Start(
            RecordingCaptureConsent.FromExplicitUserAction(Guid.NewGuid(), DateTimeOffset.UtcNow,
                new RecordingCaptureSourceIdentity(AudioCaptureSourceKind.Microphone, "different-endpoint"))));
        Assert.Equal(0, microphone.StartCount);
        Assert.Equal(RecordingCaptureSessionState.Created, session.State);
    }

    [Fact]
    public void MicrophoneAndSystemLoopbackRemainSeparateManifestBoundStreams()
    {
        var microphone = new FakeSource(AudioCaptureSourceKind.Microphone);
        var loopback = new FakeSource(AudioCaptureSourceKind.SystemAudio);
        using var session = new RecordingCaptureSession(CreateManifest(), [microphone, loopback]);
        var consent = RecordingCaptureConsent.FromExplicitUserAction(
            Guid.NewGuid(), DateTimeOffset.UtcNow,
            new RecordingCaptureSourceIdentity(AudioCaptureSourceKind.Microphone, microphone.EndpointId),
            new RecordingCaptureSourceIdentity(AudioCaptureSourceKind.SystemAudio, loopback.EndpointId));

        session.Start(consent);
        microphone.Emit([1, 2, 3, 4], 48_000, 1, 16, "Pcm");
        loopback.Emit([5, 6, 7, 8, 9, 10, 11, 12], 48_000, 2, 32, "IeeeFloat");

        Assert.Equal("recording-test-01", session.Manifest.Id);
        Assert.Equal(RecordingCaptureSessionState.Capturing, session.State);
        Assert.Single(session.GetBuffers(AudioCaptureSourceKind.Microphone));
        Assert.Single(session.GetBuffers(AudioCaptureSourceKind.SystemAudio));
        Assert.Equal(1, session.GetBuffers(AudioCaptureSourceKind.Microphone)[0].ChannelCount);
        Assert.Equal(16, session.GetBuffers(AudioCaptureSourceKind.Microphone)[0].BitsPerSample);
        Assert.Equal(2, session.GetBuffers(AudioCaptureSourceKind.SystemAudio)[0].ChannelCount);
        Assert.Equal("IeeeFloat", session.GetBuffers(AudioCaptureSourceKind.SystemAudio)[0].Encoding);

        session.Stop();
        Assert.Equal(RecordingCaptureSessionState.Stopped, session.State);
        Assert.Equal(1, microphone.StopCount);
        Assert.Equal(1, loopback.StopCount);
    }

    [Fact]
    public void PartialSourceStartFailureRollsBackPreviouslyStartedSources()
    {
        var microphone = new FakeSource(AudioCaptureSourceKind.Microphone);
        var loopback = new FakeSource(AudioCaptureSourceKind.SystemAudio, failStart: true);
        using var session = new RecordingCaptureSession(CreateManifest(), [microphone, loopback]);
        var consent = RecordingCaptureConsent.FromExplicitUserAction(
            Guid.NewGuid(), DateTimeOffset.UtcNow,
            new RecordingCaptureSourceIdentity(AudioCaptureSourceKind.Microphone, microphone.EndpointId),
            new RecordingCaptureSourceIdentity(AudioCaptureSourceKind.SystemAudio, loopback.EndpointId));

        Assert.Throws<InvalidOperationException>(() => session.Start(consent));
        Assert.Equal(1, microphone.StartCount);
        Assert.Equal(1, microphone.StopCount);
        Assert.Equal(RecordingCaptureSessionState.Failed, session.State);
    }

    [Fact]
    public void CancellationBeforeAcquisitionDoesNotStartAnySource()
    {
        var microphone = new FakeSource(AudioCaptureSourceKind.Microphone);
        using var session = new RecordingCaptureSession(CreateManifest(), [microphone]);
        using var cancellation = new CancellationTokenSource();
        cancellation.Cancel();
        var consent = RecordingCaptureConsent.FromExplicitUserAction(
            Guid.NewGuid(), DateTimeOffset.UtcNow, new RecordingCaptureSourceIdentity(AudioCaptureSourceKind.Microphone, microphone.EndpointId));

        Assert.Throws<OperationCanceledException>(() => session.Start(consent, cancellation.Token));
        Assert.Equal(0, microphone.StartCount);
        Assert.Equal(RecordingCaptureSessionState.Created, session.State);
    }

    [Fact]
    public void StopFailureRetainsSourceForRetry()
    {
        var microphone = new FakeSource(AudioCaptureSourceKind.Microphone, failStopCount: 1);
        using var session = new RecordingCaptureSession(CreateManifest(), [microphone]);
        var consent = RecordingCaptureConsent.FromExplicitUserAction(
            Guid.NewGuid(), DateTimeOffset.UtcNow, new RecordingCaptureSourceIdentity(AudioCaptureSourceKind.Microphone, microphone.EndpointId));
        session.Start(consent);

        Assert.Throws<AggregateException>(session.Stop);
        Assert.Equal(RecordingCaptureSessionState.StopFailed, session.State);
        session.Stop();
        Assert.Equal(RecordingCaptureSessionState.Stopped, session.State);
        Assert.Equal(2, microphone.StopCount);
    }

    [Fact]
    public void CaptureRetentionLimitStopsAcceptingAdditionalBuffers()
    {
        var microphone = new FakeSource(AudioCaptureSourceKind.Microphone);
        using var session = new RecordingCaptureSession(CreateManifest(), [microphone], maximumCapturedBytes: 4);
        var consent = RecordingCaptureConsent.FromExplicitUserAction(
            Guid.NewGuid(), DateTimeOffset.UtcNow, new RecordingCaptureSourceIdentity(AudioCaptureSourceKind.Microphone, microphone.EndpointId));
        session.Start(consent);

        microphone.Emit([1, 2, 3, 4], 48_000, 1, 16, "Pcm");
        microphone.Emit([5, 6], 48_000, 1, 16, "Pcm");

        Assert.Equal(1, session.GetBufferCount(AudioCaptureSourceKind.Microphone));
        Assert.Equal(4, session.CapturedByteCount);
        Assert.IsType<InvalidDataException>(session.Failure);
        Assert.Equal(RecordingCaptureSessionState.Capturing, session.State);
        session.Stop();
        Assert.Equal(RecordingCaptureSessionState.Stopped, session.State);
    }

    private static RecordingSessionManifest CreateManifest()
    {
        var provenance = new AcousticDataProvenance(
            "AnyApp test fixture", "1", "MIT", "Test-only synthetic recording metadata",
            permitsRedistribution: true, permitsDerivativeWorks: true);
        var frame = new AcousticCoordinateFrame("world", "metre", "+Y", "right");
        var venue = new AcousticVenueProfile(
            "recording-test-room", 1, "Recording Test Room", AcousticFidelity.Illustrative,
            frame, provenance);
        var microphone = new AcousticMicrophone(
            "mic-1", "Test microphone", "omnidirectional",
            new AcousticPosition(0, 1.5, 0), new AcousticPosition(0, 0, -1), 0);
        var rig = new AcousticMicrophoneRig("test-rig", [microphone]);
        return new RecordingSessionManifest(
            "recording-test-01", 1, "score-r1", "performance-r1",
            new Dictionary<string, string> { ["test-source"] = "revision-1" },
            venue, rig, 48_000, "mono", deterministicSeed: 1);
    }

    private sealed class FakeSource(
        AudioCaptureSourceKind kind,
        string endpointId = "fake-endpoint",
        bool failStart = false,
        int failStopCount = 0) : IRecordingCaptureSource
    {
        private int _remainingStopFailures = failStopCount;

        public AudioCaptureSourceKind Kind { get; } = kind;
        public string EndpointId { get; } = endpointId;
        public int StartCount { get; private set; }
        public int StopCount { get; private set; }
        public event EventHandler<AudioCaptureBufferEventArgs>? AudioDataAvailable;

        public AudioCaptureSourceStatus Start()
        {
            StartCount++;
            if (failStart)
                throw new InvalidOperationException("Synthetic source start failure.");
            return new AudioCaptureSourceStatus(kind, AudioCaptureSourceState.Capturing);
        }

        public void Stop()
        {
            StopCount++;
            if (_remainingStopFailures-- > 0)
                throw new TimeoutException("Synthetic stop timeout.");
        }

        public void Emit(byte[] buffer, int sampleRate, int channels, int bits, string encoding) =>
            AudioDataAvailable?.Invoke(this, new AudioCaptureBufferEventArgs(buffer, sampleRate, channels, bits, encoding));

        public void Dispose() { }
    }
}
