using System.Numerics;
using TheSingularityWorkshop.Experiences.HistoryMuseum;

namespace TheSingularityWorkshop.AnyApp;

/// <summary>
/// Host-authored 3D panel bounds for one Experience-owned museum GUI surface.
/// The Experience supplies identity; the host supplies physical placement and dimensions.
/// </summary>
public sealed record HistoryMuseumPanelPlacement(
    string SurfaceId,
    string CoordinateFrame,
    string SpatialUnit,
    Vector3 Minimum,
    Vector3 Maximum);

/// <summary>
/// Converts the Experience-owned Grand Hall layout into host collision and GUI target inputs.
/// No scene geometry, GUI tree, renderer resource, or executable capability is created here.
/// </summary>
public static class HistoryMuseumHostLayout
{
    public static FirstPersonRoomConstraint CreateRoomConstraint(
        GrandHallDefinition definition,
        double visitorHalfExtent = 0.3d)
    {
        ArgumentNullException.ThrowIfNull(definition);
        definition.Validate();

        // The spatial schedule is the single source for physical podium placements.
        // This convenience overload keeps callers on the canonical Experience-authored layout.
        var spatialLayout = GrandHallSpatialLayout.CreateInitial(definition);
        return CreateRoomConstraint(definition, spatialLayout, visitorHalfExtent);
    }

    public static FirstPersonRoomConstraint CreateRoomConstraint(
        GrandHallDefinition definition,
        GrandHallSpatialLayout spatialLayout,
        double visitorHalfExtent = 0.3d)
    {
        ArgumentNullException.ThrowIfNull(definition);
        ArgumentNullException.ThrowIfNull(spatialLayout);
        definition.Validate();
        spatialLayout.Validate(definition);

        var obstacles = spatialLayout.Placements
            .Where(placement => placement.Kind == MuseumSpatialElementKind.Podium)
            .Select(placement => new FirstPersonObstacle(
                placement.Center.XMetres - placement.Size.WidthMetres / 2d,
                placement.Center.ZMetres - placement.Size.DepthMetres / 2d,
                placement.Center.XMetres + placement.Size.WidthMetres / 2d,
                placement.Center.ZMetres + placement.Size.DepthMetres / 2d))
            .ToArray();

        return new FirstPersonRoomConstraint(
            0d, 0d, definition.WidthMetres, definition.DepthMetres,
            visitorHalfExtent, obstacles);
    }

    public static IReadOnlyList<FirstPersonWorldTarget> CreateWorldTargets(
        GrandHallDefinition definition,
        string coordinateFrame,
        string spatialUnit,
        IEnumerable<HistoryMuseumPanelPlacement> panelPlacements)
    {
        ArgumentNullException.ThrowIfNull(definition);
        ArgumentException.ThrowIfNullOrWhiteSpace(coordinateFrame);
        ArgumentException.ThrowIfNullOrWhiteSpace(spatialUnit);
        ArgumentNullException.ThrowIfNull(panelPlacements);
        definition.Validate();

        var placements = panelPlacements.ToArray();
        if (placements.Any(item => item is null))
            throw new ArgumentException("Panel placements cannot contain null entries.", nameof(panelPlacements));

        var expected = definition.Podiums.SelectMany(podium => podium.Surfaces)
            .ToDictionary(surface => surface.SurfaceKey, StringComparer.Ordinal);
        var actual = new HashSet<string>(StringComparer.Ordinal);
        var results = new List<FirstPersonWorldTarget>(placements.Length);

        foreach (var placement in placements)
        {
            if (!string.Equals(placement.CoordinateFrame, coordinateFrame, StringComparison.Ordinal) ||
                !string.Equals(placement.SpatialUnit, spatialUnit, StringComparison.Ordinal))
                throw new InvalidOperationException("Every museum panel placement must use the host observer coordinate frame and unit.");

            if (!expected.TryGetValue(placement.SurfaceId, out var surface))
                throw new InvalidOperationException($"Panel placement references unknown museum surface '{placement.SurfaceId}'.");
            if (!actual.Add(placement.SurfaceId))
                throw new InvalidOperationException($"Museum surface '{placement.SurfaceId}' has more than one host panel placement.");

            var target = new FirstPersonWorldTarget(
                coordinateFrame, spatialUnit, surface.SurfaceKey, surface.TargetKey,
                placement.Minimum, placement.Maximum);
            target.Validate();
            results.Add(target);
        }

        if (actual.Count != expected.Count)
        {
            var missing = expected.Keys.Where(key => !actual.Contains(key));
            throw new InvalidOperationException(
                $"Every authored museum GUI surface requires exactly one host panel placement. Missing: {string.Join(", ", missing)}.");
        }

        return results;
    }
}
