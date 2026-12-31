using TheSingularityWorkshop.FSM_COS;
using TheSingularityWorkshop.MicroBundleDomain;
using TheSingularityWorkshop.Renderer;
using Xunit;

namespace TheSingularityWorkshop.AnyApp.Tests;

public sealed class FirstPersonRenderSceneSourceResolverTests
{
    [Fact]
    public void CreateLease_RejectsRuntimeWithoutSceneProvider()
    {
        var exception = Assert.Throws<InvalidOperationException>(() =>
            FirstPersonRenderSceneSourceResolver.CreateLease(Array.Empty<IMicroBundle>()));

        Assert.Contains("does not contain", exception.Message);
    }

    [Fact]
    public void CreateLease_BindsUniqueProviderWithoutCapturingDuringDiscovery()
    {
        var source = new TestSceneBundle();
        var lease = FirstPersonRenderSceneSourceResolver.CreateLease([source]);

        Assert.Equal(0, source.CaptureCount);
        Assert.Same(source.Snapshot, lease.Capture());
        Assert.Equal(1, source.CaptureCount);
    }

    [Fact]
    public void CreateLease_RejectsAmbiguousSceneProviders()
    {
        var providers = new IMicroBundle[]
        {
            new TestSceneBundle(),
            new TestSceneBundle()
        };

        var exception = Assert.Throws<InvalidOperationException>(() =>
            FirstPersonRenderSceneSourceResolver.CreateLease(providers));

        Assert.Contains("explicit binding is required", exception.Message);
        Assert.All(providers.Cast<TestSceneBundle>(), source => Assert.Equal(0, source.CaptureCount));
    }

    private sealed class TestSceneBundle : IMicroBundle, IRenderSceneSnapshotSource
    {
        public TestSceneBundle()
        {
            Descriptor = new MicroBundleDescriptor(7001, "1.0.0");
            Snapshot = new RenderSceneSnapshot(
                "test-scene",
                1,
                "world",
                "meters",
                Array.Empty<RenderSceneEntity>(),
                Array.Empty<RenderSceneResource>());
        }

        public MicroBundleDescriptor Descriptor { get; }
        public ulong Id => Descriptor.Id;
        public IReadOnlyList<MicroBundleDependencyRequest> Dependencies => Array.Empty<MicroBundleDependencyRequest>();
        public bool IsLoaded => true;
        public RenderSceneSnapshot Snapshot { get; }
        public int CaptureCount { get; private set; }

        public void Load(IMicroBundleLoadContext context) { }

        public bool Arbitrate(IMicroBundleArbitrationContext context, int roundIndex) => false;

        public RenderSceneSnapshot CaptureSnapshot()
        {
            CaptureCount++;
            return Snapshot;
        }
    }
}
