using TheSingularityWorkshop.Renderer;

namespace TheSingularityWorkshop.AnyApp;

/// <summary>
/// Host-owned provenance envelope associating one observer evaluation with its immutable Renderer frame.
/// Observer and panel identity stay outside Renderer and GUI public contracts.
/// </summary>
public sealed record ObserverFrameEnvelope
{
    public ObserverFrameEnvelope(
        string observerId,
        long observerRevision,
        long sourceRevision,
        long frameSequence,
        RenderFrame frame)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(observerId);
        ArgumentOutOfRangeException.ThrowIfNegative(observerRevision);
        ArgumentOutOfRangeException.ThrowIfNegative(sourceRevision);
        ArgumentOutOfRangeException.ThrowIfNegative(frameSequence);
        ArgumentNullException.ThrowIfNull(frame);

        ObserverId = observerId;
        ObserverRevision = observerRevision;
        SourceRevision = sourceRevision;
        FrameSequence = frameSequence;
        Frame = frame;
    }

    public string ObserverId { get; }
    public long ObserverRevision { get; }
    public long SourceRevision { get; }
    public long FrameSequence { get; }
    public RenderFrame Frame { get; }
}

/// <summary>
/// Routes a completed observer frame to one or more host presentation panels.
/// Routing is fan-out only: it never evaluates observer policy or creates another Renderer frame.
/// A batch is accepted atomically, and stale work from the same observer cannot replace newer work.
/// A different observer identity may rebind a panel to a new session.
/// </summary>
public sealed class ObserverPanelFrameRouter
{
    private readonly object _gate = new();
    private readonly Dictionary<string, ObserverFrameEnvelope> _frames =
        new(StringComparer.Ordinal);

    public void Route(ObserverFrameEnvelope envelope, IEnumerable<string> panelIds)
    {
        if (!TryRoute(envelope, panelIds))
            throw new InvalidOperationException(
                "The observer frame is stale for at least one target panel.");
    }

    /// <summary>
    /// Attempts an all-or-nothing fan-out. No panel is changed when any target already
    /// contains a newer frame for the same observer identity.
    /// </summary>
    public bool TryRoute(ObserverFrameEnvelope envelope, IEnumerable<string> panelIds)
    {
        ArgumentNullException.ThrowIfNull(envelope);
        ArgumentNullException.ThrowIfNull(panelIds);

        var targets = panelIds.ToArray();
        if (targets.Length == 0)
            throw new ArgumentException("At least one panel is required.", nameof(panelIds));

        foreach (var panelId in targets)
            ArgumentException.ThrowIfNullOrWhiteSpace(panelId);

        lock (_gate)
        {
            foreach (var panelId in targets)
            {
                if (_frames.TryGetValue(panelId, out var current) &&
                    current.ObserverId == envelope.ObserverId &&
                    IsOlderOrDuplicate(envelope, current))
                {
                    return false;
                }
            }

            foreach (var panelId in targets)
                _frames[panelId] = envelope;

            return true;
        }
    }

    public bool TryGetFrame(string panelId, out ObserverFrameEnvelope? envelope)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(panelId);
        lock (_gate)
            return _frames.TryGetValue(panelId, out envelope);
    }

    private static bool IsOlderOrDuplicate(
        ObserverFrameEnvelope candidate,
        ObserverFrameEnvelope current)
    {
        if (candidate.ObserverRevision < current.ObserverRevision ||
            candidate.SourceRevision < current.SourceRevision)
        {
            return true;
        }

        return candidate.ObserverRevision == current.ObserverRevision &&
            candidate.SourceRevision == current.SourceRevision &&
            candidate.FrameSequence <= current.FrameSequence;
    }
}
