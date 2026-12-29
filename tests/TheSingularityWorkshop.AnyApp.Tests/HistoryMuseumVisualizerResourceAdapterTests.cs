using System.Numerics;
using System.Text.Json;
using TheSingularityWorkshop.Experiences.HistoryMuseum;
using TheSingularityWorkshop.Renderer;
using TheSingularityWorkshop.Renderer.VisualizeAdapter;
using TheSingularityWorkshop.Visualize;
using TheSingularityWorkshop.Visualize.GPU;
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
    public void ExperienceLayoutFlowsThroughRendererAndTheCatalogIntoVisualizeSubmission()
    {
        var layout = GrandHallSpatialLayout.CreateInitial();
        var geometry = CreateGeometry(layout.Revision);
        var material = new VisualizerMaterial(layout.Revision, new Vector4(0.4f, 0.55f, 0.7f, 1f));
        var resourceSet = HistoryMuseumVisualizerResourceAdapter.Create(
            layout,
            CreateBindings(layout, geometry, material));
        var identities = layout.Placements
            .Select((placement, index) => new
            {
                placement.ObjectKey,
                Identity = new HistoryMuseumRenderEntityIdentity(new RenderEntityId((ulong)(10_000 + index)))
            })
            .ToDictionary(item => item.ObjectKey, item => item.Identity, StringComparer.Ordinal);

        var scene = HistoryMuseumRenderSceneAdapter.Create(
            layout,
            resourceSet.RendererBindings,
            identities,
            sourceRevisionId: "grand-hall-fixture-blockout:revision-1");
        var rendererFrame = scene.CreateFrame(
            new RenderView(Vector3.Zero, Matrix4x4.Identity, Matrix4x4.Identity));
        var adapted = new RendererFrameAdapter().AdaptWithProvenance(rendererFrame);
        var submission = VisualizerFrameSubmissionExporter.Export(
            adapted.Frame,
            resourceSet.Catalog,
            new VisualizerFrameProvenance(
                adapted.SourceId,
                adapted.SourceRevision,
                adapted.SourceRevisionId,
                coordinateFrame: adapted.CoordinateFrame,
                spatialUnit: adapted.SpatialUnit));

        using var document = JsonDocument.Parse(submission);
        var root = document.RootElement;
        Assert.Equal(layout.SceneIdentity, root.GetProperty("source").GetProperty("sourceId").GetString());
        Assert.Equal((long)layout.Revision, root.GetProperty("source").GetProperty("sourceRevision").GetInt64());
        Assert.Equal("grand-hall-fixture-blockout:revision-1",
            root.GetProperty("source").GetProperty("sourceRevisionId").GetString());
        Assert.Equal(layout.Placements.Count, root.GetProperty("commands").GetArrayLength());
        Assert.Single(root.GetProperty("geometries").EnumerateArray());
        Assert.Single(root.GetProperty("materials").EnumerateArray());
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
