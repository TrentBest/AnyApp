using System.Numerics;
using TheSingularityWorkshop.Experiences.HistoryMuseum;
using Xunit;

namespace TheSingularityWorkshop.AnyApp.Tests;

public sealed class HistoryMuseumHostLayoutTests
{
    private const string Frame = "history-museum.grand-hall.local-right-handed";
    private const string Unit = "meters";

    [Fact]
    public void CreateRoomConstraintConsumesExperiencePodiumFootprints()
    {
        var definition = GrandHallDefinition.CreateInitial();
        var constraint = HistoryMuseumHostLayout.CreateRoomConstraint(definition, 0.3d);

        // Castle Sieges podium is centered at (7, 19), with a 1.6 m × 1.2 m footprint.
        var resolved = constraint.Constrain(5.5d, 19d, 7d, 19d);

        Assert.Equal(5.9d, resolved.X, 8);
        Assert.Equal(19d, resolved.Z, 8);
        Assert.Equal(40d, constraint.MaxX);
        Assert.Equal(28d, constraint.MaxZ);
    }

    [Fact]
    public void CreateRoomConstraintUsesTheValidatedSpatialPlacementSchedule()
    {
        var definition = GrandHallDefinition.CreateInitial();
        var podiums = definition.Podiums
            .Select(podium => podium.PodiumKey == "castle-sieges"
                ? podium with { Anchor = new MuseumPoint2(10d, 20d) }
                : podium)
            .ToArray();
        var movedDefinition = definition with { Podiums = podiums };
        var spatialLayout = GrandHallSpatialLayout.CreateInitial(movedDefinition);

        var constraint = HistoryMuseumHostLayout.CreateRoomConstraint(
            movedDefinition, spatialLayout, visitorHalfExtent: 0.3d);
        var resolved = constraint.Constrain(8.5d, 20d, 10d, 20d);

        Assert.Equal(8.9d, resolved.X, 8);
        Assert.Equal(20d, resolved.Z, 8);
    }

    [Fact]
    public void CreateRoomConstraintRejectsSpatialLayoutThatDoesNotMatchTheRoom()
    {
        var definition = GrandHallDefinition.CreateInitial();
        var spatialLayout = GrandHallSpatialLayout.CreateInitial(definition);
        var incomplete = spatialLayout with
        {
            Placements = spatialLayout.Placements
                .Where(item => item.Kind != MuseumSpatialElementKind.Podium)
                .ToArray()
        };

        Assert.Throws<InvalidOperationException>(() =>
            HistoryMuseumHostLayout.CreateRoomConstraint(definition, incomplete));
    }

    [Fact]
    public void CreateWorldTargetsMapsEveryAuthoredSurfaceToHostPlacedPanelBounds()
    {
        var definition = GrandHallDefinition.CreateInitial();
        var placements = definition.Podiums.SelectMany((podium, index) => podium.Surfaces.Select(surface =>
            new HistoryMuseumPanelPlacement(
                surface.SurfaceKey, Frame, Unit,
                new Vector3(index * 3f - 0.5f, 1f, -4f),
                new Vector3(index * 3f + 0.5f, 2f, -3f)))).ToArray();

        var targets = HistoryMuseumHostLayout.CreateWorldTargets(
            definition, Frame, Unit, placements);

        Assert.Equal(definition.Podiums.Sum(podium => podium.Surfaces.Count), targets.Count);
        var castleSurface = definition.Podiums.Single(podium => podium.PodiumKey == "castle-sieges").Surfaces.Single();
        var castleTarget = Assert.Single(targets.Where(target => target.SurfaceId == castleSurface.SurfaceKey));
        Assert.Equal(castleSurface.TargetKey, castleTarget.TargetId);
        Assert.Equal(Frame, castleTarget.CoordinateFrame);
        Assert.Equal(Unit, castleTarget.SpatialUnit);
    }

    [Fact]
    public void CreateWorldTargetsRejectsMissingOrDuplicateSurfacePlacement()
    {
        var definition = GrandHallDefinition.CreateInitial();
        var surface = definition.Podiums[0].Surfaces[0];
        var placement = Placement(surface.SurfaceKey);

        Assert.Throws<InvalidOperationException>(() =>
            HistoryMuseumHostLayout.CreateWorldTargets(definition, Frame, Unit, [placement]));

        Assert.Throws<InvalidOperationException>(() =>
            HistoryMuseumHostLayout.CreateWorldTargets(definition, Frame, Unit, [placement, placement]));
    }

    [Fact]
    public void CreateWorldTargetsRejectsUnknownSurfaceAndMismatchedCoordinateFrame()
    {
        var definition = GrandHallDefinition.CreateInitial();

        Assert.Throws<InvalidOperationException>(() =>
            HistoryMuseumHostLayout.CreateWorldTargets(definition, Frame, Unit, [Placement("unknown.surface")]));

        var known = definition.Podiums.SelectMany(podium => podium.Surfaces)
            .Select(surface => Placement(surface.SurfaceKey)).ToArray();
        known[0] = known[0] with { CoordinateFrame = "different.world" };
        Assert.Throws<InvalidOperationException>(() =>
            HistoryMuseumHostLayout.CreateWorldTargets(definition, Frame, Unit, known));
    }

    private static HistoryMuseumPanelPlacement Placement(string surfaceId) =>
        new(surfaceId, Frame, Unit, new Vector3(-0.5f, 1f, -4f), new Vector3(0.5f, 2f, -3f));
}
