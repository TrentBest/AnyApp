using System.Numerics;
using System.Text.Json;
using TheSingularityWorkshop.FSM_COS;
using TheSingularityWorkshop.MicroBundleDomain;
using TheSingularityWorkshop.Renderer;
using TheSingularityWorkshop.Renderer.VisualizeAdapter;
using TheSingularityWorkshop.Visualize;
using Xunit;

namespace TheSingularityWorkshop.AnyApp.Tests;

public sealed class FirstPersonRenderSceneFramePresentationTests
{
    [Fact]
    public void SessionCarriesTheSingleCapturedResourceSetBesideTheObserverFrame()
    {
        var snapshot = new RenderSceneSnapshot(
            "experience.capsule-clinic",
            12,
            "world",
            "metres",
            Array.Empty<RenderSceneEntity>(),
            Array.Empty<RenderSceneResource>());
        var resources = new TestResources(snapshot.SourceId, snapshot.SourceRevision);
        var capture = new RendererVisualizerSceneCapture(snapshot, resources);
        var source = new TestSceneBundle(capture);
        var session = new FirstPersonRenderSceneFrameSession([source]);
        var observer = new FirstPersonObserverSnapshot(
            1, 2, 3, 0, 0, "world", "metres", 7, DateTimeOffset.UnixEpoch);

        var presentation = session.CreatePresentation("player", observer, Matrix4x4.Identity);

        Assert.Same(capture, presentation.Capture);
        Assert.Same(resources, presentation.Capture.Resources);
        Assert.Equal(snapshot.SourceId, presentation.Frame.SourceId);
        Assert.Equal(snapshot.SourceRevision, presentation.Frame.SourceRevision);
        Assert.Equal(observer.Revision, presentation.Frame.ObserverRevision);
        Assert.Equal(1, source.PresentationCaptureCount);
        Assert.Equal(0, source.RendererOnlyCaptureCount);

        using var submission = JsonDocument.Parse(presentation.ExportVisualizerSubmission());
        var root = submission.RootElement;
        Assert.Equal(snapshot.SourceId, root.GetProperty("source").GetProperty("sourceId").GetString());
        Assert.Equal(snapshot.SourceRevision, root.GetProperty("source").GetProperty("sourceRevision").GetInt64());
        Assert.Equal("player", root.GetProperty("observer").GetProperty("observerId").GetString());
        Assert.Equal(observer.Revision, root.GetProperty("observer").GetProperty("observerRevision").GetInt64());
    }

    private sealed class TestSceneBundle(RendererVisualizerSceneCapture capture) :
        IMicroBundle, IRendererVisualizerSceneSource
    {
        public MicroBundleDescriptor Descriptor { get; } = new(7191, "1.0.0");
        public ulong Id => Descriptor.Id;
        public IReadOnlyList<MicroBundleDependencyRequest> Dependencies => [];
        public int PresentationCaptureCount { get; private set; }
        public int RendererOnlyCaptureCount { get; private set; }

        public void Load(IMicroBundleLoadContext context) => ArgumentNullException.ThrowIfNull(context);
        public bool Arbitrate(IMicroBundleArbitrationContext context, int roundIndex) => false;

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

    private sealed class TestResources(string sourceId, long sourceRevision) :
        IVisualizerResourceProvider, IRendererVisualizerSceneResourceRevision
    {
        public string SourceId { get; } = sourceId;
        public long SourceRevision { get; } = sourceRevision;
        public bool TryGetGeometry(VisualizerResourceId id, out VisualizerGeometry? geometry)
        {
            geometry = null;
            return false;
        }
        public bool TryGetMaterial(VisualizerResourceId id, out VisualizerMaterial? material)
        {
            material = null;
            return false;
        }
        public bool TryGetInstances(VisualizerResourceId id, out VisualizerInstanceBuffer? instances)
        {
            instances = null;
            return false;
        }
    }
}
