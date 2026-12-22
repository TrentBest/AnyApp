#if WORKSHOP_USE_REPOSITORY_SOURCES
using SingularitySFX.Core.Acoustics;
using TheSingularityWorkshop.AnyApp.Recording;
using TheSingularityWorkshop.Physics.Acoustics;
using Xunit;

namespace TheSingularityWorkshop.AnyApp.Tests;

public sealed class RecordingPhysicsPropagationAdapterTests
{
    [Fact]
    public void Calculate_ResolvesPinnedRoomAndReturnsChannelBoundEvidence()
    {
        var request = CreateRequest();
        var evidence = RecordingPhysicsPropagationAdapter.Calculate(
            request, new TestResolver(CreateBinding("studio-frame-v1")));

        Assert.Equal("source-main", evidence.SourceId);
        Assert.Equal("venue-studio", evidence.VenueId);
        Assert.Equal(3, evidence.VenueVersion);
        Assert.Equal("rig-stereo", evidence.MicrophoneRigId);
        Assert.Equal("studio-geometry-r7", evidence.RoomGeometryRevision);
        var channel = Assert.Single(evidence.Channels);
        Assert.Equal("mic-left", channel.MicrophoneId);
        Assert.Equal(2, channel.ChannelIndex);
        Assert.Equal("source-main", channel.SourceId);
        Assert.Equal("mic-left", channel.ListenerId);
        Assert.Equal("studio-room", channel.RoomId);
        Assert.Contains(channel.Taps, tap => tap.PathId == "direct");
        Assert.Equal(64, evidence.EvidenceSha256.Length);
        Assert.Equal(64, evidence.RequestSha256.Length);
    }

    [Fact]
    public void Calculate_FailsClosedWhenResolvedRoomUsesDifferentCoordinateFrame()
    {
        var request = CreateRequest();
        var error = Assert.Throws<InvalidOperationException>(() =>
            RecordingPhysicsPropagationAdapter.Calculate(
                request, new TestResolver(CreateBinding("different-frame"))));

        Assert.Contains("RoomGeometryFrameMismatch", error.Message);
    }

    [Fact]
    public void Calculate_FailsClosedWhenPinnedVenueGeometryIsUnavailable()
    {
        var error = Assert.Throws<InvalidOperationException>(() =>
            RecordingPhysicsPropagationAdapter.Calculate(CreateRequest(), new MissingResolver()));

        Assert.Contains("RoomGeometryUnavailable", error.Message);
    }

    [Fact]
    public void Calculate_FailsClosedWhenSourceIsOutsideResolvedRoom()
    {
        var request = CreateRequest(new AcousticPosition(21d, 5d, 5d));
        var error = Assert.Throws<InvalidOperationException>(() =>
            RecordingPhysicsPropagationAdapter.Calculate(
                request, new TestResolver(CreateBinding("studio-frame-v1"))));

        Assert.Contains("SourceOutsideRoom", error.Message);
    }

    [Fact]
    public void Calculate_FailsClosedWhenSourceAndReceiverAreCoincident()
    {
        var request = CreateRequest(new AcousticPosition(5d, 5d, 5d));
        var error = Assert.Throws<InvalidOperationException>(() =>
            RecordingPhysicsPropagationAdapter.Calculate(
                request, new TestResolver(CreateBinding("studio-frame-v1"))));

        Assert.Contains("CoincidentSourceAndReceiver", error.Message);
    }

    private static AcousticPropagationRequest CreateRequest(AcousticPosition? sourcePosition = null)
    {
        var provenance = new AcousticDataProvenance(
            "AnyApp adapter test fixture", "1", "MIT",
            "Synthetic test geometry only", permitsRedistribution: true, permitsDerivativeWorks: true);
        var frame = new AcousticCoordinateFrame("studio-frame-v1", "metre", "+Z", "right");
        var venue = new AcousticVenueProfile(
            "venue-studio", 3, "Studio Test Room", AcousticFidelity.PhysicsModel, frame, provenance);
        var microphone = new AcousticMicrophone(
            "mic-left", "Test microphone", "omnidirectional",
            new AcousticPosition(5d, 5d, 5d),
            new AcousticPosition(0d, 0d, -1d), 2);
        return new AcousticPropagationRequest(
            "source-main", sourcePosition ?? new AcousticPosition(2d, 5d, 5d),
            84d, 1d, venue, new AcousticMicrophoneRig("rig-stereo", [microphone]));
    }

    private static AcousticRoomBinding CreateBinding(string frameId)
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
            "venue-studio", 3, frameId, "studio-geometry-r7",
            "metre", "+Z", "right", room);
    }

    private sealed class MissingResolver : IAcousticRoomResolver
    {
        public AcousticRoomBinding? Resolve(string venueId, int venueVersion) => null;
    }

    private sealed class TestResolver(AcousticRoomBinding binding) : IAcousticRoomResolver
    {
        public AcousticRoomBinding? Resolve(string venueId, int venueVersion) =>
            binding.VenueId == venueId && binding.VenueVersion == venueVersion ? binding : null;
    }
}
#endif
