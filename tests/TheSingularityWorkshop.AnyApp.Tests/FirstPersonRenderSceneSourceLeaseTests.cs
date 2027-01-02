using TheSingularityWorkshop.Renderer;
using TheSingularityWorkshop.Renderer.VisualizeAdapter;
using TheSingularityWorkshop.Visualize;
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

    [Fact]
    public void CapturePresentationPreservesMatchingResourcesWithoutRecapturing()
    {
        var snapshot = CreateSnapshot("experience.forge", 9);
        var resources = new RevisionBoundTestResources(snapshot.SourceId, snapshot.SourceRevision);
        var capture = new RendererVisualizerSceneCapture(snapshot, resources);
        var source = new CompositeSceneSource(capture);
        var lease = new FirstPersonRenderSceneSourceLease(source);

        var actual = lease.CapturePresentation();

        Assert.Same(capture, actual);
        Assert.Same(snapshot, actual.Snapshot);
        Assert.Same(resources, actual.Resources);
        Assert.True(actual.HasVisualizerResources);
        Assert.Equal(1, source.PresentationCaptureCount);
        Assert.Equal(0, source.RendererOnlyCaptureCount);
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

    private sealed class CompositeSceneSource(RendererVisualizerSceneCapture capture) : IRendererVisualizerSceneSource
    {
        public int PresentationCaptureCount { get; private set; }
        public int RendererOnlyCaptureCount { get; private set; }
        public RendererVisualizerSceneCapture CapturePresentation()
        {
            PresentationCaptureCount++;
            return capture;
        }
        public RenderSceneSnapshot CaptureSnapshot()
        {
            RendererOnlyCaptureCount++;
            return capture.Snapshot;
        }
    }

    private sealed class RevisionBoundTestResources(string sourceId, long sourceRevision) : IVisualizerResourceProvider, IRendererVisualizerSceneResourceRevision
    {
        public string SourceId { get; } = sourceId;
        public long SourceRevision { get; } = sourceRevision;
        public bool TryGetGeometry(VisualizerResourceId id, out VisualizerGeometry? geometry) { geometry = null; return false; }
        public bool TryGetMaterial(VisualizerResourceId id, out VisualizerMaterial? material) { material = null; return false; }
        public bool TryGetInstances(VisualizerResourceId id, out VisualizerInstanceBuffer? instances) { instances = null; return false; }
    }
    private sealed class MutableSceneSource(RenderSceneSnapshot snapshot) : IRenderSceneSnapshotSource
    {
        public RenderSceneSnapshot Snapshot { get; set; } = snapshot;

        public RenderSceneSnapshot CaptureSnapshot() => Snapshot;
    }
}
