using System.Numerics;
using TheSingularityWorkshop.Experiences.HistoryMuseum;
using TheSingularityWorkshop.Renderer;
using TheSingularityWorkshop.Visualize;
using Xunit;

namespace TheSingularityWorkshop.AnyApp.Tests;

public sealed class HistoryMuseumVisualizerResourceAdapterTests
{
    [Fact]
    public void CreatePopulatesActualCatalogAndProducesMatchingRendererBindings()
    {
        var layout = GrandHallSpatialLayout.CreateInitial();
        var geometry = CreateGeometry(layout.Revision);
        var material = new VisualizerMaterial(layout.Revision, new Vector4(0.2f, 0.6f, 0.9f, 1f));
        var bindings = CreateBindings(layout, geometry, material);

        var result = HistoryMuseumVisualizerResourceAdapter.Create(layout, bindings);

        Assert.Same(geometry, AssertResourceGeometry(result.Catalog, 1));
        Assert.Equal(material, AssertResourceMaterial(result.Catalog, 2));
        Assert.Equal(bindings.Count, result.RendererBindings.Count);
        foreach (var binding in result.RendererBindings.Values)
        {
            Assert.Equal(new RenderResourceId(1), binding.Geometry);
            Assert.Equal(new RenderResourceId(2), binding.Material);
            Assert.Equal(3, binding.IndexCount);
            Assert.Equal((long)layout.Revision, binding.GeometrySourceRevision);
            Assert.Equal((long)layout.Revision, binding.MaterialSourceRevision);
        }
    }

    [Fact]
    public void CreateRejectsMissingAndUnexpectedAuthoredContentKeys()
    {
        var layout = GrandHallSpatialLayout.CreateInitial();
        var bindings = CreateBindings(
            layout,
            CreateGeometry(layout.Revision),
            new VisualizerMaterial(layout.Revision, Vector4.One));

        var missing = new Dictionary<string, HistoryMuseumVisualizerResourceBinding>(bindings);
        missing.Remove(missing.Keys.First());
        Assert.Throws<InvalidOperationException>(() =>
            HistoryMuseumVisualizerResourceAdapter.Create(layout, missing));

        var unexpected = new Dictionary<string, HistoryMuseumVisualizerResourceBinding>(bindings)
        {
            ["not-authored-by-experience"] = bindings.Values.First()
        };
        Assert.Throws<InvalidOperationException>(() =>
            HistoryMuseumVisualizerResourceAdapter.Create(layout, unexpected));
    }

    [Fact]
    public void CreateRejectsRevisionMismatchInvalidDrawRangeAndCrossKindIdentityReuse()
    {
        var layout = GrandHallSpatialLayout.CreateInitial();
        var geometry = CreateGeometry(layout.Revision);
        var material = new VisualizerMaterial(layout.Revision, Vector4.One);
        var bindings = CreateBindings(layout, geometry, material);
        var firstKey = bindings.Keys.First();

        bindings[firstKey] = bindings[firstKey] with
        {
            GeometryContent = CreateGeometry(layout.Revision + 1)
        };
        Assert.Throws<InvalidOperationException>(() =>
            HistoryMuseumVisualizerResourceAdapter.Create(layout, bindings));

        bindings = CreateBindings(layout, geometry, material);
        bindings[firstKey] = bindings[firstKey] with { IndexCount = 4 };
        Assert.Throws<InvalidOperationException>(() =>
            HistoryMuseumVisualizerResourceAdapter.Create(layout, bindings));

        bindings = CreateBindings(layout, geometry, material);
        bindings[firstKey] = bindings[firstKey] with { Material = new VisualizerResourceId(1) };
        Assert.Throws<InvalidOperationException>(() =>
            HistoryMuseumVisualizerResourceAdapter.Create(layout, bindings));
    }

    [Fact]
    public void CreateRejectsConflictingContentForAReusedGeometryIdentity()
    {
        var layout = GrandHallSpatialLayout.CreateInitial();
        var geometry = CreateGeometry(layout.Revision);
        var material = new VisualizerMaterial(layout.Revision, Vector4.One);
        var bindings = CreateBindings(layout, geometry, material);
        var secondKey = bindings.Keys.Skip(1).First();

        bindings[secondKey] = bindings[secondKey] with
        {
            GeometryContent = CreateGeometry(layout.Revision, 0.25f)
        };

        Assert.Throws<InvalidOperationException>(() =>
            HistoryMuseumVisualizerResourceAdapter.Create(layout, bindings));
    }

    private static Dictionary<string, HistoryMuseumVisualizerResourceBinding> CreateBindings(
        GrandHallSpatialLayout layout,
        VisualizerGeometry geometry,
        VisualizerMaterial material)
    {
        var binding = new HistoryMuseumVisualizerResourceBinding(
            new VisualizerResourceId(1),
            geometry,
            new VisualizerResourceId(2),
            material,
            IndexCount: 3,
            FirstIndex: 0,
            BaseVertex: 0,
            RendererRepresentation.Interactive,
            GeometrySourceRevision: (long)layout.Revision,
            MaterialSourceRevision: (long)layout.Revision);

        return layout.Placements
            .Select(placement => placement.ContentKey)
            .Distinct(StringComparer.Ordinal)
            .ToDictionary(key => key, _ => binding, StringComparer.Ordinal);
    }

    private static VisualizerGeometry CreateGeometry(ulong revision, float offset = 0) =>
        new(
            revision,
            [
                new VisualizerVertex(new Vector3(-0.5f + offset, -0.5f, 0), Vector3.UnitZ, Vector2.Zero, Vector4.One),
                new VisualizerVertex(new Vector3(0.5f + offset, -0.5f, 0), Vector3.UnitZ, Vector2.UnitX, Vector4.One),
                new VisualizerVertex(new Vector3(offset, 0.5f, 0), Vector3.UnitZ, Vector2.UnitY, Vector4.One)
            ],
            [0, 1, 2]);

    private static VisualizerGeometry? AssertResourceGeometry(VisualizerResourceCatalog catalog, ulong id)
    {
        Assert.True(catalog.TryGetGeometry(new VisualizerResourceId(id), out var geometry));
        return geometry;
    }

    private static VisualizerMaterial? AssertResourceMaterial(VisualizerResourceCatalog catalog, ulong id)
    {
        Assert.True(catalog.TryGetMaterial(new VisualizerResourceId(id), out var material));
        return material;
    }
}
