using TheSingularityWorkshop.Renderer;
using TheSingularityWorkshop.Renderer.VisualizeAdapter;

namespace TheSingularityWorkshop.AnyApp;

/// <summary>
/// Serializes access to one scene source and enforces stable source identity and monotonic revisions
/// before snapshots enter the shared first-person publication path.
/// </summary>
/// <remarks>
/// Repeating a revision is valid only when the source returns the exact same immutable snapshot
/// instance. A changed payload must advance the numeric revision. This lease does not select
/// Renderer representations, prepare GPU resources, or publish frames.
/// </remarks>
public sealed class FirstPersonRenderSceneSourceLease
{
    private readonly object _gate = new();
    private readonly IRenderSceneSnapshotSource _source;
    private string? _sourceId;
    private RenderSceneSnapshot? _lastSnapshot;

    public FirstPersonRenderSceneSourceLease(IRenderSceneSnapshotSource source)
    {
        ArgumentNullException.ThrowIfNull(source);
        _source = source;
    }

    /// <summary>Captures and validates the next source-owned immutable snapshot.</summary>
    public RenderSceneSnapshot Capture() => CapturePresentation().Snapshot;

    /// <summary>Captures one scene publication while preserving matching Visualize resources when available.</summary>
    public RendererVisualizerSceneCapture CapturePresentation()
    {
        lock (_gate)
        {
            RendererVisualizerSceneCapture? capture;
            if (_source is IRendererVisualizerSceneSource visualizerSource)
            {
                try
                {
                    capture = visualizerSource.CapturePresentation();
                }
                catch (ArgumentNullException exception) when (
                    string.Equals(exception.ParamName, "snapshot", StringComparison.Ordinal))
                {
                    throw new InvalidOperationException(
                        "The first-person scene source returned a null snapshot.",
                        exception);
                }
            }
            else
            {
                var sourceSnapshot = _source.CaptureSnapshot()
                    ?? throw new InvalidOperationException("The first-person scene source returned a null snapshot.");
                capture = new RendererVisualizerSceneCapture(sourceSnapshot);
            }

            var snapshot = capture?.Snapshot
                ?? throw new InvalidOperationException("The first-person scene source returned a null snapshot.");

            if (_sourceId is null)
            {
                _sourceId = snapshot.SourceId;
            }
            else if (!StringComparer.Ordinal.Equals(_sourceId, snapshot.SourceId))
            {
                throw new InvalidOperationException(
                    $"The first-person scene source changed identity from '{_sourceId}' to '{snapshot.SourceId}'.");
            }

            if (_lastSnapshot is not null)
            {
                if (snapshot.SourceRevision < _lastSnapshot.SourceRevision)
                    throw new InvalidOperationException(
                        $"The first-person scene source revision regressed from {_lastSnapshot.SourceRevision} to {snapshot.SourceRevision}.");

                if (snapshot.SourceRevision == _lastSnapshot.SourceRevision &&
                    !ReferenceEquals(snapshot, _lastSnapshot))
                {
                    throw new InvalidOperationException(
                        $"The first-person scene source changed its snapshot without advancing revision {_lastSnapshot.SourceRevision}.");
                }
            }

            _lastSnapshot = snapshot;
            return capture;
        }
    }
}
