using System.Numerics;

namespace TheSingularityWorkshop.AnyApp;

/// <summary>
/// A host-placed, axis-aligned interaction volume associated with one GUI surface and semantic target.
/// Bounds are expressed in the observer's declared coordinate frame and spatial unit.
/// </summary>
public sealed record FirstPersonWorldTarget(
    string CoordinateFrame,
    string SpatialUnit,
    string SurfaceId,
    string TargetId,
    Vector3 Minimum,
    Vector3 Maximum)
{
    public void Validate()
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(CoordinateFrame);
        ArgumentException.ThrowIfNullOrWhiteSpace(SpatialUnit);
        ArgumentException.ThrowIfNullOrWhiteSpace(SurfaceId);
        ArgumentException.ThrowIfNullOrWhiteSpace(TargetId);
        if (!IsFinite(Minimum) || !IsFinite(Maximum) ||
            Maximum.X <= Minimum.X || Maximum.Y <= Minimum.Y || Maximum.Z <= Minimum.Z)
            throw new ArgumentException("A world target requires finite, non-empty axis-aligned bounds.");
    }

    private static bool IsFinite(Vector3 value) =>
        float.IsFinite(value.X) && float.IsFinite(value.Y) && float.IsFinite(value.Z);
}

/// <summary>Exact host hit against one world-space GUI target volume.</summary>
public sealed record FirstPersonTargetHit(
    string SurfaceId,
    string TargetId,
    double Distance,
    Vector3 WorldPosition);

/// <summary>
/// Performs deterministic observer-ray targeting against host-placed GUI target volumes.
/// This is a targeting result only; the host must still verify current surface/tree revision,
/// interaction lifecycle, reachability, and capability authorization before dispatch.
/// </summary>
public static class FirstPersonSpatialTargeting
{
    public static bool TryTarget(
        FirstPersonObserverSnapshot observer,
        IEnumerable<FirstPersonWorldTarget> targets,
        double maximumDistance,
        out FirstPersonTargetHit? hit)
    {
        ArgumentNullException.ThrowIfNull(observer);
        ArgumentNullException.ThrowIfNull(targets);
        if (!double.IsFinite(maximumDistance) || maximumDistance <= 0d)
            throw new ArgumentOutOfRangeException(nameof(maximumDistance));
        if (!double.IsFinite(observer.X) || !double.IsFinite(observer.Y) || !double.IsFinite(observer.Z) ||
            observer.X < -float.MaxValue || observer.X > float.MaxValue ||
            observer.Y < -float.MaxValue || observer.Y > float.MaxValue ||
            observer.Z < -float.MaxValue || observer.Z > float.MaxValue ||
            !double.IsFinite(observer.YawDegrees) || observer.YawDegrees is < -180d or >= 180d ||
            !double.IsFinite(observer.PitchDegrees) || observer.PitchDegrees is < -80d or > 80d)
            throw new ArgumentOutOfRangeException(nameof(observer),
                "Observer pose must be finite, representable, and within the host controller's angle limits.");

        var yaw = observer.YawDegrees * (Math.PI / 180d);
        var pitch = observer.PitchDegrees * (Math.PI / 180d);
        var horizontal = Math.Cos(pitch);
        var direction = Vector3.Normalize(new Vector3(
            (float)(Math.Sin(yaw) * horizontal),
            (float)-Math.Sin(pitch),
            (float)(-Math.Cos(yaw) * horizontal)));
        var origin = new Vector3((float)observer.X, (float)observer.Y, (float)observer.Z);

        hit = null;
        var nearest = maximumDistance;
        foreach (var target in targets)
        {
            ArgumentNullException.ThrowIfNull(target);
            target.Validate();
            if (!string.Equals(target.CoordinateFrame, observer.CoordinateFrame, StringComparison.Ordinal) ||
                !string.Equals(target.SpatialUnit, observer.SpatialUnit, StringComparison.Ordinal))
                throw new InvalidOperationException("World target and observer coordinate frame/unit must match exactly.");
            if (!TryIntersect(origin, direction, target.Minimum, target.Maximum, out var distance) ||
                distance > nearest)
                continue;

            nearest = distance;
            hit = new FirstPersonTargetHit(
                target.SurfaceId,
                target.TargetId,
                distance,
                origin + direction * (float)distance);
        }

        return hit is not null;
    }

    private static bool TryIntersect(
        Vector3 origin, Vector3 direction, Vector3 minimum, Vector3 maximum, out double distance)
    {
        var near = 0d;
        var far = double.PositiveInfinity;
        if (!ClipAxis(origin.X, direction.X, minimum.X, maximum.X, ref near, ref far) ||
            !ClipAxis(origin.Y, direction.Y, minimum.Y, maximum.Y, ref near, ref far) ||
            !ClipAxis(origin.Z, direction.Z, minimum.Z, maximum.Z, ref near, ref far) ||
            far < 0d)
        {
            distance = 0d;
            return false;
        }

        distance = Math.Max(0d, near);
        return true;
    }

    private static bool ClipAxis(
        double origin, double direction, double minimum, double maximum,
        ref double near, ref double far)
    {
        if (Math.Abs(direction) < 1e-8d)
            return origin >= minimum && origin <= maximum;

        var first = (minimum - origin) / direction;
        var second = (maximum - origin) / direction;
        if (first > second)
            (first, second) = (second, first);
        near = Math.Max(near, first);
        far = Math.Min(far, second);
        return near <= far;
    }
}
