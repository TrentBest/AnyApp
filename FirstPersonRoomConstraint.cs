namespace TheSingularityWorkshop.AnyApp;

/// <summary>
/// Host-owned, deterministic horizontal collision constraint for a rectangular walkable room.
/// Coordinates use the same declared world frame and spatial unit as the observer snapshot.
/// </summary>
/// <remarks>
/// The visitor footprint is conservatively represented by an axis-aligned square. Movement is
/// resolved one axis at a time, allowing wall sliding while preventing tunnelling through the
/// room envelope or authored rectangular obstacles. This is a simple host proof, not a general
/// physics solver; richer collision worlds should adapt the same movement-constraint seam.
/// </remarks>
public sealed class FirstPersonRoomConstraint : IFirstPersonMovementConstraint
{
    private readonly FirstPersonObstacle[] _obstacles;

    public FirstPersonRoomConstraint(
        double minX,
        double minZ,
        double maxX,
        double maxZ,
        double visitorHalfExtent,
        IEnumerable<FirstPersonObstacle>? obstacles = null)
    {
        ValidateFinite(minX, minZ, maxX, maxZ, visitorHalfExtent);
        if (maxX <= minX || maxZ <= minZ)
            throw new ArgumentException("Room maximum bounds must exceed minimum bounds.");
        if (visitorHalfExtent <= 0d ||
            (visitorHalfExtent * 2d) >= Math.Min(maxX - minX, maxZ - minZ))
            throw new ArgumentOutOfRangeException(nameof(visitorHalfExtent));

        MinX = minX;
        MinZ = minZ;
        MaxX = maxX;
        MaxZ = maxZ;
        VisitorHalfExtent = visitorHalfExtent;
        _obstacles = (obstacles ?? []).ToArray();
        foreach (var obstacle in _obstacles)
            obstacle.Validate();
    }

    public double MinX { get; }
    public double MinZ { get; }
    public double MaxX { get; }
    public double MaxZ { get; }
    public double VisitorHalfExtent { get; }

    public FirstPersonMovementPosition Constrain(
        double currentX, double currentZ, double proposedX, double proposedZ)
    {
        ValidateFinite(currentX, currentZ, proposedX, proposedZ);

        var x = Math.Clamp(proposedX, MinX + VisitorHalfExtent, MaxX - VisitorHalfExtent);
        foreach (var obstacle in _obstacles)
        {
            if (SweptOverlaps(currentZ, proposedZ, VisitorHalfExtent, obstacle.MinZ, obstacle.MaxZ) &&
                CrossesObstacle(currentX, proposedX, VisitorHalfExtent, obstacle.MinX, obstacle.MaxX))
            {
                x = proposedX >= currentX
                    ? Math.Min(x, obstacle.MinX - VisitorHalfExtent)
                    : Math.Max(x, obstacle.MaxX + VisitorHalfExtent);
            }
        }

        x = Math.Clamp(x, MinX + VisitorHalfExtent, MaxX - VisitorHalfExtent);
        var z = Math.Clamp(proposedZ, MinZ + VisitorHalfExtent, MaxZ - VisitorHalfExtent);
        foreach (var obstacle in _obstacles)
        {
            if (Overlaps(x, obstacle.MinX, obstacle.MaxX) &&
                CrossesObstacle(currentZ, proposedZ, VisitorHalfExtent, obstacle.MinZ, obstacle.MaxZ))
            {
                z = proposedZ >= currentZ
                    ? Math.Min(z, obstacle.MinZ - VisitorHalfExtent)
                    : Math.Max(z, obstacle.MaxZ + VisitorHalfExtent);
            }
        }

        z = Math.Clamp(z, MinZ + VisitorHalfExtent, MaxZ - VisitorHalfExtent);
        return new FirstPersonMovementPosition(x, z);
    }

    private static bool Overlaps(double center, double min, double max) =>
        center + 0.0000001d > min && center - 0.0000001d < max;

    private static bool SweptOverlaps(
        double current, double proposed, double halfExtent, double minimum, double maximum) =>
        Math.Max(current, proposed) + halfExtent > minimum &&
        Math.Min(current, proposed) - halfExtent < maximum;

    private static bool CrossesObstacle(
        double current, double proposed, double halfExtent, double minimum, double maximum)
    {
        if (proposed > current)
            return current + halfExtent <= minimum && proposed + halfExtent > minimum;
        if (proposed < current)
            return current - halfExtent >= maximum && proposed - halfExtent < maximum;
        return false;
    }

    private static void ValidateFinite(params double[] values)
    {
        if (values.Any(value => !double.IsFinite(value)))
            throw new ArgumentOutOfRangeException(nameof(values), "Room bounds and movement coordinates must be finite.");
    }
}

/// <summary>Axis-aligned rectangular obstacle in the room's horizontal coordinate frame.</summary>
public sealed record FirstPersonObstacle(double MinX, double MinZ, double MaxX, double MaxZ)
{
    public void Validate()
    {
        if (!double.IsFinite(MinX) || !double.IsFinite(MinZ) ||
            !double.IsFinite(MaxX) || !double.IsFinite(MaxZ) ||
            MaxX <= MinX || MaxZ <= MinZ)
            throw new ArgumentException("Obstacle bounds must be finite, non-empty rectangles.");
    }
}

/// <summary>Resolved horizontal visitor position after host collision constraints.</summary>
public readonly record struct FirstPersonMovementPosition(double X, double Z);

/// <summary>Host-owned seam for collision and reachability policy applied to movement proposals.</summary>
public interface IFirstPersonMovementConstraint
{
    FirstPersonMovementPosition Constrain(double currentX, double currentZ, double proposedX, double proposedZ);
}
