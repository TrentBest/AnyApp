using System.Numerics;
using TheSingularityWorkshop.Renderer;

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
        Matrix4x4 projection)
    {
        ArgumentNullException.ThrowIfNull(sourceLease);
        ArgumentException.ThrowIfNullOrWhiteSpace(observerId);
        ArgumentNullException.ThrowIfNull(observer);
        FirstPersonObserverRenderFrameAdapter.ValidateObserver(observer);

        var snapshot = sourceLease.Capture();
        var viewFrame = FirstPersonObserverRenderFrameAdapter.Create(
            observerId,
            observer,
            snapshot.SourceId,
            snapshot.SourceRevision,
            Array.Empty<RenderDrawCommand>(),
            projection,
            snapshot.SourceRevisionId);

        return snapshot.CreateFrame(viewFrame.View, observerId, observer.Revision);
    }
}
