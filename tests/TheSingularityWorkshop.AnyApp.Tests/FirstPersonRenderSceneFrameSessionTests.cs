using System.Numerics;
using TheSingularityWorkshop.FSM_COS;
using TheSingularityWorkshop.MicroBundleDomain;
using TheSingularityWorkshop.Renderer;
using Xunit;

namespace TheSingularityWorkshop.AnyApp.Tests;

public sealed class FirstPersonRenderSceneFrameSessionTests
{
    [Fact]
    public void SessionResolvesOnceAndCapturesOneSnapshotPerFrame()
    {
        var source = new TestSceneBundle();
        var session = new FirstPersonRenderSceneFrameSession([source]);
        var observer = new FirstPersonObserverSnapshot(
            1, 2, 3, 0, 0, "world", "meters", 4, DateTimeOffset.UnixEpoch);

        Assert.Equal(0, source.CaptureCount);

        var first = session.CreateFrame("player", observer, Matrix4x4.Identity);
        var second = session.CreateFrame("player", observer with { Revision = 5 }, Matrix4x4.Identity);

        Assert.Equal(2, source.CaptureCount);
        Assert.Equal(1L, first.SourceRevision);
        Assert.Equal(4L, first.ObserverRevision);
        Assert.Equal(1L, second.SourceRevision);
        Assert.Equal(5L, second.ObserverRevision);
    }

    [Fact]
    public void SessionRetainsLeaseAndRejectsSnapshotRevisionRegression()
    {
        var source = new SequencedSceneBundle();
        var session = new FirstPersonRenderSceneFrameSession([source]);
        var observer = new FirstPersonObserverSnapshot(
            0, 0, 0, 0, 0, "world", "meters", 0, DateTimeOffset.UnixEpoch);

        session.CreateFrame("player", observer, Matrix4x4.Identity);
        var exception = Assert.Throws<InvalidOperationException>(() =>
            session.CreateFrame("player", observer with { Revision = 1 }, Matrix4x4.Identity));

        Assert.Contains("revision regressed", exception.Message);
        Assert.Equal(2, source.CaptureCount);
    }

    private sealed class TestSceneBundle : IMicroBundle, IRenderSceneSnapshotSource
    {
        public MicroBundleDescriptor Descriptor { get; } = new(7002, "1.0.0");
        public ulong Id => Descriptor.Id;
        public IReadOnlyList<MicroBundleDependencyRequest> Dependencies => Array.Empty<MicroBundleDependencyRequest>();
        public bool IsLoaded => true;
        public int CaptureCount { get; private set; }
        private readonly RenderSceneSnapshot _snapshot = Snapshot(1);

        public void Load(IMicroBundleLoadContext context) { }
        public bool Arbitrate(IMicroBundleArbitrationContext context, int roundIndex) => false;

        public RenderSceneSnapshot CaptureSnapshot()
        {
            CaptureCount++;
            return _snapshot;
        }
    }

    private sealed class SequencedSceneBundle : IMicroBundle, IRenderSceneSnapshotSource
    {
        private int _captureCount;
        public MicroBundleDescriptor Descriptor { get; } = new(7003, "1.0.0");
        public ulong Id => Descriptor.Id;
        public IReadOnlyList<MicroBundleDependencyRequest> Dependencies => Array.Empty<MicroBundleDependencyRequest>();
        public bool IsLoaded => true;
        public int CaptureCount => _captureCount;

        public void Load(IMicroBundleLoadContext context) { }
        public bool Arbitrate(IMicroBundleArbitrationContext context, int roundIndex) => false;

        public RenderSceneSnapshot CaptureSnapshot()
        {
            _captureCount++;
            return Snapshot(_captureCount == 1 ? 2 : 1);
        }
    }

    private static RenderSceneSnapshot Snapshot(long revision) => new(
        "test-session-scene",
        revision,
        "world",
        "meters",
        Array.Empty<RenderSceneEntity>(),
        Array.Empty<RenderSceneResource>());
}
