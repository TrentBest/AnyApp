using System.Text.Json;
using TheSingularityWorkshop.FSM_UserIO;

namespace TheSingularityWorkshop.AnyApp;

/// <summary>
/// Authoritative, host-owned first-person observer state. Device adapters submit the existing
/// FSM_UserIO semantic interaction envelope; this controller validates and applies navigation
/// without depending on a device API, renderer, or presentation backend.
/// </summary>
public sealed partial class FirstPersonHostController
{
    public const string MoveIntent = "workshop.navigation.move";
    public const string LookIntent = "workshop.navigation.look";
    public const string NavigationPayloadSchema = "fsm-userio.first-person-navigation.v1";

    private readonly object _gate = new();
    private readonly Dictionary<string, long> _activeSources = new(StringComparer.Ordinal);
    private readonly string _coordinateFrame;
    private readonly string _spatialUnit;
    private readonly IFirstPersonMovementConstraint? _movementConstraint;
    private FirstPersonObserverSnapshot _snapshot;
    private long _nextLease;
    private bool _focused = true;

    public FirstPersonHostController(
        string coordinateFrame,
        string spatialUnit,
        double movementUnitsPerSecond = 3.5d,
        double initialX = 0d,
        double initialY = 0d,
        double initialZ = 0d,
        double initialYawDegrees = 0d,
        double initialPitchDegrees = 0d,
        IFirstPersonMovementConstraint? movementConstraint = null)
    {
        _coordinateFrame = Required(coordinateFrame, nameof(coordinateFrame));
        _spatialUnit = Required(spatialUnit, nameof(spatialUnit));
        if (!double.IsFinite(movementUnitsPerSecond) || movementUnitsPerSecond <= 0d)
            throw new ArgumentOutOfRangeException(nameof(movementUnitsPerSecond));
        ValidateFinite(initialX, initialY, initialZ, initialYawDegrees, initialPitchDegrees);
        if (initialPitchDegrees is < -80d or > 80d)
            throw new ArgumentOutOfRangeException(nameof(initialPitchDegrees));

        MovementUnitsPerSecond = movementUnitsPerSecond;
        _movementConstraint = movementConstraint;
        _snapshot = new FirstPersonObserverSnapshot(
            initialX, initialY, initialZ, WrapDegrees(initialYawDegrees),
            initialPitchDegrees, _coordinateFrame, _spatialUnit, 0, DateTimeOffset.UnixEpoch);
    }

    public double MovementUnitsPerSecond { get; }

    public FirstPersonObserverSnapshot Snapshot
    {
        get { lock (_gate) return _snapshot; }
    }

    /// <summary>Acquires a new source lease. A previous lease for the same source becomes stale.</summary>
    public long AcquireSource(string sourceId)
    {
        sourceId = Required(sourceId, nameof(sourceId));
        lock (_gate)
        {
            if (!_focused)
                throw new InvalidOperationException("Input cannot be acquired while the host is unfocused.");
            if (_pendingTransition is not null)
                throw new InvalidOperationException("Input cannot be acquired while an observer transition is awaiting completion or recovery.");
            var lease = checked(++_nextLease);
            _activeSources[sourceId] = lease;
            return lease;
        }
    }

    public bool ReleaseSource(string sourceId, long lease)
    {
        sourceId = Required(sourceId, nameof(sourceId));
        lock (_gate)
        {
            if (!_focused || !_activeSources.TryGetValue(sourceId, out var active) || active != lease)
                return false;
            return _activeSources.Remove(sourceId);
        }
    }

    public bool CancelSource(string sourceId, long lease) => ReleaseSource(sourceId, lease);

    /// <summary>Invalidates every outstanding source lease on focus loss/deactivation.</summary>
    public void LoseFocus()
    {
        lock (_gate)
        {
            _focused = false;
            _activeSources.Clear();
        }
    }

    public void RegainFocus()
    {
        lock (_gate) _focused = true;
    }

    /// <summary>
    /// Applies one validated semantic navigation interaction when its source lease is current.
    /// Movement and look are separate intents; inspection/activation is deliberately not handled here.
    /// </summary>
    public bool TryApply(
        string sourceId,
        long lease,
        SemanticInteraction interaction,
        double elapsedSeconds,
        DateTimeOffset observedAt,
        out FirstPersonObserverSnapshot snapshot)
    {
        sourceId = Required(sourceId, nameof(sourceId));
        ArgumentNullException.ThrowIfNull(interaction);
        if (!double.IsFinite(elapsedSeconds) || elapsedSeconds is < 0d or > 0.25d)
            throw new ArgumentOutOfRangeException(nameof(elapsedSeconds));

        var delta = ReadDelta(interaction);
        lock (_gate)
        {
            if (!_focused || _pendingTransition is not null || !_activeSources.TryGetValue(sourceId, out var activeLease) || activeLease != lease)
            {
                snapshot = _snapshot;
                return false;
            }

            var current = _snapshot;
            if (observedAt < current.UpdatedAt)
                throw new ArgumentOutOfRangeException(nameof(observedAt), "Observer observations must not move backward in time.");

            var next = interaction.Intent.Name switch
            {
                MoveIntent => ApplyMove(current, delta, elapsedSeconds, observedAt),
                LookIntent => ApplyLook(current, delta, observedAt),
                _ => throw new InvalidOperationException("Only first-person movement and look intents are accepted by this controller.")
            };
            if (interaction.Intent.Name == MoveIntent && _movementConstraint is not null)
            {
                var resolved = _movementConstraint.Constrain(current.X, current.Z, next.X, next.Z);
                if (!double.IsFinite(resolved.X) || !double.IsFinite(resolved.Z))
                    throw new InvalidOperationException("The movement constraint returned a non-finite position.");
                next = next with { X = resolved.X, Z = resolved.Z };
            }
            _snapshot = next with { Revision = checked(current.Revision + 1) };
            snapshot = _snapshot;
            return true;
        }
    }

    private FirstPersonObserverSnapshot ApplyMove(
        FirstPersonObserverSnapshot current, FirstPersonNavigationDelta delta, double elapsedSeconds, DateTimeOffset observedAt)
    {
        var yaw = current.YawDegrees * Math.PI / 180d;
        var forwardX = Math.Sin(yaw);
        var forwardZ = -Math.Cos(yaw);
        var rightX = Math.Cos(yaw);
        var rightZ = Math.Sin(yaw);
        // Normalize diagonal input centrally so every device adapter shares one speed policy.
        var inputLength = Math.Sqrt((delta.Forward * delta.Forward) + (delta.Strafe * delta.Strafe));
        var forward = inputLength > 1d ? delta.Forward / inputLength : delta.Forward;
        var strafe = inputLength > 1d ? delta.Strafe / inputLength : delta.Strafe;
        var distance = MovementUnitsPerSecond * elapsedSeconds;
        return current with
        {
            X = current.X + (forwardX * forward + rightX * strafe) * distance,
            Z = current.Z + (forwardZ * forward + rightZ * strafe) * distance,
            UpdatedAt = observedAt
        };
    }

    private static FirstPersonObserverSnapshot ApplyLook(
        FirstPersonObserverSnapshot current, FirstPersonNavigationDelta delta, DateTimeOffset observedAt) =>
        current with
        {
            YawDegrees = WrapDegrees(current.YawDegrees + delta.YawDegrees),
            PitchDegrees = Math.Clamp(current.PitchDegrees + delta.PitchDegrees, -80d, 80d),
            UpdatedAt = observedAt
        };

    private static FirstPersonNavigationDelta ReadDelta(SemanticInteraction interaction)
    {
        if (interaction.Intent.Name is not (MoveIntent or LookIntent))
            throw new InvalidOperationException("The interaction is not a first-person navigation intent.");
        if (interaction.Payload is null ||
            !string.Equals(interaction.Payload.MediaType, "application/json", StringComparison.Ordinal) ||
            !string.Equals(interaction.Payload.Schema, NavigationPayloadSchema, StringComparison.Ordinal))
            throw new InvalidOperationException("The host rejected an unknown first-person navigation payload contract.");

        var delta = JsonSerializer.Deserialize<FirstPersonNavigationDelta>(interaction.Payload.Data.Span)
            ?? throw new InvalidOperationException("The navigation payload was empty.");
        if (!double.IsFinite(delta.Forward) || !double.IsFinite(delta.Strafe) ||
            !double.IsFinite(delta.YawDegrees) || !double.IsFinite(delta.PitchDegrees) ||
            Math.Abs(delta.Forward) > 1d || Math.Abs(delta.Strafe) > 1d ||
            Math.Abs(delta.YawDegrees) > 360d || Math.Abs(delta.PitchDegrees) > 180d)
            throw new ArgumentOutOfRangeException(nameof(interaction), "Navigation values must be finite and within adapter limits.");
        if (interaction.Intent.Name == MoveIntent && (delta.YawDegrees != 0d || delta.PitchDegrees != 0d))
            throw new ArgumentException("Movement intents cannot contain look deltas.", nameof(interaction));
        if (interaction.Intent.Name == LookIntent && (delta.Forward != 0d || delta.Strafe != 0d))
            throw new ArgumentException("Look intents cannot contain movement deltas.", nameof(interaction));
        return delta;
    }

    private static void ValidateFinite(params double[] values)
    {
        if (values.Any(value => !double.IsFinite(value)))
            throw new ArgumentOutOfRangeException(nameof(values), "Observer coordinates and angles must be finite.");
    }

    private static string Required(string value, string parameterName) =>
        string.IsNullOrWhiteSpace(value) ? throw new ArgumentException("A value is required.", parameterName) : value.Trim();

    private static double WrapDegrees(double value) => ((value + 180d) % 360d + 360d) % 360d - 180d;

}

/// <summary>Versioned, host-neutral movement/look payload shared by manifestation adapters.</summary>
public sealed record FirstPersonNavigationDelta(double Forward, double Strafe, double YawDegrees, double PitchDegrees);

/// <summary>Immutable observer state stamped by the AnyApp host.</summary>
public sealed record FirstPersonObserverSnapshot(
    double X,
    double Y,
    double Z,
    double YawDegrees,
    double PitchDegrees,
    string CoordinateFrame,
    string SpatialUnit,
    long Revision,
    DateTimeOffset UpdatedAt);
