namespace TheSingularityWorkshop.AnyApp;

/// <summary>
/// A host-resolved destination pose for one explicit first-person observer transition.
/// Destination resolution and authorization must occur before this request is submitted.
/// </summary>
public sealed record FirstPersonObserverTransitionRequest(
    string TransitionId,
    string DestinationId,
    long ExpectedObserverRevision,
    double X,
    double Y,
    double Z,
    double YawDegrees,
    double PitchDegrees,
    string CoordinateFrame,
    string SpatialUnit,
    DateTimeOffset RequestedAt);

/// <summary>
/// Receipt for a committed observer-pose transition. The prior pose is retained only
/// until the host explicitly completes the transition or recovers it.
/// </summary>
public sealed record FirstPersonObserverTransitionReceipt(
    string TransitionId,
    string DestinationId,
    FirstPersonObserverSnapshot Before,
    FirstPersonObserverSnapshot After);

/// <summary>
/// Adds an explicit, revision-checked, recoverable transition to the authoritative
/// first-person observer controller. No renderer or camera object is manipulated here.
/// </summary>
public sealed partial class FirstPersonHostController
{
    private FirstPersonObserverTransitionReceipt? _pendingTransition;

    /// <summary>
    /// Atomically replaces the observer pose with a host-resolved destination pose.
    /// The current observer revision, coordinate frame, spatial unit, and timestamp
    /// must match the request. All input leases are invalidated on success.
    /// </summary>
    public bool TryTransition(
        FirstPersonObserverTransitionRequest request,
        out FirstPersonObserverTransitionReceipt? receipt)
    {
        ArgumentNullException.ThrowIfNull(request);

        var transitionId = Required(request.TransitionId, nameof(request.TransitionId));
        var destinationId = Required(request.DestinationId, nameof(request.DestinationId));
        var coordinateFrame = Required(request.CoordinateFrame, nameof(request.CoordinateFrame));
        var spatialUnit = Required(request.SpatialUnit, nameof(request.SpatialUnit));
        if (!string.Equals(transitionId, request.TransitionId, StringComparison.Ordinal) ||
            !string.Equals(destinationId, request.DestinationId, StringComparison.Ordinal) ||
            !string.Equals(coordinateFrame, request.CoordinateFrame, StringComparison.Ordinal) ||
            !string.Equals(spatialUnit, request.SpatialUnit, StringComparison.Ordinal))
            throw new ArgumentException("Transition identity and coordinate metadata must be exact and trimmed.", nameof(request));

        ArgumentOutOfRangeException.ThrowIfNegative(request.ExpectedObserverRevision);
        if (!double.IsFinite(request.X) || !double.IsFinite(request.Y) || !double.IsFinite(request.Z) ||
            !double.IsFinite(request.YawDegrees) || !double.IsFinite(request.PitchDegrees))
            throw new ArgumentOutOfRangeException(nameof(request), "Destination pose values must be finite.");
        if (request.PitchDegrees is < -80d or > 80d)
            throw new ArgumentOutOfRangeException(nameof(request), "Destination pitch must remain within the host observer limits.");

        lock (_gate)
        {
            var current = _snapshot;
            if (!_focused ||
                _pendingTransition is not null ||
                current.Revision != request.ExpectedObserverRevision ||
                !string.Equals(coordinateFrame, _coordinateFrame, StringComparison.Ordinal) ||
                !string.Equals(spatialUnit, _spatialUnit, StringComparison.Ordinal) ||
                request.RequestedAt < current.UpdatedAt)
            {
                receipt = null;
                return false;
            }

            var next = new FirstPersonObserverSnapshot(
                request.X,
                request.Y,
                request.Z,
                WrapDegrees(request.YawDegrees),
                request.PitchDegrees,
                _coordinateFrame,
                _spatialUnit,
                checked(current.Revision + 1),
                request.RequestedAt);

            _activeSources.Clear();
            _snapshot = next;
            receipt = new FirstPersonObserverTransitionReceipt(
                transitionId, destinationId, current, next);
            _pendingTransition = receipt;
            return true;
        }
    }

    /// <summary>
    /// Closes the recovery window after the host has accepted the transition.
    /// No movement input is accepted until this method or recovery succeeds.
    /// </summary>
    public bool TryCompleteTransition(string transitionId, long expectedObserverRevision)
    {
        transitionId = Required(transitionId, nameof(transitionId));
        ArgumentOutOfRangeException.ThrowIfNegative(expectedObserverRevision);

        lock (_gate)
        {
            if (!_focused ||
                _pendingTransition is null ||
                !string.Equals(_pendingTransition.TransitionId, transitionId, StringComparison.Ordinal) ||
                _snapshot.Revision != expectedObserverRevision ||
                _snapshot.Revision != _pendingTransition.After.Revision)
                return false;

            _pendingTransition = null;
            return true;
        }
    }

    /// <summary>
    /// Recovers the prior observer pose if the exact transition is still pending
    /// and no newer observer revision has been accepted. Recovery itself advances
    /// the revision and never rewinds the host clock.
    /// </summary>
    public bool TryRecoverTransition(
        string transitionId,
        long expectedObserverRevision,
        DateTimeOffset recoveredAt,
        out FirstPersonObserverSnapshot snapshot)
    {
        transitionId = Required(transitionId, nameof(transitionId));
        ArgumentOutOfRangeException.ThrowIfNegative(expectedObserverRevision);

        lock (_gate)
        {
            if (!_focused ||
                _pendingTransition is null ||
                !string.Equals(_pendingTransition.TransitionId, transitionId, StringComparison.Ordinal) ||
                _snapshot.Revision != expectedObserverRevision ||
                _snapshot.Revision != _pendingTransition.After.Revision ||
                recoveredAt < _snapshot.UpdatedAt)
            {
                snapshot = _snapshot;
                return false;
            }

            var before = _pendingTransition.Before;
            _snapshot = before with
            {
                Revision = checked(_snapshot.Revision + 1),
                UpdatedAt = recoveredAt
            };
            _activeSources.Clear();
            _pendingTransition = null;
            snapshot = _snapshot;
            return true;
        }
    }
}
