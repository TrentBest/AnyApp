using System.Numerics;
using TheSingularityWorkshop.Experiences.HistoryMuseum;
using TheSingularityWorkshop.Renderer;

namespace TheSingularityWorkshop.AnyApp;

/// <summary>
/// Renderer-owned resource and entity identities resolved for one Experience-authored logical
/// museum content key. The host supplies these identities; this adapter never fabricates assets.
/// </summary>
public sealed record HistoryMuseumRenderResourceBinding(
    RenderEntityId Entity,
    RenderResourceId Geometry,
    RenderResourceId Material,
    int IndexCount,
    int FirstIndex,
    int BaseVertex,
    RendererRepresentation Representation,
    long GeometrySourceRevision,
    long MaterialSourceRevision,
    RenderEntityPartId PartId = default);

/// <summary>
/// Projects the History Museum's authored placement schedule into Renderer source data.
/// Experience owns content identity and placement; the host supplies resource resolution;
/// Renderer owns the resulting scene snapshot contract and subsequent representation policy.
/// </summary>
/// <remarks>
/// A missing logical-content binding is a hard failure. ContentKey is not interpreted as a
/// geometry/material ID, and no placeholder resources or draw ranges are generated here.
/// </remarks>
public static class HistoryMuseumRenderSceneAdapter
{
    public static RenderSceneSnapshot Create(
        GrandHallSpatialLayout layout,
        IReadOnlyDictionary<string, HistoryMuseumRenderResourceBinding> resourceBindings,
        GrandHallDefinition? definition = null,
        string? sourceRevisionId = null)
    {
        ArgumentNullException.ThrowIfNull(layout);
        ArgumentNullException.ThrowIfNull(resourceBindings);
        layout.Validate(definition);

        if (layout.Revision > long.MaxValue)
            throw new ArgumentOutOfRangeException(nameof(layout), "The authored scene revision exceeds Renderer revision capacity.");

        var sourceRevision = (long)layout.Revision;
        var entities = new List<RenderSceneEntity>(layout.Placements.Count);
        var resources = new Dictionary<RenderResourceId, RenderSceneResource>();
        var entityIdentities = new HashSet<RenderEntityId>();
        var requiredContentKeys = layout.Placements
            .Select(placement => placement.ContentKey)
            .ToHashSet(StringComparer.Ordinal);

        foreach (var contentKey in requiredContentKeys)
        {
            if (!resourceBindings.ContainsKey(contentKey))
                throw new InvalidOperationException(
                    $"Grand Hall content '{contentKey}' has no host-resolved Renderer resource binding.");
        }

        var unexpected = resourceBindings.Keys
            .Where(key => !requiredContentKeys.Contains(key))
            .ToArray();
        if (unexpected.Length > 0)
            throw new InvalidOperationException(
                $"Renderer resource bindings contain unused Grand Hall content keys: {string.Join(", ", unexpected)}.");

        foreach (var placement in layout.Placements)
        {
            var binding = resourceBindings[placement.ContentKey]
                ?? throw new InvalidOperationException(
                    $"Grand Hall content '{placement.ContentKey}' has a null Renderer resource binding.");

            if (!binding.Entity.IsValid)
                throw new InvalidOperationException($"Grand Hall object '{placement.ObjectKey}' requires a source-assigned Renderer entity identity.");
            if (!entityIdentities.Add(binding.Entity))
                throw new InvalidOperationException(
                    $"Renderer entity identity '{binding.Entity.Value}' is assigned to more than one Grand Hall placement.");
            if (!binding.Geometry.IsValid || !binding.Material.IsValid)
                throw new InvalidOperationException(
                    $"Grand Hall content '{placement.ContentKey}' requires resolved geometry and material resources.");

            AddResource(resources, binding.Geometry, RenderSceneResourceKind.Geometry,
                binding.GeometrySourceRevision, sourceRevision, placement.ContentKey);
            AddResource(resources, binding.Material, RenderSceneResourceKind.Material,
                binding.MaterialSourceRevision, sourceRevision, placement.ContentKey);

            var yawRadians = (float)(placement.YawDegrees * (Math.PI / 180d));
            var transform =
                Matrix4x4.CreateScale(
                    (float)placement.Size.WidthMetres,
                    (float)placement.Size.HeightMetres,
                    (float)placement.Size.DepthMetres) *
                Matrix4x4.CreateRotationY(yawRadians) *
                Matrix4x4.CreateTranslation(
                    (float)placement.Center.XMetres,
                    (float)placement.Center.YMetres,
                    (float)placement.Center.ZMetres);

            entities.Add(new RenderSceneEntity(
                binding.Entity,
                $"history-museum.{placement.Kind.ToString().ToLowerInvariant()}",
                transform,
                binding.Geometry,
                binding.Material,
                binding.IndexCount,
                binding.FirstIndex,
                binding.BaseVertex,
                binding.Representation,
                partId: binding.PartId));
        }

        return new RenderSceneSnapshot(
            layout.SceneIdentity,
            sourceRevision,
            layout.CoordinateFrame,
            layout.SpatialUnit,
            entities,
            resources.Values,
            sourceRevisionId);
    }

    private static void AddResource(
        IDictionary<RenderResourceId, RenderSceneResource> resources,
        RenderResourceId id,
        RenderSceneResourceKind kind,
        long resourceRevision,
        long sceneRevision,
        string contentKey)
    {
        if (resourceRevision < 0 || resourceRevision > sceneRevision)
            throw new InvalidOperationException(
                $"Resource '{id.Value}' for '{contentKey}' must have a non-negative source revision no newer than scene revision {sceneRevision}.");

        var resource = new RenderSceneResource(id, kind, resourceRevision);
        if (resources.TryGetValue(id, out var existing))
        {
            if (existing != resource)
                throw new InvalidOperationException(
                    $"Renderer resource '{id.Value}' has conflicting kind or source revision assignments.");
            return;
        }

        resources.Add(id, resource);
    }
}
