using TheSingularityWorkshop.FSM_UserIO;
using TheSingularityWorkshop.AnyApp;
using Xunit;

namespace TheSingularityWorkshop.AnyApp.Tests;

public sealed class FirstPersonObserverTransitionTests
{
    private static FirstPersonObserverTransitionRequest Request(
        FirstPersonObserverSnapshot snapshot,
        string transitionId = "gm-arrival",
        string destinationId = "presence-chamber",
        double x = 12,
        double y = 1.6,
        double z = -8,
        DateTimeOffset? requestedAt = null,
        string coordinateFrame = "world",
        string spatialUnit = "meter") =>
        new(transitionId, destinationId, snapshot.Revision,
            x, y, z, 90, 5, coordinateFrame, spatialUnit,
            requestedAt ?? snapshot.UpdatedAt.AddSeconds(1));

    [Fact]
    public void TryTransition_AppliesResolvedPoseAndReturnsRecoveryReceipt()
    {
        var controller = new FirstPersonHostController("world", "meter");
        var before = controller.Snapshot;

        var accepted = controller.TryTransition(Request(before), out var receipt);

        Assert.True(accepted);
        Assert.NotNull(receipt);
        Assert.Equal(before, receipt!.Before);
        Assert.Equal(12, controller.Snapshot.X);
        Assert.Equal(1.6, controller.Snapshot.Y);
        Assert.Equal(-8, controller.Snapshot.Z);
        Assert.Equal(90, controller.Snapshot.YawDegrees);
        Assert.Equal(before.Revision + 1, controller.Snapshot.Revision);
        Assert.Equal("presence-chamber", receipt.DestinationId);
    }

    [Fact]
    public void TryTransition_RejectsStaleObserverRevisionWithoutMutation()
    {
        var controller = new FirstPersonHostController("world", "meter");
        var before = controller.Snapshot;
        var stale = Request(before) with { ExpectedObserverRevision = before.Revision + 1 };

        Assert.False(controller.TryTransition(stale, out var receipt));
        Assert.Null(receipt);
        Assert.Equal(before, controller.Snapshot);
    }

    [Fact]
    public void TryTransition_RejectsCoordinateFrameOrUnitMismatch()
    {
        var controller = new FirstPersonHostController("world", "meter");
        var before = controller.Snapshot;

        Assert.False(controller.TryTransition(
            Request(before) with { CoordinateFrame = "local-room" }, out _));
        Assert.False(controller.TryTransition(
            Request(before) with { SpatialUnit = "feet" }, out _));
        Assert.Equal(before, controller.Snapshot);
    }

    [Fact]
    public void TryTransition_InvalidatesInputLeasesAndBlocksInputUntilCompleted()
    {
        var controller = new FirstPersonHostController("world", "meter");
        var lease = controller.AcquireSource("keyboard");
        var before = controller.Snapshot;

        Assert.True(controller.TryTransition(Request(before), out var receipt));
        var payload = System.Text.Json.JsonSerializer.SerializeToUtf8Bytes(
            new FirstPersonNavigationDelta(1, 0, 0, 0));
        var interaction = new SemanticInteraction(
            new SemanticIntent(FirstPersonHostController.MoveIntent),
            new InteractionContext(Guid.NewGuid(), ParticipantId: "test"),
            new SemanticObservation("test.input", before.UpdatedAt, "test-adapter", 0.1d),
            new SemanticExpression("test.navigation", before.UpdatedAt, "test-adapter"),
            new SemanticPayload("application/json", FirstPersonHostController.NavigationPayloadSchema, payload));
        Assert.False(controller.TryApply("keyboard", lease, interaction, 0.1,
            before.UpdatedAt.AddSeconds(2), out _));
        Assert.Throws<InvalidOperationException>(() => controller.AcquireSource("keyboard"));

        Assert.True(controller.TryCompleteTransition(receipt!.TransitionId, receipt.After.Revision));
        var nextLease = controller.AcquireSource("keyboard");
        Assert.NotEqual(lease, nextLease);
    }

    [Fact]
    public void TryRecoverTransition_RestoresPriorPoseAndAdvancesRevision()
    {
        var controller = new FirstPersonHostController("world", "meter");
        var before = controller.Snapshot;
        Assert.True(controller.TryTransition(Request(before), out var receipt));

        var recoveredAt = receipt!.After.UpdatedAt.AddSeconds(1);
        Assert.True(controller.TryRecoverTransition(
            receipt.TransitionId, receipt.After.Revision, recoveredAt, out var recovered));

        Assert.Equal(before.X, recovered.X);
        Assert.Equal(before.Y, recovered.Y);
        Assert.Equal(before.Z, recovered.Z);
        Assert.Equal(before.YawDegrees, recovered.YawDegrees);
        Assert.Equal(before.PitchDegrees, recovered.PitchDegrees);
        Assert.Equal(receipt.After.Revision + 1, recovered.Revision);
        Assert.Equal(recoveredAt, recovered.UpdatedAt);
        Assert.False(controller.TryRecoverTransition(
            receipt.TransitionId, recovered.Revision, recoveredAt.AddSeconds(1), out _));
    }

    [Fact]
    public void TryTransition_RejectsDuplicatePendingTransitionAndRequiresExplicitResolution()
    {
        var controller = new FirstPersonHostController("world", "meter");
        var before = controller.Snapshot;
        Assert.True(controller.TryTransition(Request(before), out var receipt));

        Assert.False(controller.TryTransition(
            Request(controller.Snapshot, transitionId: "second", destinationId: "elsewhere"), out _));
        Assert.False(controller.TryCompleteTransition("wrong-id", receipt!.After.Revision));
        Assert.True(controller.TryCompleteTransition(receipt.TransitionId, receipt.After.Revision));
        Assert.True(controller.TryTransition(
            Request(controller.Snapshot, transitionId: "second", destinationId: "elsewhere"), out _));
    }

    [Fact]
    public void TryRecoverTransition_RejectsTimeRegressionWithoutChangingPose()
    {
        var controller = new FirstPersonHostController("world", "meter");
        var before = controller.Snapshot;
        Assert.True(controller.TryTransition(Request(before), out var receipt));
        var after = controller.Snapshot;

        Assert.False(controller.TryRecoverTransition(
            receipt!.TransitionId, after.Revision, after.UpdatedAt.AddTicks(-1), out var result));
        Assert.Equal(after, result);
    }
    [Fact]
    public void TryTransition_NormalizesYawAndRejectsInvalidPitch()
    {
        var controller = new FirstPersonHostController("world", "meter");
        var before = controller.Snapshot;

        Assert.Throws<ArgumentOutOfRangeException>(() =>
            controller.TryTransition(Request(before) with { PitchDegrees = 81 }, out _));
        Assert.Equal(before, controller.Snapshot);

        Assert.True(controller.TryTransition(
            Request(before) with { YawDegrees = 450 }, out var receipt));
        Assert.Equal(90, receipt!.After.YawDegrees);
    }

    [Fact]
    public void TryTransition_RejectsNonFiniteDestinationCoordinates()
    {
        var controller = new FirstPersonHostController("world", "meter");
        var before = controller.Snapshot;

        Assert.Throws<ArgumentOutOfRangeException>(() =>
            controller.TryTransition(Request(before) with { X = double.NaN }, out _));
        Assert.Equal(before, controller.Snapshot);
    }
}
