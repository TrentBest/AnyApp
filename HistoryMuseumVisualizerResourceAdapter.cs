using System.Numerics;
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
/// <summary>Host-assigned Visualize resource identities for one Experience content key.</summary>
public sealed record HistoryMuseumVisualizerResourceIds(
    VisualizerResourceId Geometry,
    VisualizerResourceId Material);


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

    /// <summary>
    /// Resolves an Experience-owned Grand Hall asset publication into the existing Visualize
    /// catalog and Renderer resource bindings. The host supplies all logical resource IDs.
    /// </summary>
    public static HistoryMuseumVisualizerResourceSet Create(
        GrandHallSpatialLayout layout,
        GrandHallAssetPublication publication,
        IReadOnlyDictionary<string, HistoryMuseumVisualizerResourceIds> resourceIdsByContentKey)
    {
        ArgumentNullException.ThrowIfNull(layout);
        ArgumentNullException.ThrowIfNull(publication);
        ArgumentNullException.ThrowIfNull(resourceIdsByContentKey);
        layout.Validate();

        if (!string.Equals(publication.Schema, GrandHallAssetCompiler.PublicationSchema, StringComparison.Ordinal) ||
            !string.Equals(publication.SceneIdentity, layout.SceneIdentity, StringComparison.Ordinal) ||
            publication.SceneRevision != layout.Revision ||
            !string.Equals(publication.CoordinateFrame, layout.CoordinateFrame, StringComparison.Ordinal) ||
            !string.Equals(publication.SpatialUnit, layout.SpatialUnit, StringComparison.Ordinal))
            throw new InvalidOperationException("Grand Hall asset publication must match the exact authored layout identity, revision, frame, and unit.");

        if (publication.Assets is null || publication.Assets.Count == 0 || string.IsNullOrWhiteSpace(publication.EvidenceClass))
            throw new InvalidOperationException("Grand Hall asset publication requires a non-empty asset set and evidence class.");

        var placementsByKey = layout.Placements.ToDictionary(item => item.ObjectKey, StringComparer.Ordinal);
        var assetsByKey = new Dictionary<string, GrandHallPublishedAsset>(StringComparer.Ordinal);
        foreach (var asset in publication.Assets)
        {
            if (asset is null || !assetsByKey.TryAdd(asset.ObjectKey, asset))
                throw new InvalidOperationException("Grand Hall asset publication contains a null or duplicate object identity.");
            if (!placementsByKey.TryGetValue(asset.ObjectKey, out var placement) ||
                !string.Equals(placement.ContentKey, asset.ContentKey, StringComparison.Ordinal) ||
                asset.SourceRevision != layout.Revision)
                throw new InvalidOperationException($"Grand Hall asset '{asset.ObjectKey}' does not match its authored placement or source revision.");
            if (string.IsNullOrWhiteSpace(asset.ContentDigest) || asset.ContentDigest.Length != 64 || !asset.ContentDigest.All(Uri.IsHexDigit))
                throw new InvalidOperationException($"Grand Hall asset '{asset.ObjectKey}' has an invalid SHA-256 content digest.");
        }
        if (assetsByKey.Count != placementsByKey.Count ||
            placementsByKey.Keys.Any(key => !assetsByKey.ContainsKey(key)))
            throw new InvalidOperationException("Grand Hall asset publication must exactly cover every authored object.");

        var requiredContentKeys = layout.Placements.Select(item => item.ContentKey)
            .ToHashSet(StringComparer.Ordinal);
        var suppliedContentKeys = resourceIdsByContentKey.Keys.ToHashSet(StringComparer.Ordinal);
        if (!requiredContentKeys.SetEquals(suppliedContentKeys))
            throw new InvalidOperationException("Host Visualize resource IDs must exactly cover the authored Grand Hall ContentKeys.");

        var orderedAssets = layout.Placements.Select(item => assetsByKey[item.ObjectKey]).ToArray();
        var firstGeometry = orderedAssets[0].Geometry
            ?? throw new InvalidOperationException("Grand Hall asset geometry cannot be null.");
        foreach (var group in orderedAssets.GroupBy(item => item.ContentKey, StringComparer.Ordinal))
        {
            var firstMaterial = group.First().Material;
            if (firstMaterial is null || group.Any(item => item.Material != firstMaterial))
                throw new InvalidOperationException($"Grand Hall ContentKey '{group.Key}' resolves to conflicting material payloads.");
        }
        if (!string.Equals(firstGeometry.Schema, GrandHallAssetCompiler.GeometrySchema, StringComparison.Ordinal) ||
            string.IsNullOrWhiteSpace(firstGeometry.GeometryIdentity) || firstGeometry.Vertices.Count == 0 ||
            firstGeometry.Indices.Count == 0 || firstGeometry.Indices.Count % 3 != 0)
            throw new InvalidOperationException("Grand Hall geometry payload has an unsupported schema or invalid triangle data.");
        if (firstGeometry.Indices.Any(index => index < 0 || index >= firstGeometry.Vertices.Count) ||
            firstGeometry.Vertices.Any(vertex => vertex is null ||
                !double.IsFinite(vertex.XMetres) || !double.IsFinite(vertex.YMetres) || !double.IsFinite(vertex.ZMetres)))
            throw new InvalidOperationException("Grand Hall geometry payload contains invalid vertices or indices.");
        foreach (var asset in orderedAssets)
        {
            if (asset.Geometry is null || asset.Material is null ||
                !string.Equals(asset.Geometry.GeometryIdentity, firstGeometry.GeometryIdentity, StringComparison.Ordinal) ||
                !asset.Geometry.Vertices.SequenceEqual(firstGeometry.Vertices) ||
                !asset.Geometry.Indices.SequenceEqual(firstGeometry.Indices) ||
                !string.Equals(asset.Geometry.CoordinateFrame, layout.CoordinateFrame, StringComparison.Ordinal) ||
                !string.Equals(asset.Geometry.SpatialUnit, layout.SpatialUnit, StringComparison.Ordinal))
                throw new InvalidOperationException("Grand Hall assets must share one exact canonical geometry payload for the current host resource bridge.");
        }

        var idBindings = resourceIdsByContentKey.Values.ToArray();
        if (idBindings.Any(item => item is null))
            throw new InvalidOperationException("Grand Hall host resource identity bindings cannot contain null entries.");
        var firstGeometryId = idBindings[0].Geometry;
        if (!firstGeometryId.IsValid || idBindings.Any(item => item.Geometry != firstGeometryId))
            throw new InvalidOperationException("The shared Grand Hall unit-box geometry requires one valid host-assigned Visualize resource ID.");

        var geometry = CreateVisualizerGeometry(publication.SceneRevision, firstGeometry);
        var materialIdsByIdentity = new Dictionary<string, VisualizerResourceId>(StringComparer.Ordinal);
        var materialPayloadsByIdentity = new Dictionary<string, GrandHallMaterialPayload>(StringComparer.Ordinal);
        var materialsByIdentity = new Dictionary<string, VisualizerMaterial>(StringComparer.Ordinal);
        var bindings = new Dictionary<string, HistoryMuseumVisualizerResourceBinding>(StringComparer.Ordinal);
        var usedMaterialIds = new HashSet<VisualizerResourceId>();

        foreach (var contentKey in requiredContentKeys)
        {
            var asset = orderedAssets.First(item => string.Equals(item.ContentKey, contentKey, StringComparison.Ordinal));
            var idBinding = resourceIdsByContentKey[contentKey];
            if (!idBinding.Geometry.IsValid || !idBinding.Material.IsValid)
                throw new InvalidOperationException($"Grand Hall ContentKey '{contentKey}' requires valid host resource IDs.");
            if (idBinding.Material == firstGeometryId)
                throw new InvalidOperationException("Grand Hall geometry and material resource IDs must not overlap.");
            if (!string.Equals(asset.Geometry.Schema, GrandHallAssetCompiler.GeometrySchema, StringComparison.Ordinal) ||
                !string.Equals(asset.Material.Schema, GrandHallAssetCompiler.MaterialSchema, StringComparison.Ordinal) ||
                string.IsNullOrWhiteSpace(asset.Material.MaterialIdentity) || asset.Material.Revision == 0 ||
                asset.Material.Revision > publication.SceneRevision ||
                !double.IsFinite(asset.Material.Metallic) || asset.Material.Metallic is < 0 or > 1 ||
                !double.IsFinite(asset.Material.Roughness) || asset.Material.Roughness is < 0 or > 1)
                throw new InvalidOperationException($"Grand Hall asset '{asset.ObjectKey}' has invalid material or schema metadata.");
            if (!string.Equals(asset.Material.ColorSpace, "sRGB", StringComparison.Ordinal))
                throw new InvalidOperationException($"Grand Hall material '{asset.Material.MaterialIdentity}' uses an unsupported color space.");

            if (materialIdsByIdentity.TryGetValue(asset.Material.MaterialIdentity, out var existingId))
            {
                if (existingId != idBinding.Material ||
                    materialPayloadsByIdentity[asset.Material.MaterialIdentity] != asset.Material)
                    throw new InvalidOperationException($"Grand Hall material '{asset.Material.MaterialIdentity}' must keep one resource identity and exact payload.");
            }
            else
            {
                if (!usedMaterialIds.Add(idBinding.Material))
                    throw new InvalidOperationException("Distinct Grand Hall materials cannot share one host resource ID.");
                materialIdsByIdentity.Add(asset.Material.MaterialIdentity, idBinding.Material);
                materialPayloadsByIdentity.Add(asset.Material.MaterialIdentity, asset.Material);
                materialsByIdentity.Add(asset.Material.MaterialIdentity, CreateVisualizerMaterial(asset.Material));
            }

            var material = materialsByIdentity[asset.Material.MaterialIdentity];
            bindings.Add(contentKey, new HistoryMuseumVisualizerResourceBinding(
                idBinding.Geometry,
                geometry,
                idBinding.Material,
                material,
                geometry.Indices.Count,
                FirstIndex: 0,
                BaseVertex: 0,
                RendererRepresentation.Interactive,
                GeometrySourceRevision: checked((long)publication.SceneRevision),
                MaterialSourceRevision: checked((long)asset.Material.Revision)));
        }

        return Create(layout, bindings);
    }

    private static VisualizerGeometry CreateVisualizerGeometry(ulong revision, GrandHallMeshPayload mesh)
    {
        var vertices = new List<VisualizerVertex>();
        var indices = new List<uint>();
        for (var index = 0; index < mesh.Indices.Count; index += 3)
        {
            var a = ToVector(mesh.Vertices[mesh.Indices[index]]);
            var b = ToVector(mesh.Vertices[mesh.Indices[index + 1]]);
            var c = ToVector(mesh.Vertices[mesh.Indices[index + 2]]);
            var normal = Vector3.Cross(b - a, c - a);
            if (normal.LengthSquared() <= 1e-12f)
                throw new InvalidOperationException("Grand Hall unit-box geometry contains a degenerate triangle.");
            normal = Vector3.Normalize(normal);
            AddVertex(a, normal);
            AddVertex(b, normal);
            AddVertex(c, normal);
        }

        return new VisualizerGeometry(revision, vertices, indices);

        void AddVertex(Vector3 position, Vector3 normal)
        {
            var uv = new Vector2(position.X + 0.5f, position.Z + 0.5f);
            indices.Add(checked((uint)vertices.Count));
            vertices.Add(new VisualizerVertex(position, normal, uv, Vector4.One));
        }
    }

    private static Vector3 ToVector(GrandHallMeshVertex vertex) =>
        new((float)vertex.XMetres, (float)vertex.YMetres, (float)vertex.ZMetres);

    private static VisualizerMaterial CreateVisualizerMaterial(GrandHallMaterialPayload material)
    {
        var color = material.BaseColorRgba;
        var red = SrgbToLinear((byte)(color >> 24));
        var green = SrgbToLinear((byte)(color >> 16));
        var blue = SrgbToLinear((byte)(color >> 8));
        var alpha = (byte)color / 255f;
        // The current Visualize material contract accepts linear base color only. Metallic and
        // roughness remain preserved in the Experience payload until Visualize supports them.
        return new VisualizerMaterial(material.Revision, new Vector4(red, green, blue, alpha));
    }

    private static float SrgbToLinear(byte channel)
    {
        var value = channel / 255f;
        return value <= 0.04045f
            ? value / 12.92f
            : MathF.Pow((value + 0.055f) / 1.055f, 2.4f);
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
