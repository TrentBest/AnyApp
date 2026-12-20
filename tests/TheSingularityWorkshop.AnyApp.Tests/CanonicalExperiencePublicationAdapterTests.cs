#if WORKSHOP_USE_REPOSITORY_SOURCES
using System.Text;
using Xunit;

namespace TheSingularityWorkshop.AnyApp.Tests;

public sealed class CanonicalExperiencePublicationAdapterTests
{
    [Fact]
    public void Parse_PreservesCanonicalIdentityRequirementsAndPinnedArtifactRoots()
    {
        const string json = """
        {
          "schemaVersion": 1,
          "experienceId": 9001,
          "experienceKey": "workshop:experiences/bunnies",
          "version": "1.0.0-preview.1",
          "title": "SingularityBunnies",
          "artifacts": [
            {
              "bundleId": "workshop:capability/bunnies/population",
              "version": "1.0.0",
              "sha256": "AAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAA"
            }
          ],
          "requirements": [
            {
              "capabilityId": "workshop:capability/renderer-scene",
              "contractVersions": {
                "minimumInclusive": { "major": 1, "minor": 2, "patch": 0 },
                "maximumExclusive": null
              },
              "required": true,
              "rationale": "Render the authoritative population snapshot."
            }
          ]
        }
        """;

        var adapter = CanonicalExperiencePublicationAdapter.Parse(Encoding.UTF8.GetBytes(json));
        var roots = adapter.ToPortableArtifactRoots();

        Assert.Equal(9001UL, adapter.Manifest.ExperienceId);
        Assert.Equal("workshop:experiences/bunnies", adapter.Manifest.ExperienceKey);
        Assert.Equal("SingularityBunnies", adapter.Manifest.Title);
        Assert.Equal("workshop:capability/renderer-scene", adapter.Manifest.Requirements[0].CapabilityId);
        Assert.Throws<InvalidOperationException>(() => adapter.ToPortableArtifactRoots());
    }

    
    [Fact]
    public void ToPortableArtifactRoots_AllowsProjectionWhenNoRequiredSemanticCapabilitiesExist()
    {
        const string json = """
        {
          "schemaVersion": 1,
          "experienceId": 9002,
          "experienceKey": "workshop:experiences/inspection",
          "version": "1.0.0",
          "title": "Inspection",
          "artifacts": [
            {
              "bundleId": "workshop:capability/inspection/root",
              "version": "1.0.0",
              "sha256": "aaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaa"
            }
          ],
          "requirements": []
        }
        """;

        var roots = CanonicalExperiencePublicationAdapter.Parse(Encoding.UTF8.GetBytes(json))
            .ToPortableArtifactRoots();

        Assert.Single(roots);
        Assert.Equal("workshop:capability/inspection/root", roots[0].Ontology);
        Assert.Equal("1.0.0", roots[0].Version);
        Assert.Equal(new string('a', 64), roots[0].Sha256);
    }

    [Fact]
    public void Parse_RejectsUnknownPropertiesInsteadOfAcceptingHostRuntimeSlots()
    {
        const string json = """
        {
          "schemaVersion": 1,
          "experienceId": 9001,
          "experienceKey": "workshop:experiences/bunnies",
          "version": "1.0.0",
          "title": "SingularityBunnies",
          "artifacts": [
            {
              "bundleId": "workshop:capability/bunnies/population",
              "version": "1.0.0",
              "sha256": "aaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaa"
            }
          ],
          "requirements": [],
          "runtimeId": 77
        }
        """;

        Assert.Throws<System.Text.Json.JsonException>(() =>
            CanonicalExperiencePublicationAdapter.Parse(Encoding.UTF8.GetBytes(json)));
    }

    [Fact]
    public void Parse_RejectsInvalidUtf8()
    {
        Assert.Throws<InvalidDataException>(() =>
            CanonicalExperiencePublicationAdapter.Parse(new byte[] { 0xC3, 0x28 }));
    }
}
#endif
