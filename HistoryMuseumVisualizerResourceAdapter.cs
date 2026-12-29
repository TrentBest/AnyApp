using TheSingularityWorkshop.Experiences.HistoryMuseum;
using TheSingularityWorkshop.Renderer;
using TheSingularityWorkshop.Visualize;

namespace TheSingularityWorkshop.AnyApp;

/// <summary>
/// Explicit host-resolved CPU content for one Experience-authored Grand Hall content key.
/// Resource IDs are shared numerically across Renderer and Visualize; the content itself is
/// supplied by the host and is never inferred from the logical content key.
/// </summary>
public sealed record HistoryMuseumVisualizerResourceBinding(
    VisualizerResourceId Geometry,
    VisualizerGeometry GeometryContent,
    VisualizerResourceId Material,
    VisualizerMaterial MaterialContent,
    int IndexCount,
    int FirstIndex,
    int BaseVertex,
    RendererRepresentation Representation,
    long GeometrySourceRevision,
    long MaterialSourceRevision);

/// <summary>
/// The validated Visualize catalog and matching Renderer bindings produced from one exact
/// Experience content-key map.
/// </summary>
public sealed record HistoryMuseumVisualizerResourceSet(
    VisualizerResourceCatalog Catalog,
    IReadOnlyDictionary<string, HistoryMuseumRenderResourceBinding> RendererBindings);

/// <summary>
/// Bridges explicitly supplied Grand Hall CPU geometry/material content into Visualize's
/// existing resource catalog while producing Renderer resource identities from the same IDs.
/// This is a host-side content bridge, not an asset loader or a source of production art.
/// </summary>
public static class HistoryMuseumVisualizerResourceAdapter
{
    public static HistoryMuseumVisualizerResourceSet Create(
        GrandHallSpatialLayout layout,
        IReadOnlyDictionary<string, HistoryMuseumVisualizerResourceBinding> contentBindings)
    {
        ArgumentNullException.ThrowIfNull(layout);
        ArgumentNullException.ThrowIfNull(contentBindings);
        layout.Validate();
        if (layout.Revision > long.MaxValue)
            throw new ArgumentOutOfRangeException(nameof(layout), "The authored scene revision exceeds Renderer revision capacity.");

        var requiredKeys = layout.Placements
            .Select(placement => placement.ContentKey)
            .ToHashSet(StringComparer.Ordinal);
        var suppliedKeys = contentBindings.Keys.ToHashSet(StringComparer.Ordinal);
        var missing = requiredKeys.Where(key => !suppliedKeys.Contains(key)).ToArray();
        var unexpected = suppliedKeys.Where(key => !requiredKeys.Contains(key)).ToArray();
        if (missing.Length > 0 || unexpected.Length > 0)
        {
            throw new InvalidOperationException(
                "Grand Hall Visualize content bindings must exactly cover the authored schedule. " +
                $"Missing: [{string.Join(", ", missing)}]. Unexpected: [{string.Join(", ", unexpected)}].");
        }

        var geometryById = new Dictionary<VisualizerResourceId, VisualizerGeometry>();
        var materialById = new Dictionary<VisualizerResourceId, VisualizerMaterial>();
        var rendererBindings = new Dictionary<string, HistoryMuseumRenderResourceBinding>(StringComparer.Ordinal);
        var geometryIds = new HashSet<VisualizerResourceId>();
        var materialIds = new HashSet<VisualizerResourceId>();

        foreach (var key in requiredKeys)
        {
            var binding = contentBindings[key]
                ?? throw new InvalidOperationException($"Grand Hall content '{key}' has a null Visualize binding.");

            if (!binding.Geometry.IsValid || !binding.Material.IsValid)
                throw new InvalidOperationException($"Grand Hall content '{key}' requires valid Visualize geometry and material IDs.");
            ArgumentNullException.ThrowIfNull(binding.GeometryContent);
            ArgumentNullException.ThrowIfNull(binding.MaterialContent);

            if (binding.Geometry.Value == binding.Material.Value)
                throw new InvalidOperationException($"Grand Hall content '{key}' cannot reuse one resource ID for geometry and material.");
            if (binding.GeometrySourceRevision < 0 || binding.MaterialSourceRevision < 0 ||
                binding.GeometrySourceRevision > (long)layout.Revision ||
                binding.MaterialSourceRevision > (long)layout.Revision)
            {
                throw new InvalidOperationException(
                    $"Grand Hall content '{key}' resource revisions must be non-negative and no newer than scene revision {layout.Revision}.");
            }

            if (binding.GeometryContent.Revision != (ulong)binding.GeometrySourceRevision)
                throw new InvalidOperationException($"Grand Hall geometry '{key}' content revision does not match its Renderer source revision.");
            if (binding.MaterialContent.Revision != (ulong)binding.MaterialSourceRevision)
                throw new InvalidOperationException($"Grand Hall material '{key}' content revision does not match its Renderer source revision.");

            ValidateDrawRange(key, binding);

            geometryIds.Add(binding.Geometry);
            materialIds.Add(binding.Material);

            AddOrValidate(geometryById, binding.Geometry, binding.GeometryContent, key);
            AddOrValidate(materialById, binding.Material, binding.MaterialContent, key);

            rendererBindings.Add(key, new HistoryMuseumRenderResourceBinding(
                new RenderResourceId(binding.Geometry.Value),
                new RenderResourceId(binding.Material.Value),
                binding.IndexCount,
                binding.FirstIndex,
                binding.BaseVertex,
                binding.Representation,
                binding.GeometrySourceRevision,
                binding.MaterialSourceRevision));
        }

        if (geometryIds.Overlaps(materialIds))
            throw new InvalidOperationException("Grand Hall Visualize resource IDs must be unique across geometry and material kinds.");

        // All input has been validated before mutating the catalog, so malformed bindings cannot
        // leave a partially populated catalog behind.
        var catalog = new VisualizerResourceCatalog();
        foreach (var pair in geometryById)
            catalog.SetGeometry(pair.Key, pair.Value);
        foreach (var pair in materialById)
            catalog.SetMaterial(pair.Key, pair.Value);

        return new HistoryMuseumVisualizerResourceSet(catalog, rendererBindings);
    }

    private static void ValidateDrawRange(string key, HistoryMuseumVisualizerResourceBinding binding)
    {
        if (binding.FirstIndex < 0 || binding.IndexCount <= 0 ||
            (long)binding.FirstIndex + binding.IndexCount > binding.GeometryContent.Indices.Count)
        {
            throw new InvalidOperationException($"Grand Hall content '{key}' has a draw range outside its geometry index buffer.");
        }

        for (var index = binding.FirstIndex; index < binding.FirstIndex + binding.IndexCount; index++)
        {
            var vertexIndex = (long)binding.GeometryContent.Indices[index] + binding.BaseVertex;
            if (vertexIndex < 0 || vertexIndex >= binding.GeometryContent.Vertices.Count)
                throw new InvalidOperationException($"Grand Hall content '{key}' has a draw range that references a missing vertex.");
        }
    }

    private static void AddOrValidate<T>(
        IDictionary<VisualizerResourceId, T> resources,
        VisualizerResourceId id,
        T content,
        string key)
        where T : class
    {
        if (resources.TryGetValue(id, out var existing))
        {
            var sameContent = typeof(T) == typeof(VisualizerGeometry)
                ? ReferenceEquals(existing, content)
                : Equals(existing, content);
            if (!sameContent)
                throw new InvalidOperationException(
                    $"Grand Hall resource '{id.Value}' is assigned conflicting content by '{key}'.");
            return;
        }

        resources.Add(id, content);
    }
}
