#if WORKSHOP_USE_REPOSITORY_SOURCES
using TheSingularityWorkshop.FSM_COS;
using TheSingularityWorkshop.MicroBundleDomain;
using TheSingularityWorkshop.MicroBundleRepository.Core;
using Xunit;

namespace TheSingularityWorkshop.AnyApp.Tests;

public sealed class PortableExperienceStartupCompositionTests
{
    [Fact]
    public async Task SelectedCompositionReceivesExactManifestWithoutAnotherPublicationLookup()
    {
        var manifest = PortableExperienceManifest.Create(
            81, "1.0.0", 8100,
            [new PortableMicroBundleReference("workshop:capability/root", "1.0.0", new string('a', 64))]);
        var address = new ExperienceArtifactAddress(81, "1.0.0", new string('b', 64));
        var decision = new PortableExperienceStartupDecision(manifest, address, IsStale: false, ShouldBrowse: false);
        PortableExperienceManifest? composed = null;

        await Assert.ThrowsAsync<InvalidOperationException>(() =>
            PortableExperienceStartupComposition.InvokeSelectedAsync(
                decision,
                selected =>
                {
                    composed = selected;
                    return Task.FromException<RuntimeAssembly>(new InvalidOperationException("Composition sentinel."));
                }));

        Assert.Same(manifest, composed);
    }

    [Fact]
    public async Task BrowseDecisionCannotReachCompositionBoundary()
    {
        var invoked = false;

        await Assert.ThrowsAsync<InvalidOperationException>(() =>
            PortableExperienceStartupComposition.InvokeSelectedAsync(
                PortableExperienceStartupDecision.Browse,
                _ =>
                {
                    invoked = true;
                    return Task.FromException<RuntimeAssembly>(new InvalidOperationException());
                }));

        Assert.False(invoked);
    }
}
#endif
