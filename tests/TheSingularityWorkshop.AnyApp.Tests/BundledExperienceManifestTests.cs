using Xunit;

namespace TheSingularityWorkshop.AnyApp.Tests;

public sealed class BundledExperienceManifestTests
{
    [Fact]
    public void ForgeManifestIsAvailableWithoutAnAdjacentExperiencesDirectory()
    {
        var manifest = ExperienceManifest.LoadEmbeddedResource(
            "TheSingularityWorkshop.AnyApp.BundledExperiences.Forge.manifest.json");

        Assert.Equal(ForgeMicroBundle.ExperienceId, manifest.ExperienceId);
        Assert.Equal("1.0.0", manifest.Version);
        Assert.Contains(manifest.Bundles, bundle => bundle.BundleId == ForgeMicroBundle.BundleId);
    }

    [Fact]
    public void WorkshopMonikerManifestIsAvailableAsAnEmbeddedStartupResource()
    {
        var manifest = ExperienceManifest.LoadEmbeddedResource(
            "TheSingularityWorkshop.AnyApp.BundledExperiences.Moniker.manifest.json");

        Assert.Contains(manifest.GetStartupMonikerBundleIds(), id => id == TheSingularityWorkshop.Experiences.Moniker.MonikerExperience.MonikerBundleId);
    }
}
