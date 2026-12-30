using System.Numerics;
using TheSingularityWorkshop.Renderer;

namespace TheSingularityWorkshop.AnyApp;

/// <summary>
/// Adapts one immutable host-authoritative first-person observer snapshot into the view and
/// provenance of a Renderer frame. Renderer remains responsible for selecting the commands.
/// </summary>
/// <remarks>
/// Projection is supplied by the manifestation host because clip-space conventions belong to
/// the presentation backend. This adapter never changes the observer snapshot or scene commands.
/// </remarks>
public static class FirstPersonObserverRenderFrameAdapter
{
    /// <summary>
    /// Creates a source- and observer-provenanced frame from one exact host snapshot.
    /// </summary>
    public static RenderFrame Create(
        string observerId,
        FirstPersonObserverSnapshot observer,
        string sourceId,
        long sourceRevision,
        IEnumerable<RenderDrawCommand> selectedCommands,
        Matrix4x4 projection,
        string? sourceRevisionId = null)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(observerId);
        ArgumentNullException.ThrowIfNull(observer);
        ArgumentException.ThrowIfNullOrWhiteSpace(sourceId);
        ArgumentNullException.ThrowIfNull(selectedCommands);
        ValidateObserver(observer);
        ArgumentOutOfRangeException.ThrowIfNegative(sourceRevision);

        var position = ToFiniteVector(observer.X, observer.Y, observer.Z, nameof(observer));

        var yaw = DegreesToRadians(observer.YawDegrees);
        var pitch = DegreesToRadians(observer.PitchDegrees);
        var horizontal = MathF.Cos(pitch);
        var direction = Vector3.Normalize(new Vector3(
            MathF.Sin(yaw) * horizontal,
            -MathF.Sin(pitch),
            -MathF.Cos(yaw) * horizontal));
        var view = Matrix4x4.CreateLookAt(position, position + direction, Vector3.UnitY);
        var renderView = new RenderView(position, view, projection);

        return new RenderFrame(
            renderView,
            selectedCommands,
            sourceId,
            sourceRevision,
            Array.Empty<RenderImageComposition>(),
            observerId,
            observer.Revision,
            observer.CoordinateFrame,
            observer.SpatialUnit,
            sourceRevisionId);
    }

    /// <summary>Validates the host snapshot before any scene-source capture or lease advancement.</summary>
    internal static void ValidateObserver(FirstPersonObserverSnapshot observer)
    {
        ArgumentNullException.ThrowIfNull(observer);
        ArgumentOutOfRangeException.ThrowIfNegative(observer.Revision);
        ArgumentException.ThrowIfNullOrWhiteSpace(observer.CoordinateFrame);
        ArgumentException.ThrowIfNullOrWhiteSpace(observer.SpatialUnit);
        _ = ToFiniteVector(observer.X, observer.Y, observer.Z, nameof(observer));
        if (!double.IsFinite(observer.YawDegrees) ||
            observer.YawDegrees is < -180d or >= 180d ||
            !double.IsFinite(observer.PitchDegrees) ||
            observer.PitchDegrees is < -80d or > 80d)
        {
            throw new ArgumentOutOfRangeException(nameof(observer),
                "Observer angles must be finite and pitch must remain within the host controller's limits.");
        }
    }

    private static Vector3 ToFiniteVector(double x, double y, double z, string parameterName)
    {
        if (!double.IsFinite(x) || !double.IsFinite(y) || !double.IsFinite(z) ||
            x < -float.MaxValue || x > float.MaxValue ||
            y < -float.MaxValue || y > float.MaxValue ||
            z < -float.MaxValue || z > float.MaxValue)
        {
            throw new ArgumentOutOfRangeException(parameterName,
                "Observer coordinates must be finite and representable by Renderer vectors.");
        }

        return new Vector3((float)x, (float)y, (float)z);
    }

    private static float DegreesToRadians(double degrees) => (float)(degrees * (Math.PI / 180d));
}
