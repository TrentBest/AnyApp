using TheSingularityWorkshop.Renderer;
using Xunit;

namespace TheSingularityWorkshop.AnyApp.Tests;

/// <summary>
/// Pins the host-facing lifecycle contract around Renderer admission: refresh, cached reuse,
/// and no-feasible-candidate. Renderer remains the policy owner; AnyApp owns when output is prepared.
/// </summary>
[Collection("AnyApp first-person Renderer integration")]
public sealed class ObserverRepresentationPublicationLifecycleTests
{
    [Fact]
    public void HostLifecycleCompletesRefreshReusesMatchingCacheAndLeavesBucketUntouchedWithoutCandidate()
    {
        var now = DateTimeOffset.Parse("2026-12-24T18:00:00Z");
        const string observerId = "anyapp-walkabout-player";
        const string sourceId = "anyapp-walkabout-scene";
        const long observerRevision = 12;
        const long sourceRevision = 9;

        var horizon = new EventHorizon("Near", 10, 10);
        var bucket = new EventHorizonBucket("walkabout-geometry", horizon, 10);
        using var coordinator = new ObserverRepresentationCoordinator(
            new ObserverRepresentationPolicy(
            [
                new RepresentationHorizonRule(horizon, RepresentationTarget.Near)
            ]),
            [bucket],
            "anyapp-host-publication-lifecycle");

        var profile = CreateProfile();
        var candidate = new RepresentationCandidate(
            "walkabout-near-scene",
            profile,
            new RepresentationResourceCost(1, 1, 128, 64, 10, 0.1));
        var pipeline = new ObserverRepresentationPipeline(
            new DeterministicRepresentationPolicy(),
            new RepresentationCandidateTargetMap(
            [
                new RepresentationCandidateTargetRule("walkabout-near-scene", RepresentationTarget.Near)
            ]),
            coordinator);
        var authority = new RepresentationEvaluationAuthority(
            observerId,
            RepresentationObserverKind.FirstPerson,
            observerRevision,
            sourceId,
            sourceRevision);
        var observation = new RepresentationObservation(
            observerId,
            RepresentationObserverKind.FirstPerson,
            sourceId,
            sourceRevision,
            projectedSize: 0.8,
            visibility: 1,
            semanticSalience: 0.7,
            observerRevision: observerRevision);
        var budget = new RepresentationResourceBudget(1_000, 1_000, long.MaxValue, long.MaxValue, 1_000, 1);

        var refresh = pipeline.Evaluate(
            authority, observation, profile, budget, [candidate],
            RepresentationTarget.Semantic, distance: 4, now);
        Assert.True(refresh.HasSelection);
        Assert.True(refresh.WasEvaluated);
        Assert.True(refresh.Evaluation!.RefreshRequired);
        Assert.False(refresh.Evaluation.CanReuseCachedRepresentation);
        var ticket = Assert.NotNull(refresh.Evaluation.RefreshTicket).Value;

        // A host may complete only the exact ticket after it has prepared the selected output.
        Assert.True(bucket.TryCompleteRefresh(ticket, now.AddMilliseconds(20)));
        Assert.True(bucket.HasValidRepresentation);
        Assert.Equal(sourceRevision, bucket.CachedSourceRevision);

        var reused = pipeline.Evaluate(
            authority, observation, profile, budget, [candidate],
            RepresentationTarget.Semantic, distance: 4, now.AddMilliseconds(21));
        Assert.True(reused.HasSelection);
        Assert.True(reused.WasEvaluated);
        Assert.True(reused.Evaluation!.CanReuseCachedRepresentation);
        Assert.False(reused.Evaluation.RefreshRequired);
        Assert.Equal(sourceRevision, bucket.CachedSourceRevision);
        Assert.Equal(1, bucket.Metrics.ReuseCount);

        // An infeasible candidate is a pure preflight rejection: it cannot invalidate or
        // otherwise mutate the already accepted representation.
        var metricsBefore = bucket.Metrics;
        var dirtyBefore = bucket.DirtyReasons;
        var activeBefore = coordinator.ActiveRepresentation;
        var noResources = new RepresentationResourceBudget(0, 0, 0, 0, 0, 0);
        var rejected = pipeline.Evaluate(
            authority, observation, profile, noResources, [candidate],
            RepresentationTarget.Semantic, distance: 4, now.AddMilliseconds(22));

        Assert.False(rejected.HasSelection);
        Assert.False(rejected.WasEvaluated);
        Assert.Null(rejected.Evaluation);
        Assert.Equal(metricsBefore, bucket.Metrics);
        Assert.Equal(dirtyBefore, bucket.DirtyReasons);
        Assert.Equal(activeBefore, coordinator.ActiveRepresentation);
        Assert.True(bucket.HasValidRepresentation);
        Assert.Equal(sourceRevision, bucket.CachedSourceRevision);
    }

    private static RepresentationDimensionProfile CreateProfile() =>
        new(
            RepresentationDetailLevel.Reduced,
            RepresentationDetailLevel.Reduced,
            RepresentationDetailLevel.Reduced,
            RepresentationDetailLevel.Reduced,
            updateCadenceHz: 2,
            RepresentationResidency.Resident,
            RepresentationDetailLevel.Reduced,
            RepresentationDetailLevel.Reduced,
            RepresentationDetailLevel.Reduced);
}
