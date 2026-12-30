using System.Numerics;
using System.Text.Json;
using TheSingularityWorkshop.Renderer;
using TheSingularityWorkshop.Renderer.VisualizeAdapter;
using TheSingularityWorkshop.Visualize;
using TheSingularityWorkshop.Visualize.GPU;
using Xunit;

namespace TheSingularityWorkshop.AnyApp.Tests;

/// <summary>
/// Exercises the real host observer → Renderer policy → Visualize resource preparation seam.
/// This is a CPU-side submission proof, not a GPU/pixel or interactive walkabout claim.
/// </summary>
[Collection("AnyApp first-person Renderer integration")]
public sealed class FirstPersonRendererVisualizeSubmissionTests
{
    [Fact]
    public void HostObserverRunsRendererPolicyPreparesVisualizeResourcesThenAcceptsAndRoutesExactFrame()
    {
        var now = DateTimeOffset.Parse("2026-12-23T20:00:00Z");
        var observer = new FirstPersonObserverSnapshot(
            1.5, 1.7, -2.25, 35, -8, "world-right-handed-y-up", "meters",
            12, now);
        const string observerId = "anyapp-walkabout-player";
        const string sourceId = "anyapp-walkabout-scene";
        const long sourceRevision = 9;

        var horizon = new EventHorizon("Near", 10, 10);
        var bucket = new EventHorizonBucket("walkabout-geometry", horizon, 10);
        using var coordinator = new ObserverRepresentationCoordinator(
            new ObserverRepresentationPolicy(
            [
                new RepresentationHorizonRule(horizon, RepresentationTarget.Near)
            ]),
            [bucket],
            "anyapp-first-person-renderer-visualize-proof");

        var candidateProfile = new RepresentationDimensionProfile(
            RepresentationDetailLevel.Reduced,
            RepresentationDetailLevel.Reduced,
            RepresentationDetailLevel.Reduced,
            RepresentationDetailLevel.Reduced,
            updateCadenceHz: 2,
            RepresentationResidency.Resident,
            RepresentationDetailLevel.Reduced,
            RepresentationDetailLevel.Reduced,
            RepresentationDetailLevel.Reduced);
        var candidate = new RepresentationCandidate(
            "walkabout-near-scene",
            candidateProfile,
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
            observer.Revision,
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
            observerRevision: observer.Revision);

        var evaluation = pipeline.Evaluate(
            authority,
            observation,
            candidateProfile,
            new RepresentationResourceBudget(1_000, 1_000, long.MaxValue, long.MaxValue, 1_000, 1),
            [candidate],
            RepresentationTarget.Semantic,
            distance: 4,
            now: now);

        Assert.True(evaluation.HasSelection);
        Assert.True(evaluation.WasEvaluated);
        Assert.Equal(RepresentationTarget.Near, evaluation.RequiredTarget);
        Assert.True(evaluation.Evaluation!.RefreshRequired);
        var ticket = evaluation.Evaluation.RefreshTicket!.Value;

        // The selected Renderer target is applied to the immutable source entity before snapshotting.
        var scene = new RenderSceneSnapshot(
            sourceId,
            sourceRevision,
            observer.CoordinateFrame,
            observer.SpatialUnit,
            [
                new RenderSceneEntity(
                    new RenderEntityId(101),
                    "walkabout.proof-triangle",
                    Matrix4x4.CreateTranslation(0, 0, -4),
                    new RenderResourceId(1),
                    new RenderResourceId(2),
                    indexCount: 3,
                    firstIndex: 0,
                    baseVertex: 0,
                    ToRendererRepresentation(evaluation.Evaluation.Decision.Representation))
            ],
            [
                new RenderSceneResource(new RenderResourceId(1), RenderSceneResourceKind.Geometry, sourceRevision),
                new RenderSceneResource(new RenderResourceId(2), RenderSceneResourceKind.Material, sourceRevision)
            ],
            sourceRevisionId: "walkabout-scene:revision-9");

        var unposedFrame = scene.CreateFrame(
            new RenderView(Vector3.Zero, Matrix4x4.Identity, Matrix4x4.Identity));
        var hostFrame = FirstPersonObserverRenderFrameAdapter.Create(
            observerId,
            observer,
            scene.SourceId,
            scene.SourceRevision,
            unposedFrame.Commands,
            Matrix4x4.Identity,
            scene.SourceRevisionId);

        Assert.Equal(observer.Revision, hostFrame.ObserverRevision);
        Assert.Equal(sourceRevision, hostFrame.SourceRevision);
        Assert.Equal(observerId, hostFrame.ObserverId);

        var envelope = new ObserverFrameEnvelope(
            observerId,
            observer.Revision,
            sourceRevision,
            frameSequence: 1,
            hostFrame);
        var router = new ObserverPanelFrameRouter();
        Assert.True(router.TryRoute(envelope, ["walkabout-main-panel"]));
        Assert.True(router.TryGetFrame("walkabout-main-panel", out var routed));
        Assert.Same(envelope, routed);

        var visualizeAdapter = new RendererFrameAdapter();
        var adapted = visualizeAdapter.AdaptWithProvenance(routed!.Frame);
        Assert.Equal(observer.Revision, adapted.ObserverRevision);
        Assert.Equal(sourceRevision, adapted.SourceRevision);
        var resources = new VisualizerResourceCatalog();
        resources.SetGeometry(
            new VisualizerResourceId(1),
            new VisualizerGeometry(
                9,
                [
                    new VisualizerVertex(new Vector3(-0.5f, -0.5f, 0), Vector3.UnitZ, Vector2.Zero, Vector4.One),
                    new VisualizerVertex(new Vector3(0.5f, -0.5f, 0), Vector3.UnitZ, Vector2.UnitX, Vector4.One),
                    new VisualizerVertex(new Vector3(0, 0.5f, 0), Vector3.UnitZ, Vector2.UnitY, Vector4.One)
                ],
                [0, 1, 2]));
        resources.SetMaterial(
            new VisualizerResourceId(2),
            new VisualizerMaterial(9, new Vector4(0.1f, 0.8f, 1f, 1f)));
        var submission = VisualizerFrameSubmissionExporter.Export(
            adapted.Frame,
            resources,
            new VisualizerFrameProvenance(
                adapted.SourceId,
                adapted.SourceRevision,
                adapted.SourceRevisionId,
                adapted.ObserverId,
                adapted.ObserverRevision,
                adapted.CoordinateFrame,
                adapted.SpatialUnit));

        using var json = JsonDocument.Parse(submission);
        var root = json.RootElement;
        Assert.Equal(VisualizerFrameSubmissionExporter.Schema, root.GetProperty("schema").GetString());
        Assert.Equal(sourceId, root.GetProperty("source").GetProperty("sourceId").GetString());
        Assert.Equal(sourceRevision, root.GetProperty("source").GetProperty("sourceRevision").GetInt64());
        Assert.Equal(observerId, root.GetProperty("observer").GetProperty("observerId").GetString());
        Assert.Equal(observer.Revision, root.GetProperty("observer").GetProperty("observerRevision").GetInt64());
        Assert.Single(root.GetProperty("commands").EnumerateArray());
        Assert.Single(root.GetProperty("geometries").EnumerateArray());
        Assert.Single(root.GetProperty("materials").EnumerateArray());

        // The old representation remains visible while the replacement resources are prepared.
        var handoff = new HorizonRepresentationHandoff(
            new HorizonRepresentation(
                "walkabout-near-initial",
                "Near",
                sourceRevision - 1,
                observer.Revision - 1,
                IsReady: true,
                CoversObserverView: true)
            {
                SourceId = sourceId
            });
        handoff.Stage(new HorizonRepresentation(
            "walkabout-near-prepared",
            "Near",
            sourceRevision,
            observer.Revision,
            IsReady: false,
            CoversObserverView: false)
        {
            SourceId = sourceId
        });
        Assert.Equal("walkabout-near-initial", handoff.Snapshot.Current.Id);
        Assert.Equal("walkabout-near-prepared", handoff.Snapshot.Pending!.Id);

        // Refresh acceptance happens only after the exporter has resolved and serialized all resources.
        Assert.True(bucket.TryCompleteRefresh(ticket, now.AddMilliseconds(20)));
        Assert.True(bucket.HasValidRepresentation);
        Assert.Equal(sourceRevision, bucket.CachedSourceRevision);
        Assert.True(handoff.UpdatePending(
            "walkabout-near-prepared",
            isReady: true,
            coversObserverView: true,
            observer.Revision));
        Assert.False(handoff.TryCommit(sourceRevision, observer.Revision - 1));
        Assert.Equal("walkabout-near-initial", handoff.Snapshot.Current.Id);
        Assert.True(handoff.TryCommit(sourceRevision, observer.Revision));
        Assert.Equal("walkabout-near-prepared", handoff.Snapshot.Current.Id);
        Assert.Null(handoff.Snapshot.Pending);

        var stale = new ObserverFrameEnvelope(
            observerId,
            observer.Revision - 1,
            sourceRevision,
            frameSequence: 2,
            hostFrame);
        Assert.False(router.TryRoute(stale, ["walkabout-main-panel"]));
        Assert.True(router.TryGetFrame("walkabout-main-panel", out var stillRouted));
        Assert.Same(envelope, stillRouted);
    }

    private static RendererRepresentation ToRendererRepresentation(RepresentationTarget target) =>
        target switch
        {
            RepresentationTarget.Semantic => RendererRepresentation.Semantic,
            RepresentationTarget.Aggregate => RendererRepresentation.Aggregate,
            RepresentationTarget.Distant => RendererRepresentation.Distant,
            RepresentationTarget.Near => RendererRepresentation.Near,
            RepresentationTarget.Interactive => RendererRepresentation.Interactive,
            _ => throw new ArgumentOutOfRangeException(nameof(target), target, "Unknown Renderer target.")
        };

}
