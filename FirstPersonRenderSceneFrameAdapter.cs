using System.Numerics;
using TheSingularityWorkshop.Renderer;
using TheSingularityWorkshop.Renderer.VisualizeAdapter;

namespace TheSingularityWorkshop.AnyApp;

/// <summary>
/// Captures one host-leased immutable scene snapshot and stamps its source provenance together
/// with one authoritative first-person observer revision into a Renderer frame.
/// </summary>
/// <remarks>
/// This is the source-to-frame boundary only. It does not run representation selection,
/// schedule bucket refreshes, prepare resources, or publish Visualize output.
/// </remarks>
public static class FirstPersonRenderSceneFrameAdapter
{
    public static RenderFrame Create(
        FirstPersonRenderSceneSourceLease sourceLease,
        string observerId,
        FirstPersonObserverSnapshot observer,
        Matrix4x4 projection) =>
        CreatePresentation(sourceLease, observerId, observer, projection).Frame;

    /// <summary>Captures once and returns the observer frame beside its matching Visualize resources.</summary>
    public static FirstPersonRenderScenePresentation CreatePresentation(
        FirstPersonRenderSceneSourceLease sourceLease,
        string observerId,
        FirstPersonObserverSnapshot observer,
        Matrix4x4 projection)
    {
        ArgumentNullException.ThrowIfNull(sourceLease);
        ArgumentException.ThrowIfNullOrWhiteSpace(observerId);
        ArgumentNullException.ThrowIfNull(observer);
        FirstPersonObserverRenderFrameAdapter.ValidateObserver(observer);

        var capture = sourceLease.CapturePresentation();
        var snapshot = capture.Snapshot;
        var viewFrame = FirstPersonObserverRenderFrameAdapter.Create(
            observerId,
            observer,
            snapshot.SourceId,
            snapshot.SourceRevision,
            Array.Empty<RenderDrawCommand>(),
            projection,
            snapshot.SourceRevisionId);

        var frame = snapshot.CreateFrame(viewFrame.View, observerId, observer.Revision);
        return new FirstPersonRenderScenePresentation(capture, frame);
    }
}

/// <summary>One first-person Renderer frame and the exact source capture, including matching Visualize resources.</summary>
public sealed record FirstPersonRenderScenePresentation(
    RendererVisualizerSceneCapture Capture,
    RenderFrame Frame)
{
    /// <summary>Exports this exact first-person capture and observer frame through Visualize's browser submission contract.</summary>
    /// <remarks>The Visualize adapter validates that resources are bound to the captured source identity and revision.</remarks>
    public string ExportVisualizerSubmission(RendererFrameAdapter? adapter = null)
    {
        ArgumentNullException.ThrowIfNull(Capture);
        ArgumentNullException.ThrowIfNull(Frame);
        var observerId = Frame.ObserverId
            ?? throw new InvalidOperationException("A Visualize first-person submission requires observer provenance.");

        return RendererFrameSubmissionExporter.ExportPresentation(
            Capture,
            Frame.View,
            observerId,
            Frame.ObserverRevision,
            adapter);
    }
}
