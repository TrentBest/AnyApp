using System.Text.Json;
using TheSingularityWorkshop.FSM_UserIO;
using TheSingularityWorkshop.Experiences.HistoryMuseum;
using Xunit;

namespace TheSingularityWorkshop.AnyApp.Tests;

public sealed class FirstPersonHostControllerTests
{
    [Fact]
    public void MovementAndLookUpdateIndependentObserverFields()
    {
        var controller = new FirstPersonHostController("world", "metre");
        var lease = controller.AcquireSource("keyboard");
        var moved = Apply(controller, "keyboard", lease, Move(1d, 0d), 0.1d);
        Assert.True(moved);
        Assert.Equal(0d, controller.Snapshot.X, 8);
        Assert.Equal(-0.35d, controller.Snapshot.Z, 8);

        var position = controller.Snapshot;
        Assert.True(Apply(controller, "keyboard", lease, Look(90d, -12d), 0d));
        Assert.Equal(position.X, controller.Snapshot.X);
        Assert.Equal(position.Z, controller.Snapshot.Z);
        Assert.Equal(90d, controller.Snapshot.YawDegrees);
        Assert.Equal(-12d, controller.Snapshot.PitchDegrees);
        Assert.Equal(2L, controller.Snapshot.Revision);
    }

    [Fact]
    public void DiagonalMovementDoesNotExceedConfiguredMovementSpeed()
    {
        var controller = new FirstPersonHostController("world", "metre");
        var lease = controller.AcquireSource("keyboard");

        Assert.True(Apply(controller, "keyboard", lease, Move(1d, 1d), 0.1d));

        var distance = Math.Sqrt(
            (controller.Snapshot.X * controller.Snapshot.X) +
            (controller.Snapshot.Z * controller.Snapshot.Z));
        Assert.Equal(0.35d, distance, 8);
    }

    [Fact]
    public void FocusLossInvalidatesOutstandingLeaseAndRequiresReacquisition()
    {
        var controller = new FirstPersonHostController("world", "metre");
        var stale = controller.AcquireSource("keyboard");
        controller.LoseFocus();

        Assert.False(Apply(controller, "keyboard", stale, Move(1d, 0d), 0.1d));
        Assert.Throws<InvalidOperationException>(() => controller.AcquireSource("keyboard"));

        controller.RegainFocus();
        var current = controller.AcquireSource("keyboard");
        Assert.False(Apply(controller, "keyboard", stale, Move(1d, 0d), 0.1d));
        Assert.True(Apply(controller, "keyboard", current, Move(1d, 0d), 0.1d));
    }

    [Fact]
    public void ReacquiringSameSourceMakesPreviousLeaseStale()
    {
        var controller = new FirstPersonHostController("world", "metre");
        var first = controller.AcquireSource("pointer");
        var second = controller.AcquireSource("pointer");

        Assert.NotEqual(first, second);
        Assert.False(Apply(controller, "pointer", first, Look(10d, 0d), 0d));
        Assert.True(Apply(controller, "pointer", second, Look(10d, 0d), 0d));
    }

    [Fact]
    public void RejectsOutOfRangePayloadAndMovementLookCrossContamination()
    {
        var controller = new FirstPersonHostController("world", "metre");
        var lease = controller.AcquireSource("keyboard");

        Assert.Throws<ArgumentOutOfRangeException>(() =>
            controller.TryApply("keyboard", lease, Interaction(FirstPersonHostController.MoveIntent, 2d, 0d, 0d, 0d),
                0.1d, DateTimeOffset.UnixEpoch, out _));
        Assert.Throws<ArgumentException>(() =>
            controller.TryApply("keyboard", lease, Interaction(FirstPersonHostController.MoveIntent, 1d, 0d, 5d, 0d),
                0.1d, DateTimeOffset.UnixEpoch, out _));
        Assert.Throws<ArgumentException>(() =>
            controller.TryApply("keyboard", lease, Interaction(FirstPersonHostController.LookIntent, 1d, 0d, 0d, 0d),
                0d, DateTimeOffset.UnixEpoch, out _));
    }

    [Fact]
    public void LookClampsPitchAndWrapsYaw()
    {
        var controller = new FirstPersonHostController("world", "metre", initialYawDegrees: 170d);
        var lease = controller.AcquireSource("pointer");

        Assert.True(Apply(controller, "pointer", lease, Look(30d, 100d), 0d));

        Assert.Equal(-160d, controller.Snapshot.YawDegrees);
        Assert.Equal(80d, controller.Snapshot.PitchDegrees);
    }

    [Fact]
    public void StaleObservationTimestampCannotReplaceNewerObserverState()
    {
        var controller = new FirstPersonHostController("world", "metre");
        var lease = controller.AcquireSource("pointer");
        Assert.True(controller.TryApply("pointer", lease, Look(10d, 0d), 0d,
            DateTimeOffset.UnixEpoch.AddSeconds(2), out _));

        Assert.Throws<ArgumentOutOfRangeException>(() =>
            controller.TryApply("pointer", lease, Look(10d, 0d), 0d,
                DateTimeOffset.UnixEpoch.AddSeconds(1), out _));
        Assert.Equal(10d, controller.Snapshot.YawDegrees);
        Assert.Equal(1L, controller.Snapshot.Revision);
    }

    [Fact]
    public void CancelledSourceCannotContinueMoving()
    {
        var controller = new FirstPersonHostController("world", "metre");
        var lease = controller.AcquireSource("touch");
        Assert.True(controller.CancelSource("touch", lease));
        Assert.False(Apply(controller, "touch", lease, Move(1d, 0d), 0.1d));
        Assert.Equal(0L, controller.Snapshot.Revision);
    }


    [Fact]
    public void RoomConstraintPreventsWalkingThroughTheGrandHallEnvelope()
    {
        var room = new FirstPersonRoomConstraint(
            minX: 0d, minZ: 0d, maxX: 40d, maxZ: 28d, visitorHalfExtent: 0.3d);
        var controller = new FirstPersonHostController(
            GrandHallSpatialLayout.StableCoordinateFrame, "meters",
            initialX: 39d, initialY: 1.7d, initialZ: 14d,
            initialYawDegrees: 90d, movementConstraint: room);
        var lease = controller.AcquireSource("keyboard");

        Assert.True(Apply(controller, "keyboard", lease, Move(1d, 0d), 0.25d));

        Assert.Equal(39.7d, controller.Snapshot.X, 8);
        Assert.Equal(14d, controller.Snapshot.Z, 8);
        Assert.Equal(1.7d, controller.Snapshot.Y);
        Assert.Equal(1L, controller.Snapshot.Revision);
    }

    [Fact]
    public void RoomConstraintStopsAtPodiumObstacleInsteadOfPassingThroughIt()
    {
        var room = new FirstPersonRoomConstraint(
            minX: 0d, minZ: 0d, maxX: 40d, maxZ: 28d, visitorHalfExtent: 0.3d,
            obstacles: [new FirstPersonObstacle(5d, 2d, 6d, 4d)]);
        var controller = new FirstPersonHostController(
            GrandHallSpatialLayout.StableCoordinateFrame, "meters",
            initialX: 4d, initialY: 1.7d, initialZ: 3d,
            initialYawDegrees: 90d, movementConstraint: room);
        var lease = controller.AcquireSource("keyboard");

        // Simulate sustained input through valid host ticks; the controller deliberately caps
        // each observation interval at 250 ms rather than accepting a synthetic 10-second tick.
        for (var tick = 0; tick < 40; tick++)
            Assert.True(Apply(controller, "keyboard", lease, Move(1d, 0d), 0.25d));

        Assert.Equal(4.7d, controller.Snapshot.X, 8);
        Assert.Equal(3d, controller.Snapshot.Z, 8);
    }


    [Fact]
    public void RoomConstraintPreventsTunnellingThroughAnObstacleOnEitherAxis()
    {
        var room = new FirstPersonRoomConstraint(
            minX: 0d, minZ: 0d, maxX: 40d, maxZ: 28d, visitorHalfExtent: 0.3d,
            obstacles: [new FirstPersonObstacle(5d, 2d, 6d, 4d)]);

        var crossedX = room.Constrain(4d, 3d, 8d, 3d);
        var crossedZ = room.Constrain(5.5d, 0d, 5.5d, 8d);
        var crossedDiagonal = room.Constrain(4d, 0d, 8d, 8d);

        Assert.Equal(4.7d, crossedX.X, 8);
        Assert.Equal(3d, crossedX.Z, 8);
        Assert.Equal(5.5d, crossedZ.X, 8);
        Assert.Equal(1.7d, crossedZ.Z, 8);
        Assert.Equal(4.7d, crossedDiagonal.X, 8);
        Assert.Equal(8d, crossedDiagonal.Z, 8);
    }

    private static bool Apply(
        FirstPersonHostController controller, string source, long lease,
        SemanticInteraction interaction, double elapsed) =>
        controller.TryApply(source, lease, interaction, elapsed, DateTimeOffset.UnixEpoch.AddSeconds(1), out _);

    private static SemanticInteraction Move(double forward, double strafe) =>
        Interaction(FirstPersonHostController.MoveIntent, forward, strafe, 0d, 0d);

    private static SemanticInteraction Look(double yaw, double pitch) =>
        Interaction(FirstPersonHostController.LookIntent, 0d, 0d, yaw, pitch);

    private static SemanticInteraction Interaction(
        string intent, double forward, double strafe, double yaw, double pitch)
    {
        var payload = JsonSerializer.SerializeToUtf8Bytes(new FirstPersonNavigationDelta(forward, strafe, yaw, pitch));
        return new SemanticInteraction(
            new SemanticIntent(intent),
            new InteractionContext(Guid.NewGuid(), ParticipantId: "test"),
            new SemanticObservation("test.input", DateTimeOffset.UnixEpoch, "test-adapter", 0.1d),
            new SemanticExpression("test.navigation", DateTimeOffset.UnixEpoch, "test-adapter"),
            new SemanticPayload("application/json", FirstPersonHostController.NavigationPayloadSchema, payload));
    }
}
