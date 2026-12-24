using System.Numerics;
using Xunit;

namespace TheSingularityWorkshop.AnyApp.Tests;

public sealed class FirstPersonObserverRenderFrameAdapterTests
{
    [Fact]
    public void FrameUsesExactHostPoseAndPreservesSourceAndObserverProvenance()
    {
        var observer = new FirstPersonObserverSnapshot(
            12.5, 3, -8.25, 90, 0, "world-east-north-up", "metre",
            17, DateTimeOffset.Parse("2026-12-23T18:00:00Z"));

        var frame = FirstPersonObserverRenderFrameAdapter.Create(
            "player-1",
            observer,
            "walkabout-scene",
            42,
            Array.Empty<TheSingularityWorkshop.Renderer.RenderDrawCommand>(),
            Matrix4x4.Identity,
            "walkabout-scene:42");

        Assert.Equal(new Vector3(12.5f, 3f, -8.25f), frame.View.ObserverPosition);
        Assert.Equal("walkabout-scene", frame.SourceId);
        Assert.Equal(42L, frame.SourceRevision);
        Assert.Equal("walkabout-scene:42", frame.SourceRevisionId);
        Assert.Equal("player-1", frame.ObserverId);
        Assert.Equal(17L, frame.ObserverRevision);
        Assert.Equal("world-east-north-up", frame.CoordinateFrame);
        Assert.Equal("metre", frame.SpatialUnit);

        // Yaw 90° faces +X under the host controller's movement convention.
        var oneUnitAhead = Vector3.Transform(
            new Vector3(13.5f, 3f, -8.25f),
            frame.View.View);
        Assert.Equal(0f, oneUnitAhead.X, 4);
        Assert.Equal(0f, oneUnitAhead.Y, 4);
        Assert.Equal(-1f, oneUnitAhead.Z, 4);
    }

    [Fact]
    public void AdapterRejectsNonFiniteOrUnrepresentableHostCoordinates()
    {
        var invalid = new FirstPersonObserverSnapshot(
            double.PositiveInfinity, 0, 0, 0, 0, "world", "metre",
            1, DateTimeOffset.UnixEpoch);

        Assert.Throws<ArgumentOutOfRangeException>(() =>
            FirstPersonObserverRenderFrameAdapter.Create(
                "player", invalid, "scene", 1,
                Array.Empty<TheSingularityWorkshop.Renderer.RenderDrawCommand>(),
                Matrix4x4.Identity));
    }

    [Fact]
    public void AdapterRejectsUnnormalizedYawBeforeMatrixConversion()
    {
        var observer = new FirstPersonObserverSnapshot(
            0, 0, 0, 1e300, 0, "world", "metre", 0, DateTimeOffset.UnixEpoch);

        Assert.Throws<ArgumentOutOfRangeException>(() =>
            FirstPersonObserverRenderFrameAdapter.Create(
                "player", observer, "scene", 1,
                Array.Empty<TheSingularityWorkshop.Renderer.RenderDrawCommand>(),
                Matrix4x4.Identity));
    }

    [Fact]
    public void AdapterRejectsDefaultProjectionInsteadOfInventingBackendClipConventions()
    {
        var observer = new FirstPersonObserverSnapshot(
            0, 0, 0, 0, 0, "world", "metre", 0, DateTimeOffset.UnixEpoch);

        Assert.Throws<ArgumentOutOfRangeException>(() =>
            FirstPersonObserverRenderFrameAdapter.Create(
                "player", observer, "scene", 1,
                Array.Empty<TheSingularityWorkshop.Renderer.RenderDrawCommand>(),
                default));
    }
}
