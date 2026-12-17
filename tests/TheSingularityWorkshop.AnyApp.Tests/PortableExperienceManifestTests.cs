#if WORKSHOP_USE_REPOSITORY_SOURCES
using TheSingularityWorkshop.MicroBundleDomain;
using Xunit;

namespace TheSingularityWorkshop.AnyApp.Tests;

public sealed class PortableExperienceManifestTests
{
    [Fact]
    public void SerializeAndParse_PreservesContentPinnedPortableRoots()
    {
        var roots = new[]
        {
            new PortableMicroBundleReference(
                "workshop:capability/geometry",
                "1.0.0",
                new string('a', 64)),
            new PortableMicroBundleReference(
                "workshop:capability/mesh",
                "2.0.0",
                new string('b', 64))
        };

        var manifest = PortableExperienceManifest.Create(81, "1.2.0", 8100, roots);
        var bytes = manifest.Serialize();
        var parsed = PortableExperienceManifest.Parse(bytes);

        Assert.Equal(PortableExperienceManifest.CurrentSchemaVersion, parsed.SchemaVersion);
        Assert.Equal(81UL, parsed.ExperienceId);
        Assert.Equal("1.2.0", parsed.Version);
        Assert.Equal(8100UL, parsed.RuntimeId);
        Assert.Equal(roots, parsed.ToPortableReferences());
        Assert.Equal(bytes, parsed.Serialize());
    }

    [Fact]
    public void Create_RejectsUnpinnedRoots()
    {
        var root = new PortableMicroBundleReference(
            "workshop:capability/root",
            "1.0.0");

        var exception = Assert.Throws<InvalidDataException>(() =>
            PortableExperienceManifest.Create(81, "1.0.0", 8100, [root]));

        Assert.Contains("lowercase, exact SHA-256", exception.Message, StringComparison.Ordinal);
    }

    [Fact]
    public void Parse_RejectsUnknownPropertiesAndUnsupportedSchema()
    {
        const string unknownProperty =
            """{"schemaVersion":1,"experienceId":81,"version":"1.0.0","runtimeId":8100,"roots":[],"repositorySlot":4}""";
        const string unsupportedSchema =
            """{"schemaVersion":2,"experienceId":81,"version":"1.0.0","runtimeId":8100,"roots":[{"ontology":"workshop:capability/root","version":"1.0.0","sha256":"aaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaa"}]}""";

        Assert.Throws<InvalidDataException>(() =>
            PortableExperienceManifest.Parse(System.Text.Encoding.UTF8.GetBytes(unknownProperty)));
        var exception = Assert.Throws<InvalidDataException>(() =>
            PortableExperienceManifest.Parse(System.Text.Encoding.UTF8.GetBytes(unsupportedSchema)));

        Assert.Contains("Unsupported portable Experience schema", exception.Message, StringComparison.Ordinal);
    }

    [Fact]
    public void Create_RejectsDuplicateOntologies()
    {
        var root = new PortableMicroBundleReference(
            "workshop:capability/root",
            "1.0.0",
            new string('a', 64));

        var exception = Assert.Throws<InvalidDataException>(() =>
            PortableExperienceManifest.Create(81, "1.0.0", 8100, [root, root]));

        Assert.Contains("duplicated", exception.Message, StringComparison.Ordinal);
    }
}
#endif
