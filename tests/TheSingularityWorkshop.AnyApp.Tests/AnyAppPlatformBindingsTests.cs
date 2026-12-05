#if WORKSHOP_USE_REPOSITORY_SOURCES
using TheSingularityWorkshop.Renderer;
using Xunit;

namespace TheSingularityWorkshop.AnyApp.Tests;

public sealed class AnyAppPlatformBindingsTests
{
    [Fact]
    public void PortableOntologyReceivesStablePersistedPlatformSlot()
    {
        var root = Path.Combine(
            Path.GetTempPath(),
            "AnyApp-platform-slots",
            Guid.NewGuid().ToString("N"));

        try
        {
            var bundles = new AnyAppMicroBundleCatalog().Bundles;

            var first = AnyAppPlatformBindings.Create(bundles, stateRoot: root);
            var firstBinding = Assert.Single(first.Bindings);

            Assert.Equal(RendererMicroBundle.PortableOntology, firstBinding.CanonicalOntology);
            Assert.Equal(RendererMicroBundle.BundleId, firstBinding.DomainBundleId);
            Assert.Equal(RendererMicroBundle.ArtifactVersion, firstBinding.Version);

            var second = AnyAppPlatformBindings.Create(bundles, stateRoot: root);
            var secondBinding = Assert.Single(second.Bindings);

            Assert.Equal(firstBinding.PlatformSlot, secondBinding.PlatformSlot);
        }
        finally
        {
            if (Directory.Exists(root))
                Directory.Delete(root, recursive: true);
        }
    }
}
#endif
