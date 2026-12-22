#if WORKSHOP_USE_REPOSITORY_SOURCES
using System.IO;
using System.Security.Cryptography;
using TheSingularityWorkshop.MicroBundleRepository.Core;

namespace TheSingularityWorkshop.AnyApp;

/// <summary>
/// Reconciles one portable Experience against Repository's current immutable publication.
/// The selected manifest is returned to the caller so composition can consume that exact
/// selection without performing a second mutable-pointer lookup.
/// </summary>
public static class PortableExperienceStartupCoordinator
{
    public static async Task<PortableExperienceStartupDecision> ReconcileAsync(
        ulong experienceId,
        IPortableExperienceStartupStore store,
        Func<ulong, CancellationToken, Task<ExperienceArtifactAddress?>> getPublishedAddressAsync,
        Func<ExperienceArtifactAddress, CancellationToken, Task<byte[]>> readExactAsync,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(store);
        ArgumentNullException.ThrowIfNull(getPublishedAddressAsync);
        ArgumentNullException.ThrowIfNull(readExactAsync);
        if (experienceId == 0)
            throw new ArgumentOutOfRangeException(nameof(experienceId));

        PortableExperienceStartupSnapshot? cached;
        try
        {
            cached = await store.LoadAsync(experienceId, cancellationToken).ConfigureAwait(false);
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested) { throw; }
        catch
        {
            return PortableExperienceStartupDecision.Browse;
        }

        PortableExperienceManifest? cachedManifest = null;
        if (cached is not null)
        {
            try { cachedManifest = ValidateSnapshot(experienceId, cached); }
            catch { cached = null; }
        }

        ExperienceArtifactAddress? current;
        try
        {
            current = await getPublishedAddressAsync(experienceId, cancellationToken).ConfigureAwait(false);
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested) { throw; }
        catch
        {
            return cached is null
                ? PortableExperienceStartupDecision.Browse
                : new PortableExperienceStartupDecision(cachedManifest, cached.Address, IsStale: true, ShouldBrowse: false);
        }

        // A reachable catalog that confirms there is no publication is different from
        // an unavailable catalog: do not silently launch a cached artifact that was unpublished.
        if (current is null)
            return PortableExperienceStartupDecision.Browse;

        try
        {
            ValidateAddress(experienceId, current);
        }
        catch
        {
            return cached is null
                ? PortableExperienceStartupDecision.Browse
                : new PortableExperienceStartupDecision(cachedManifest, cached.Address, IsStale: true, ShouldBrowse: false);
        }

        if (cached is not null && SameAddress(cached.Address, current))
            return new PortableExperienceStartupDecision(cachedManifest, current, IsStale: false, ShouldBrowse: false);

        try
        {
            var bytes = await readExactAsync(current, cancellationToken).ConfigureAwait(false);
            var manifest = PortableExperienceManifest.Parse(bytes);
            if (manifest.ExperienceId != current.ExperienceId ||
                !string.Equals(manifest.Version, current.Version, StringComparison.Ordinal))
                throw new InvalidDataException("The exact published portable manifest identity does not match its address.");

            if (!string.Equals(Sha256(bytes), current.ContentHash, StringComparison.Ordinal))
                throw new InvalidDataException("The exact published portable manifest bytes do not match the publication content hash.");

            var snapshot = new PortableExperienceStartupSnapshot(current, bytes);
            await store.SaveAsync(snapshot, cancellationToken).ConfigureAwait(false);
            return new PortableExperienceStartupDecision(manifest, current, IsStale: false, ShouldBrowse: false);
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested) { throw; }
        catch
        {
            return cached is null
                ? PortableExperienceStartupDecision.Browse
                : new PortableExperienceStartupDecision(cachedManifest, cached.Address, IsStale: true, ShouldBrowse: false);
        }
    }

    private static PortableExperienceManifest ValidateSnapshot(
        ulong experienceId,
        PortableExperienceStartupSnapshot snapshot)
    {
        ValidateAddress(experienceId, snapshot.Address);
        if (snapshot.ManifestBytes is null || snapshot.ManifestBytes.Length == 0 ||
            !string.Equals(Sha256(snapshot.ManifestBytes), snapshot.Address.ContentHash, StringComparison.Ordinal))
            throw new InvalidDataException("The cached portable Experience generation failed its content hash check.");

        var manifest = PortableExperienceManifest.Parse(snapshot.ManifestBytes);
        if (manifest.ExperienceId != snapshot.Address.ExperienceId ||
            !string.Equals(manifest.Version, snapshot.Address.Version, StringComparison.Ordinal))
            throw new InvalidDataException("The cached portable Experience generation does not match its immutable address.");
        return manifest;
    }

    private static void ValidateAddress(ulong experienceId, ExperienceArtifactAddress address)
    {
        ArgumentNullException.ThrowIfNull(address);
        if (address.ExperienceId != experienceId ||
            string.IsNullOrWhiteSpace(address.Version) ||
            address.ContentHash is not { Length: 64 } ||
            address.ContentHash.Any(c => !((c >= '0' && c <= '9') || (c >= 'a' && c <= 'f'))))
            throw new InvalidDataException("The portable Experience publication address is invalid or belongs to another Experience.");
    }

    private static bool SameAddress(ExperienceArtifactAddress left, ExperienceArtifactAddress right) =>
        left.ExperienceId == right.ExperienceId &&
        string.Equals(left.Version, right.Version, StringComparison.Ordinal) &&
        string.Equals(left.ContentHash, right.ContentHash, StringComparison.Ordinal);

    private static string Sha256(ReadOnlySpan<byte> bytes) =>
        Convert.ToHexString(SHA256.HashData(bytes)).ToLowerInvariant();
}

/// <summary>
/// Storage boundary for an atomic cache generation. Implementations must persist the address
/// and exact manifest bytes as one indivisible generation; partial writes must never be loaded.
/// </summary>
public interface IPortableExperienceStartupStore
{
    Task<PortableExperienceStartupSnapshot?> LoadAsync(ulong experienceId, CancellationToken cancellationToken = default);
    Task SaveAsync(PortableExperienceStartupSnapshot snapshot, CancellationToken cancellationToken = default);
}

/// <summary>An immutable publication address paired with the exact bytes fetched for it.</summary>
public sealed record PortableExperienceStartupSnapshot(
    ExperienceArtifactAddress Address,
    byte[] ManifestBytes);

/// <summary>
/// Startup selection. IsStale means the cached immutable identity was retained without
/// successful current-catalog reconciliation; it does not imply that MicroBundle closure
/// bytes are available offline or that composition may proceed.
/// </summary>
public sealed record PortableExperienceStartupDecision(
    PortableExperienceManifest? Manifest,
    ExperienceArtifactAddress? Address,
    bool IsStale,
    bool ShouldBrowse)
{
    public static PortableExperienceStartupDecision Browse { get; } = new(null, null, IsStale: false, ShouldBrowse: true);
}
#endif
