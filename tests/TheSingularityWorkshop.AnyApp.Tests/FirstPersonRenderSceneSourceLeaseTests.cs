using TheSingularityWorkshop.Renderer;
using Xunit;

namespace TheSingularityWorkshop.AnyApp.Tests;

public sealed class FirstPersonRenderSceneSourceLeaseTests
{
    [Fact]
    public void CaptureAcceptsStableSourceAndMonotonicImmutableSnapshots()
    {
        var first = CreateSnapshot("experience.forge", 1);
        var second = CreateSnapshot("experience.forge", 2);
        var source = new MutableSceneSource(first);
        var lease = new FirstPersonRenderSceneSourceLease(source);

        Assert.Same(first, lease.Capture());
        Assert.Same(first, lease.Capture());

        source.Snapshot = second;
        Assert.Same(second, lease.Capture());
    }

    [Fact]
    public void CaptureRejectsRevisionRegression()
    {
        var source = new MutableSceneSource(CreateSnapshot("experience.forge", 2));
        var lease = new FirstPersonRenderSceneSourceLease(source);
        lease.Capture();

        source.Snapshot = CreateSnapshot("experience.forge", 1);

        var error = Assert.Throws<InvalidOperationException>(() => lease.Capture());
        Assert.Contains("revision regressed", error.Message, StringComparison.Ordinal);
    }

    [Fact]
    public void CaptureRejectsChangedPayloadAtTheSameRevision()
    {
        var source = new MutableSceneSource(CreateSnapshot("experience.forge", 4));
        var lease = new FirstPersonRenderSceneSourceLease(source);
        lease.Capture();

        source.Snapshot = CreateSnapshot("experience.forge", 4);

        var error = Assert.Throws<InvalidOperationException>(() => lease.Capture());
        Assert.Contains("without advancing revision", error.Message, StringComparison.Ordinal);
    }

    [Fact]
    public void CaptureRejectsSourceIdentityChanges()
    {
        var source = new MutableSceneSource(CreateSnapshot("experience.forge", 1));
        var lease = new FirstPersonRenderSceneSourceLease(source);
        lease.Capture();

        source.Snapshot = CreateSnapshot("experience.gallery", 2);

        var error = Assert.Throws<InvalidOperationException>(() => lease.Capture());
        Assert.Contains("changed identity", error.Message, StringComparison.Ordinal);
    }

    [Fact]
    public void CaptureRejectsNullSnapshot()
    {
        var source = new MutableSceneSource(CreateSnapshot("experience.forge", 1));
        var lease = new FirstPersonRenderSceneSourceLease(source);
        lease.Capture();

        source.Snapshot = null!;

        Assert.Throws<InvalidOperationException>(() => lease.Capture());
    }

    private static RenderSceneSnapshot CreateSnapshot(string sourceId, long revision) =>
        new(
            sourceId,
            revision,
            coordinateFrame: "world",
            spatialUnit: "metres",
            entities: Array.Empty<RenderSceneEntity>(),
            resources: Array.Empty<RenderSceneResource>(),
            sourceRevisionId: $"revision-{revision}");

    private sealed class MutableSceneSource(RenderSceneSnapshot snapshot) : IRenderSceneSnapshotSource
    {
        public RenderSceneSnapshot Snapshot { get; set; } = snapshot;

        public RenderSceneSnapshot CaptureSnapshot() => Snapshot;
    }
}
