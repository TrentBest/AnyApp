#if WORKSHOP_USE_REPOSITORY_SOURCES
using System.Text;
using TheSingularityWorkshop.Experiences.Contracts;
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

    [Fact]
    public void ResolvePortableProjection_ResolvesRequiredProviderAndCompleteArtifactClosure()
    {
        const string json = """
        {
          "schemaVersion": 1,
          "experienceId": 9003,
          "experienceKey": "workshop:experiences/observer",
          "version": "1.0.0",
          "title": "Observer",
          "artifacts": [
            {
              "bundleId": "workshop:experience/observer",
              "version": "1.0.0",
              "sha256": "aaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaa"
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
              "rationale": "Present the observer-relative scene."
            }
          ]
        }
        """;

        var adapter = CanonicalExperiencePublicationAdapter.Parse(Encoding.UTF8.GetBytes(json));
        var experienceArtifact = new ArtifactIdentity(
            "workshop:experience/observer",
            "1.0.0",
            new string('a', 64));
        var rendererArtifact = new ArtifactIdentity(
            "workshop:capability/renderer-scene",
            "1.2.0",
            new string('b', 64));
        var provider = new SemanticCapabilityProvider(
            "renderer-scene-provider",
            rendererArtifact,
            [new ProvidedSemanticCapability(
                "workshop:capability/renderer-scene",
                new ContractVersion(1, 2, 0))]);
        var catalog = new[]
        {
            new ArtifactDescriptor(experienceArtifact, [new ArtifactDependency(rendererArtifact)]),
            new ArtifactDescriptor(rendererArtifact, Array.Empty<ArtifactDependency>())
        };

        var result = adapter.ResolvePortableProjection(8100, [provider], catalog);

        Assert.Equal(9003UL, result.PortableManifest.ExperienceId);
        Assert.Equal(8100UL, result.PortableManifest.RuntimeId);
        Assert.Equal(2, result.PortableManifest.ToPortableReferences().Count);
        Assert.Single(result.CapabilitySelections);
        Assert.Equal("workshop:capability/renderer-scene", result.CapabilitySelections[0].CapabilityId);
        Assert.Equal(
            new[] { rendererArtifact.StableKey, experienceArtifact.StableKey },
            result.OrderedArtifacts.Select(artifact => artifact.StableKey));
    }

    [Fact]
    public void ResolvePortableProjection_FailsClosedWhenRequiredCapabilityHasNoProvider()
    {
        const string json = """
        {
          "schemaVersion": 1,
          "experienceId": 9004,
          "experienceKey": "workshop:experiences/observer",
          "version": "1.0.0",
          "title": "Observer",
          "artifacts": [
            {
              "bundleId": "workshop:experience/observer",
              "version": "1.0.0",
              "sha256": "aaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaa"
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
              "rationale": "Present the observer-relative scene."
            }
          ]
        }
        """;

        var adapter = CanonicalExperiencePublicationAdapter.Parse(Encoding.UTF8.GetBytes(json));
        var catalog = new[]
        {
            new ArtifactDescriptor(
                new ArtifactIdentity("workshop:experience/observer", "1.0.0", new string('a', 64)),
                Array.Empty<ArtifactDependency>())
        };

        var exception = Assert.Throws<InvalidOperationException>(() =>
            adapter.ResolvePortableProjection(8100, Array.Empty<SemanticCapabilityProvider>(), catalog));

        Assert.Contains("provider.missing", exception.Message, StringComparison.Ordinal);
    }

    [Fact]
    public void ResolvePortableProjection_FailsClosedWhenCapabilityProviderIsAmbiguous()
    {
        const string json = """
        {
          "schemaVersion": 1,
          "experienceId": 9005,
          "experienceKey": "workshop:experiences/observer",
          "version": "1.0.0",
          "title": "Observer",
          "artifacts": [
            {
              "bundleId": "workshop:experience/observer",
              "version": "1.0.0",
              "sha256": "aaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaa"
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
              "rationale": "Present the observer-relative scene."
            }
          ]
        }
        """;

        var adapter = CanonicalExperiencePublicationAdapter.Parse(Encoding.UTF8.GetBytes(json));
        var providers = new[]
        {
            new SemanticCapabilityProvider(
                "renderer-provider-a",
                new ArtifactIdentity("workshop:capability/renderer-a", "1.0.0", new string('b', 64)),
                [new ProvidedSemanticCapability("workshop:capability/renderer-scene", new ContractVersion(1, 2, 0))]),
            new SemanticCapabilityProvider(
                "renderer-provider-b",
                new ArtifactIdentity("workshop:capability/renderer-b", "1.0.0", new string('c', 64)),
                [new ProvidedSemanticCapability("workshop:capability/renderer-scene", new ContractVersion(1, 2, 0))])
        };
        var catalog = new[]
        {
            new ArtifactDescriptor(
                new ArtifactIdentity("workshop:experience/observer", "1.0.0", new string('a', 64)),
                Array.Empty<ArtifactDependency>()),
            new ArtifactDescriptor(providers[0].Artifact, Array.Empty<ArtifactDependency>()),
            new ArtifactDescriptor(providers[1].Artifact, Array.Empty<ArtifactDependency>())
        };

        var exception = Assert.Throws<InvalidOperationException>(() =>
            adapter.ResolvePortableProjection(8100, providers, catalog));

        Assert.Contains("provider.ambiguous", exception.Message, StringComparison.Ordinal);
    }
}
#endif
