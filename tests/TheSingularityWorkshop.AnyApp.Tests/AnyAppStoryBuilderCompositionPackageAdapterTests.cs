#if WORKSHOP_STORYBUILDER
using StoryBuilder.Core.Models;
using StoryBuilder.Core.Services;
using StoryBuilder.MicroBundle;
using StoryBuilder.Persistence;
using Xunit;

namespace TheSingularityWorkshop.AnyApp.Tests;

public sealed class AnyAppStoryBuilderCompositionPackageAdapterTests
{
    [Fact]
    public void Load_ValidPackage_RestoresWorkspaceAndCreatesNativeSurface()
    {
        var artifact = CreateArtifact();

        var result = new AnyAppStoryBuilderCompositionPackageAdapter().Load(artifact);

        Assert.True(result.IsValid);
        Assert.Empty(result.Errors);
        Assert.NotNull(result.Manifest);
        Assert.NotNull(result.Configuration);
        Assert.NotNull(result.Surface);
        Assert.Equal(result.Manifest!.WorkspaceId, result.Surface!.Session.Workspace.Id);
        Assert.Contains(
            result.Surface.Session.Workspace.Events,
            item => item.Title == "Package event");
        Assert.Contains(
            result.Surface.Session.Workspace.Manuscripts.SelectMany(item => item.Sections),
            item => item.Title == "Package passage");
    }

    [Fact]
    public void Load_RepeatedConsumptionProducesIdenticalBookAndPreservesArbitrationIdentity()
    {
        var artifact = CreateArtifact();
        var adapter = new AnyAppStoryBuilderCompositionPackageAdapter();

        var first = adapter.Load(artifact);
        var second = adapter.Load(artifact);

        Assert.True(first.IsValid);
        Assert.True(second.IsValid);
        Assert.NotNull(first.Manifest);
        Assert.NotNull(second.Manifest);
        Assert.NotNull(first.Surface);
        Assert.NotNull(second.Surface);
        Assert.Equal(first.Manifest!.ArbitrationRecordId, second.Manifest!.ArbitrationRecordId);

        var renderer = new BookProductRenderer();
        var firstManuscript = Assert.Single(first.Surface!.Session.Workspace.Manuscripts);
        var secondManuscript = Assert.Single(second.Surface!.Session.Workspace.Manuscripts);
        var firstBook = renderer.Render(first.Surface.Session.Workspace, firstManuscript.Id);
        var secondBook = renderer.Render(second.Surface.Session.Workspace, secondManuscript.Id);

        Assert.Equal(firstBook.Markdown, secondBook.Markdown);
        Assert.Equal(firstBook.ManuscriptId, secondBook.ManuscriptId);
    }

    [Fact]
    public void Load_WhenRequiredBundleIsNotRegistered_FailsWithoutSurface()
    {
        var artifact = CreateArtifact(bundleId: 0x7A11UL);

        var result = new AnyAppStoryBuilderCompositionPackageAdapter().Load(artifact);

        Assert.False(result.IsValid);
        Assert.Contains(result.Errors, error => error.Contains("not available", StringComparison.Ordinal));
        Assert.Null(result.Surface);
    }

    [Fact]
    public void Load_WhenRequiredCapabilityIsUnavailable_FailsWithoutSurface()
    {
        var artifact = CreateArtifact(requiredCapabilities: ["audio.compute.gpu"]);

        var result = new AnyAppStoryBuilderCompositionPackageAdapter().Load(artifact);

        Assert.False(result.IsValid);
        Assert.Contains(result.Errors, error => error.Contains("audio.compute.gpu", StringComparison.Ordinal));
        Assert.Null(result.Surface);
    }

    [Fact]
    public void Load_WhenRequiredBundleVersionDiffersFromHost_FailsWithoutSurface()
    {
        var artifact = CreateArtifact(bundleVersion: "9.9.9");

        var result = new AnyAppStoryBuilderCompositionPackageAdapter().Load(artifact);

        Assert.False(result.IsValid);
        Assert.Contains(result.Errors, error => error.Contains("exact version", StringComparison.Ordinal));
        Assert.Null(result.Surface);
    }

    [Fact]
    public void Load_WhenContentBytesAreTampered_FailsWithoutSurface()
    {
        var artifact = CreateArtifact();
        var tampered = artifact with
        {
            ContentPayload = [.. artifact.ContentPayload, 0xA5]
        };

        var result = new AnyAppStoryBuilderCompositionPackageAdapter().Load(tampered);

        Assert.False(result.IsValid);
        Assert.Contains(result.Errors, error => error.Contains("SHA-256", StringComparison.Ordinal));
        Assert.Null(result.Surface);
    }

    [Fact]
    public void Load_WhenConfigurationBytesAreTampered_FailsWithoutSurface()
    {
        var artifact = CreateArtifact();
        var tampered = artifact with
        {
            ConfigurationPayload = [.. artifact.ConfigurationPayload, 0xA5]
        };

        var result = new AnyAppStoryBuilderCompositionPackageAdapter().Load(tampered);

        Assert.False(result.IsValid);
        Assert.Contains(result.Errors, error => error.Contains("SHA-256", StringComparison.Ordinal));
        Assert.Null(result.Surface);
    }

    [Fact]
    public void Load_WhenManifestPayloadIsMalformed_FailsWithoutSurface()
    {
        var artifact = CreateArtifact();
        var malformed = artifact with { ManifestPayload = [0x00, 0x01] };

        var result = new AnyAppStoryBuilderCompositionPackageAdapter().Load(malformed);

        Assert.False(result.IsValid);
        Assert.Contains(result.Errors, error => error.Contains("could not be read", StringComparison.Ordinal));
        Assert.Null(result.Surface);
    }

    private static CompositionPackageArtifact CreateArtifact(
        ulong bundleId = StoryBuilderAuthoringBundle.BundleId,
        string bundleVersion = StoryBuilderAuthoringBundle.BundleVersion,
        List<string>? requiredCapabilities = null)
    {
        var session = new StoryBuilderAuthoringBundle().CreateSession("Host package test");
        var surface = new StoryBuilderAuthoringSurface(session);
        Assert.True(surface.Execute(StoryBuilderAuthoringCommands.CreateEvent, "Package event").Succeeded);
        Assert.True(surface.Execute(StoryBuilderAuthoringCommands.CreateManuscriptSection, "Package passage").Succeeded);
        Assert.True(surface.Execute(StoryBuilderAuthoringCommands.LinkLatestEventToLatestSection).Succeeded);

        var requirements = new[]
        {
            new MicroBundleRequirement
            {
                BundleId = bundleId,
                Version = bundleVersion,
                Required = true,
                RequiredCapabilities = requiredCapabilities ?? [],
                Dependencies = []
            }
        };
        var configurations = new[]
        {
            new MicroBundleRuntimeConfiguration
            {
                BundleId = bundleId,
                BundleVersion = bundleVersion,
                Enabled = true,
                Settings = []
            }
        };

        return new CompositionPackageCompiler().Compile(
            session,
            "host-adapter-test-revision",
            "book",
            Guid.NewGuid(),
            requirements,
            configurations);
    }
}
#endif
