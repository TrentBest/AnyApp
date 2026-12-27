using System.Numerics;
using TheSingularityWorkshop.Experiences.HistoryMuseum;
using TheSingularityWorkshop.Renderer;
using Xunit;

namespace TheSingularityWorkshop.AnyApp.Tests;

public sealed class HistoryMuseumRenderSceneAdapterTests
{
    [Fact]
    public void CreateProjectsEveryAuthoredPlacementWithResolvedResourcesAndStableIdentity()
    {
        var layout = GrandHallSpatialLayout.CreateInitial();
        var resources = CreateResourceBindings(layout);
        var identities = CreateEntityIdentities(layout);

        var snapshot = HistoryMuseumRenderSceneAdapter.Create(
            layout, resources, identities, sourceRevisionId: "grand-hall-authored-revision-1");

        Assert.Equal(GrandHallSpatialLayout.StableSceneIdentity, snapshot.SourceId);
        Assert.Equal(1, snapshot.SourceRevision);
        Assert.Equal("grand-hall-authored-revision-1", snapshot.SourceRevisionId);
        Assert.Equal(layout.CoordinateFrame, snapshot.CoordinateFrame);
        Assert.Equal(layout.SpatialUnit, snapshot.SpatialUnit);
        Assert.Equal(layout.Placements.Count, snapshot.Entities.Count);
        Assert.Equal(resources.Values.SelectMany(binding => new[] { binding.Geometry, binding.Material }).Distinct().Count(),
            snapshot.Resources.Count);

        foreach (var placement in layout.Placements)
        {
            var entity = Assert.Single(snapshot.Entities.Where(item =>
                item.Entity == identities[placement.ObjectKey].Entity));
            var resource = resources[placement.ContentKey];
            Assert.Equal(resource.Geometry, entity.Geometry);
            Assert.Equal(resource.Material, entity.Material);
            Assert.Equal(resource.IndexCount, entity.IndexCount);
            Assert.Equal($"history-museum.{placement.Kind.ToString().ToLowerInvariant()}", entity.SemanticRole);

            var expected = Matrix4x4.CreateScale(
                    (float)placement.Size.WidthMetres,
                    (float)placement.Size.HeightMetres,
                    (float)placement.Size.DepthMetres) *
                Matrix4x4.CreateRotationY((float)(placement.YawDegrees * Math.PI / 180d)) *
                Matrix4x4.CreateTranslation(
                    (float)placement.Center.XMetres,
                    (float)placement.Center.YMetres,
                    (float)placement.Center.ZMetres);
            Assert.Equal(expected, entity.WorldTransform);
        }
    }

    [Fact]
    public void CreateRejectsMissingAndUnexpectedContentOrObjectBindings()
    {
        var layout = GrandHallSpatialLayout.CreateInitial();
        var resources = CreateResourceBindings(layout);
        var identities = CreateEntityIdentities(layout);

        var missingResource = new Dictionary<string, HistoryMuseumRenderResourceBinding>(resources);
        missingResource.Remove(missingResource.Keys.First());
        Assert.Throws<InvalidOperationException>(() =>
            HistoryMuseumRenderSceneAdapter.Create(layout, missingResource, identities));

        var missingIdentity = new Dictionary<string, HistoryMuseumRenderEntityIdentity>(identities);
        missingIdentity.Remove(missingIdentity.Keys.First());
        Assert.Throws<InvalidOperationException>(() =>
            HistoryMuseumRenderSceneAdapter.Create(layout, resources, missingIdentity));

        var unexpectedResource = new Dictionary<string, HistoryMuseumRenderResourceBinding>(resources)
        {
            ["not-in-the-layout"] = resources.Values.First()
        };
        Assert.Throws<InvalidOperationException>(() =>
            HistoryMuseumRenderSceneAdapter.Create(layout, unexpectedResource, identities));
    }

    [Fact]
    public void CreateRejectsDuplicateEntityIdentityAndFutureResourceRevision()
    {
        var layout = GrandHallSpatialLayout.CreateInitial();
        var resources = CreateResourceBindings(layout);
        var identities = CreateEntityIdentities(layout);
        var duplicateIdentity = identities.Values.First();
        identities[identities.Keys.Last()] = duplicateIdentity;

        Assert.Throws<InvalidOperationException>(() =>
            HistoryMuseumRenderSceneAdapter.Create(layout, resources, identities));

        identities = CreateEntityIdentities(layout);
        var key = resources.Keys.First();
        resources[key] = resources[key] with { GeometrySourceRevision = 2 };
        Assert.Throws<InvalidOperationException>(() =>
            HistoryMuseumRenderSceneAdapter.Create(layout, resources, identities));
    }

    [Fact]
    public void CreateRejectsResourceIdentityReusedAcrossKinds()
    {
        var layout = GrandHallSpatialLayout.CreateInitial();
        var resources = CreateResourceBindings(layout);
        var identities = CreateEntityIdentities(layout);
        var first = resources.Keys.First();
        var second = resources.Keys.Skip(1).First();
        resources[second] = resources[second] with { Geometry = resources[first].Material };

        Assert.Throws<InvalidOperationException>(() =>
            HistoryMuseumRenderSceneAdapter.Create(layout, resources, identities));
    }

    private static Dictionary<string, HistoryMuseumRenderResourceBinding> CreateResourceBindings(
        GrandHallSpatialLayout layout)
    {
        var keys = layout.Placements.Select(item => item.ContentKey)
            .Distinct(StringComparer.Ordinal).ToArray();
        return keys.Select((key, index) => new
            {
                Key = key,
                Binding = new HistoryMuseumRenderResourceBinding(
                    new RenderResourceId((ulong)(100 + index * 2)),
                    new RenderResourceId((ulong)(101 + index * 2)),
                    IndexCount: 36,
                    FirstIndex: 0,
                    BaseVertex: 0,
                    RendererRepresentation.Interactive,
                    GeometrySourceRevision: 1,
                    MaterialSourceRevision: 1)
            })
            .ToDictionary(item => item.Key, item => item.Binding, StringComparer.Ordinal);
    }

    private static Dictionary<string, HistoryMuseumRenderEntityIdentity> CreateEntityIdentities(
        GrandHallSpatialLayout layout) =>
        layout.Placements.Select((placement, index) => new
            {
                placement.ObjectKey,
                Identity = new HistoryMuseumRenderEntityIdentity(new RenderEntityId((ulong)(1_000 + index)))
            })
            .ToDictionary(item => item.ObjectKey, item => item.Identity, StringComparer.Ordinal);
}
