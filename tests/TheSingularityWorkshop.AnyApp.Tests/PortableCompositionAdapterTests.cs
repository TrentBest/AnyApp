#if WORKSHOP_USE_REPOSITORY_SOURCES
using TheSingularityWorkshop.FSM_COS;
using TheSingularityWorkshop.MicroBundleDomain;
using Xunit;

namespace TheSingularityWorkshop.AnyApp.Tests;

public sealed class PortableCompositionAdapterTests
{
    [Fact]
    public void ComposePortable_UsesPortableManifestAndComposesTheVerifiedClosure()
    {
        var configuration = new byte[] { 7, 11, 13 };
        var dependencyReference = new PortableMicroBundleReference(
            "workshop:capability/mesh",
            "2.0.0",
            new string('b', 64));
        var rootReference = new PortableMicroBundleReference(
            "workshop:capability/geometry",
            "1.0.0",
            new string('a', 64));

        var dependency = new TestPortableBundle(2, dependencyReference);
        var root = new TestPortableBundle(
            1,
            rootReference,
            [
                new PortableMicroBundleDependency(dependencyReference, configuration)
            ],
            [2]);

        var catalog = new TestCatalog(root, dependency);
        var bindings = new PlatformMicroBundleDomainBindingSet(
        [
            Binding(dependency, 20, dependencyReference.Sha256!),
            Binding(root, 10, rootReference.Sha256!)
        ]);

        var assembly = AnyAppRuntime.ComposePortable(
            42,
            [rootReference],
            catalog,
            bindings);

        Assert.Equal(42UL, assembly.RuntimeId);
        Assert.Equal(new ulong[] { 2, 1 }, assembly.Bundles.Select(bundle => bundle.Id));
        Assert.Equal(1, dependency.LoadCalls);
        Assert.Equal(1, root.LoadCalls);
    }

    [Fact]
    public void ComposePortable_RejectsDigestlessRootsBeforeComposition()
    {
        var reference = new PortableMicroBundleReference(
            "workshop:capability/root",
            "1.0.0");
        var root = new TestPortableBundle(1, reference);
        var catalog = new TestCatalog(root);
        var bindings = new PlatformMicroBundleDomainBindingSet(
        [
            Binding(root, 10, new string('a', 64))
        ]);

        var exception = Assert.Throws<ArgumentException>(() =>
            AnyAppRuntime.ComposePortable(42, [reference], catalog, bindings));

        Assert.Contains("exact SHA-256 content pin", exception.Message);
        Assert.Equal(0, root.LoadCalls);
    }

    private static PlatformMicroBundleDomainBinding Binding(
        TestPortableBundle bundle,
        ulong slot,
        string verifiedSha256) =>
        new(
            bundle.PortableIdentity.Ontology,
            new PlatformMicroBundleSlot(slot),
            bundle.Id,
            bundle,
            bundle.Descriptor.Version,
            verifiedSha256);

    private sealed class TestPortableBundle : IPortableMicroBundle
    {
        private readonly IReadOnlyList<MicroBundleDependencyRequest> _dependencies;

        public TestPortableBundle(
            ulong id,
            PortableMicroBundleReference identity,
            IReadOnlyList<PortableMicroBundleDependency>? portableDependencies = null,
            IReadOnlyList<ulong>? domainDependencyIds = null)
        {
            Id = id;
            PortableIdentity = identity;
            PortableDependencies = Array.AsReadOnly((portableDependencies ?? []).ToArray());

            var dependencyIds = domainDependencyIds ?? [];
            if (dependencyIds.Count != PortableDependencies.Count)
                throw new ArgumentException("The test Domain dependency IDs must match the portable dependency declarations.");

            Descriptor = new MicroBundleDescriptor(
                id,
                identity.Version,
                PortableDependencies.Select((dependency, index) =>
                    MicroBundleDependency.Pinned(dependencyIds[index], dependency.Reference.Version)).ToArray());

            _dependencies = Array.AsReadOnly(PortableDependencies.Select((dependency, index) =>
                MicroBundleDependencyRequest.Pinned(
                    dependencyIds[index],
                    dependency.Reference.Version,
                    dependency.Configuration)).ToArray());
        }

        public ulong Id { get; }
        public MicroBundleDescriptor Descriptor { get; }
        public PortableMicroBundleReference PortableIdentity { get; }
        public IReadOnlyList<PortableMicroBundleDependency> PortableDependencies { get; }
        public IReadOnlyList<MicroBundleDependencyRequest> Dependencies => _dependencies;
        public int LoadCalls { get; private set; }

        public void Load(IMicroBundleLoadContext context) => LoadCalls++;
        public bool Arbitrate(IMicroBundleArbitrationContext context, int roundIndex) => false;
    }

    private sealed class TestCatalog : IMicroBundleCatalog
    {
        private readonly IReadOnlyDictionary<ulong, IMicroBundle> _bundles;

        public TestCatalog(params IMicroBundle[] bundles) =>
            _bundles = bundles.ToDictionary(bundle => bundle.Id);

        public bool TryResolve(ulong bundleId, string version, out IMicroBundle? bundle)
        {
            if (_bundles.TryGetValue(bundleId, out bundle) &&
                string.Equals(bundle.Descriptor.Version, version, StringComparison.Ordinal))
                return true;

            bundle = null;
            return false;
        }

        public bool TryResolve(ulong bundleId, out IMicroBundle? bundle) =>
            _bundles.TryGetValue(bundleId, out bundle);
    }
}
#endif
