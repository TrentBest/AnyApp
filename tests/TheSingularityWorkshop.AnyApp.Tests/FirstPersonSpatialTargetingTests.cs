using System.Numerics;
using Xunit;

namespace TheSingularityWorkshop.AnyApp.Tests;

public sealed class FirstPersonSpatialTargetingTests
{
    private static FirstPersonObserverSnapshot Visitor(double x = 0d, double y = 1.7d, double z = 0d,
        double yaw = 0d, double pitch = 0d) =>
        new(x, y, z, yaw, pitch, "history-museum.grand-hall.local-right-handed",
            "meters", 4, DateTimeOffset.UnixEpoch);

    [Fact]
    public void TryTargetReturnsNearestWorldSurfaceAlongTheObserverRay()
    {
        var targets = new[]
        {
            Target("surface.far", "podium.far", -8f, -7f),
            Target("surface.near", "podium.near", -4f, -3f)
        };

        var found = FirstPersonSpatialTargeting.TryTarget(
            Visitor(), targets, 10d, out var hit);

        Assert.True(found);
        Assert.NotNull(hit);
        Assert.Equal("surface.near", hit.SurfaceId);
        Assert.Equal("podium.near", hit.TargetId);
        Assert.Equal(3d, hit.Distance, 5);
        Assert.Equal(new Vector3(0f, 1.7f, -3f), hit.WorldPosition);
    }

    [Fact]
    public void TryTargetHonorsObserverYawAndMaximumReach()
    {
        var target = new FirstPersonWorldTarget(
            "history-museum.grand-hall.local-right-handed", "meters",
            "museum.surface.castle-sieges",
            "museum.podium.castle-sieges",
            new Vector3(2f, 1f, -0.5f),
            new Vector3(3f, 2f, 0.5f));

        Assert.True(FirstPersonSpatialTargeting.TryTarget(
            Visitor(yaw: 90d), [target], 5d, out var hit));
        Assert.Equal("museum.podium.castle-sieges", hit!.TargetId);

        Assert.False(FirstPersonSpatialTargeting.TryTarget(
            Visitor(yaw: 90d), [target], 1d, out var tooFar));
        Assert.Null(tooFar);
    }

    [Fact]
    public void TryTargetRejectsTargetsOutsideTheLookRay()
    {
        var target = new FirstPersonWorldTarget(
            "history-museum.grand-hall.local-right-handed", "meters",
            "surface.off-axis", "target.off-axis",
            new Vector3(2f, 1f, -4f), new Vector3(3f, 2f, -3f));

        Assert.False(FirstPersonSpatialTargeting.TryTarget(
            Visitor(), [target], 10d, out var hit));
        Assert.Null(hit);
    }

    [Fact]
    public void TryTargetRejectsInvalidWorldTargetBounds()
    {
        var invalid = new FirstPersonWorldTarget(
            "history-museum.grand-hall.local-right-handed", "meters",
            "surface.invalid", "target.invalid",
            new Vector3(1f, 1f, 1f), new Vector3(0f, 2f, 2f));

        Assert.Throws<ArgumentException>(() =>
            FirstPersonSpatialTargeting.TryTarget(Visitor(), [invalid], 10d, out _));
    }


    [Fact]
    public void TryTargetRejectsAWorldTargetFromAnotherCoordinateFrameOrUnit()
    {
        var target = new FirstPersonWorldTarget(
            "another-world", "meters", "surface.other-world", "target.other-world",
            new Vector3(-0.5f, 1f, -4f), new Vector3(0.5f, 2f, -3f));

        Assert.Throws<InvalidOperationException>(() =>
            FirstPersonSpatialTargeting.TryTarget(Visitor(), [target], 10d, out _));
    }


    [Fact]
    public void TryTargetRejectsObserverPoseOutsideHostControllerLimits()
    {
        var invalid = Visitor(pitch: 90d);
        Assert.Throws<ArgumentOutOfRangeException>(() =>
            FirstPersonSpatialTargeting.TryTarget(invalid, [Target("surface", "target", -4f, -3f)], 10d, out _));
    }

    private static FirstPersonWorldTarget Target(string surface, string target, float minZ, float maxZ) =>
        new("history-museum.grand-hall.local-right-handed", "meters", surface, target,
            new Vector3(-0.5f, 1f, minZ), new Vector3(0.5f, 2f, maxZ));
}
