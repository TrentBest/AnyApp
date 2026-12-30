using System.Numerics;
using TheSingularityWorkshop.Renderer;
using Xunit;

namespace TheSingularityWorkshop.AnyApp.Tests;

public sealed class FirstPersonRenderSceneFrameAdapterTests
{
    [Fact]
    public void FrameCarriesOneLeasedSceneSnapshotAndExactObserverRevision()
    {
        var snapshot = new RenderSceneSnapshot(
            "experience.forge",
            23,
            "world-east-north-up",
            "metre",
            Array.Empty<RenderSceneEntity>(),
            Array.Empty<RenderSceneResource>(),
            sourceRevisionId: "forge-layout:23");
        var lease = new FirstPersonRenderSceneSourceLease(new FixedSceneSource(snapshot));
        var observer = new FirstPersonObserverSnapshot(
            12.5, 3, -8.25, 90, 0, "world-east-north-up", "metre",
            17, DateTimeOffset.Parse("2026-12-23T18:00:00Z"));

        var frame = FirstPersonRenderSceneFrameAdapter.Create(
            lease, "player-1", observer, Matrix4x4.Identity);

        Assert.Equal("experience.forge", frame.SourceId);
        Assert.Equal(23L, frame.SourceRevision);
        Assert.Equal("forge-layout:23", frame.SourceRevisionId);
        Assert.Equal("player-1", frame.ObserverId);
        Assert.Equal(17L, frame.ObserverRevision);
        Assert.Equal("world-east-north-up", frame.CoordinateFrame);
        Assert.Equal("metre", frame.SpatialUnit);
        Assert.Equal(new Vector3(12.5f, 3f, -8.25f), frame.View.ObserverPosition);
    }

    [Fact]
    public void FrameAdapterRejectsInvalidObserverBeforePublishingAFrame()
    {
        var snapshot = new RenderSceneSnapshot(
            "experience.forge", 1, "world", "metre",
            Array.Empty<RenderSceneEntity>(), Array.Empty<RenderSceneResource>());
        var lease = new FirstPersonRenderSceneSourceLease(new FixedSceneSource(snapshot));
        var invalidObserver = new FirstPersonObserverSnapshot(
            double.NaN, 0, 0, 0, 0, "world", "metre", 1, DateTimeOffset.UnixEpoch);

        Assert.Throws<ArgumentOutOfRangeException>(() =>
            FirstPersonRenderSceneFrameAdapter.Create(
                lease, "player-1", invalidObserver, Matrix4x4.Identity));
    }

    private sealed class FixedSceneSource(RenderSceneSnapshot snapshot) : IFirstPersonRenderSceneSource
    {
        public RenderSceneSnapshot Capture() => snapshot;
    }
}
