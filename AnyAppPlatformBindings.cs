#if WORKSHOP_USE_REPOSITORY_SOURCES
using TheSingularityWorkshop.FSM_COS;
using TheSingularityWorkshop.MicroBundleDomain;

namespace TheSingularityWorkshop.AnyApp;

/// <summary>
/// Creates explicit platform-slot-to-Domain bindings for portable bundles before FSM_COS activation.
/// Slot assignments persist independently of artifact versions and Domain IDs.
/// </summary>
internal static class AnyAppPlatformBindings
{
    public static PlatformMicroBundleDomainBindingSet Create(
        IEnumerable<IMicroBundle> bundles,
        IReadOnlyDictionary<ulong, string>? verifiedArtifactDigests = null,
        string? stateRoot = null)
    {
        ArgumentNullException.ThrowIfNull(bundles);

        var root = stateRoot ?? Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
            "TheSingularityWorkshop",
            "AnyApp",
            "Platform");
        if (string.IsNullOrWhiteSpace(root))
            throw new InvalidOperationException("AnyApp could not determine a persistent platform state directory.");

        var slotIndex = new PlatformMicroBundleSlotIndex(
            new FileSystemPlatformMicroBundleSlotStore(root));
        var bindings = new List<PlatformMicroBundleDomainBinding>();

        foreach (var bundle in bundles.OrderBy(candidate => candidate.Id))
        {
            ArgumentNullException.ThrowIfNull(bundle);
            if (bundle is not IPortableMicroBundle portable)
                continue;

            var identity = portable.PortableIdentity;
            if (!identity.IsValid)
                throw new InvalidOperationException(
                    $"Portable MicroBundle {bundle.Id} has an invalid portable identity.");

            string? verifiedDigest = null;
            if (verifiedArtifactDigests is not null)
                verifiedArtifactDigests.TryGetValue(bundle.Id, out verifiedDigest);

            if (identity.Sha256 is not null && string.IsNullOrWhiteSpace(verifiedDigest))
                throw new InvalidOperationException(
                    $"Portable MicroBundle {bundle.Id} pins a SHA-256 digest, but AnyApp has no verified artifact digest for that materialized bundle.");

            var platformSlot = slotIndex.ResolveOrAssign(identity.Ontology);
            bindings.Add(new PlatformMicroBundleDomainBinding(
                identity.Ontology,
                platformSlot,
                bundle.Id,
                bundle,
                identity.Version,
                verifiedDigest));
        }

        return new PlatformMicroBundleDomainBindingSet(bindings);
    }
}
#endif
