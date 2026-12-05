#if WORKSHOP_USE_REPOSITORY_SOURCES
using TheSingularityWorkshop.FSM_COS;
using TheSingularityWorkshop.MicroBundleDomain;
using Xunit;

namespace TheSingularityWorkshop.AnyApp.Tests;

public sealed class PortableCompositionIntegrationTests
{
    [Fact]
    public async Task ComposePortableAsync_RejectsDigestlessRootBeforeRepositoryAccess()
    {
        var manifest = new RuntimeManifest(
            7100,
            [new MicroBundleManifestEntry(7101, "1.0.0", new string('a', 64))]);

        var exception = await Assert.ThrowsAsync<ArgumentException>(() =>
            AnyAppRuntime.ComposePortableAsync(
                7100,
                [new PortableMicroBundleReference("workshop/test/root", "1.0.0")],
                new Uri("http://127.0.0.1:1/"),
                Path.Combine(Path.GetTempPath(), "AnyAppPortableCompositionTests")));

        Assert.Contains("SHA-256", exception.Message, StringComparison.Ordinal);
    }

    [Fact]
    public async Task ComposePortableAsync_RejectsDuplicatePortableRootsBeforeRepositoryAccess()
    {
        var pinnedRoot = new PortableMicroBundleReference(
            "workshop/test/root", "1.0.0", new string('a', 64));

        var exception = await Assert.ThrowsAsync<ArgumentException>(() =>
            AnyAppRuntime.ComposePortableAsync(
                7100,
                [pinnedRoot, pinnedRoot],
                new Uri("http://127.0.0.1:1/"),
                Path.Combine(Path.GetTempPath(), "AnyAppPortableCompositionTests")));

        Assert.Contains("unique canonical ontology", exception.Message, StringComparison.Ordinal);
    }}
#endif
