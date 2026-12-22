#if WORKSHOP_USE_REPOSITORY_SOURCES
using System.IO;
using SingularitySFX.Core.Acoustics;
using TheSingularityWorkshop.Physics.Acoustics;

namespace TheSingularityWorkshop.AnyApp.Recording;

/// <summary>
/// Host-owned adapter between the SFX placement contract and the Physics v1 solver.
/// Physics remains independent of SFX; the host resolves the exact room revision and
/// translates the returned sparse paths into SFX evidence.
/// </summary>
public static class RecordingPhysicsPropagationAdapter
{
    public static AcousticPropagationEvidence Calculate(
        AcousticPropagationRequest request,
        IAcousticRoomResolver roomResolver)
    {
        ArgumentNullException.ThrowIfNull(request);
        ArgumentNullException.ThrowIfNull(roomResolver);

        var frame = request.CoordinateFrame;
        var receivers = request.Receivers.Select(receiver =>
            new AcousticPropagationReceiverInput(
                receiver.MicrophoneId,
                ToPhysics(receiver.Position),
                ToPhysics(receiver.Forward),
                receiver.ChannelIndex)).ToArray();

        var result = AcousticPropagationContractV1.Calculate(
            request.ContractVersion,
            request.SourceId,
            ToPhysics(request.SourcePosition),
            request.SourceReferenceLevelDbSpl,
            request.SourceReferenceDistanceMeters,
            request.VenueId,
            request.VenueVersion,
            frame.Id,
            frame.LengthUnit,
            frame.UpAxis,
            frame.Handedness,
            request.MicrophoneRigId,
            receivers,
            request.SpeedOfSoundMetersPerSecond,
            roomResolver);

        if (!result.Succeeded)
            throw new InvalidOperationException(
                $"Physics propagation failed ({result.Failure}): {result.Message}");

        if (!string.Equals(result.SourceId, request.SourceId, StringComparison.Ordinal) ||
            !string.Equals(result.VenueId, request.VenueId, StringComparison.Ordinal) ||
            result.VenueVersion != request.VenueVersion ||
            !string.Equals(result.MicrophoneRigId, request.MicrophoneRigId, StringComparison.Ordinal) ||
            string.IsNullOrWhiteSpace(result.RoomGeometryRevision))
            throw new InvalidDataException("Physics returned propagation identity that does not match the requested session placement.");

        var channels = result.Channels.Select(channel =>
            new AcousticPropagationChannelEvidence(
                channel.MicrophoneId,
                channel.ChannelIndex,
                channel.Response.SourceId,
                channel.Response.ListenerId,
                channel.Response.RoomId,
                channel.Response.SpeedOfSoundMetersPerSecond,
                channel.Response.Taps.Select(tap =>
                    new AcousticPropagationTapEvidence(
                        tap.PathId,
                        tap.PathLengthMeters,
                        tap.DelaySeconds,
                        tap.PressureGain)).ToArray())).ToArray();

        return new AcousticPropagationEvidence(
            request,
            result.SolverId,
            result.SolverRevision,
            result.RoomGeometryRevision,
            channels);
    }

    private static AcousticPosition3 ToPhysics(AcousticPosition position) =>
        new(position.X, position.Y, position.Z);
}
#endif
