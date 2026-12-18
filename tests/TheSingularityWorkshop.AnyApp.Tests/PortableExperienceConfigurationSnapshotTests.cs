#if WORKSHOP_USE_REPOSITORY_SOURCES
using System.Text;
using TheSingularityWorkshop.MicroBundleDomain;
using Xunit;

namespace TheSingularityWorkshop.AnyApp.Tests;

public sealed class PortableExperienceConfigurationSnapshotTests
{
    [Fact]
    public void Create_CopiesAndPinsResolvedBytes()
    {
        var source = Encoding.UTF8.GetBytes("{\"mode\":\"deterministic\"}");
        var snapshot = PortableExperienceConfigurationSnapshot.Create(
            "workshop:capability/geometry", "1.0.0", source);
        source[0] = 0;

        var decoded = snapshot.Validate();
        Assert.Equal("{\"mode\":\"deterministic\"}", Encoding.UTF8.GetString(decoded));
        Assert.Equal(Convert.ToHexString(System.Security.Cryptography.SHA256.HashData(decoded)).ToLowerInvariant(), snapshot.Sha256);
    }

    [Fact]
    public void Manifest_RoundTripsConfigurationSnapshots()
    {
        var roots = new[]
        {
            new PortableMicroBundleReference("workshop:capability/geometry", "1.0.0", new string('a', 64))
        };
        var snapshot = PortableExperienceConfigurationSnapshot.Create(
            "workshop:capability/geometry", "1.0.0", Encoding.UTF8.GetBytes("{\"x\":1}"));

        var manifest = PortableExperienceManifest.Create(81, "1.0.0", 8100, roots, [snapshot]);
        var parsed = PortableExperienceManifest.Parse(manifest.Serialize());

        Assert.Equal(snapshot, Assert.Single(parsed.Configurations!));
    }

    [Fact]
    public void Validate_RejectsTamperedConfigurationBytes()
    {
        var snapshot = PortableExperienceConfigurationSnapshot.Create(
            "workshop:capability/geometry", "1.0.0", Encoding.UTF8.GetBytes("original"));
        var tampered = snapshot with { ConfigurationBase64 = Convert.ToBase64String(Encoding.UTF8.GetBytes("tampered")) };

        Assert.Throws<InvalidDataException>(() => tampered.Validate());
    }

    [Fact]
    public void Create_AllowsAnEmptyButPreciselyPinnedConfiguration()
    {
        var snapshot = PortableExperienceConfigurationSnapshot.Create(
            "workshop:capability/geometry", "1.0.0", ReadOnlyMemory<byte>.Empty);

        Assert.Empty(snapshot.Validate());
    }

    [Fact]
    public void Validate_RejectsNonCanonicalOrInvalidBase64()
    {
        var snapshot = PortableExperienceConfigurationSnapshot.Create(
            "workshop:capability/geometry", "1.0.0", Encoding.UTF8.GetBytes("x"));

        Assert.Throws<InvalidDataException>(() => (snapshot with { ConfigurationBase64 = "!" }).Validate());
    }

    [Fact]
    public void Manifest_RejectsDuplicateConfigurationOntology()
    {
        var root = new PortableMicroBundleReference(
            "workshop:capability/geometry", "1.0.0", new string('a', 64));
        var snapshot = PortableExperienceConfigurationSnapshot.Create(
            root.Ontology, root.Version, Encoding.UTF8.GetBytes("x"));

        Assert.Throws<InvalidDataException>(() =>
            PortableExperienceManifest.Create(81, "1.0.0", 8100, [root], [snapshot, snapshot]));
    }
}
#endif
