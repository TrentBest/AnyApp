using System.Net.Http;
using TheSingularityWorkshop.FSM_COS;

namespace TheSingularityWorkshop.AnyApp;

public static class AnyAppRuntime
{
    public const ulong RuntimeId = MonikerExperience.RuntimeId;

    public static RuntimeAssembly Compose(
        RuntimeManifest manifest,
        IMicroBundleConfigurationSource? configurationSource = null)
    {
        ArgumentNullException.ThrowIfNull(manifest);

        var cos = new FsmCos(new AnyAppMicroBundleCatalog());
        return cos.Execute(manifest, configurationSource);
    }

#if WORKSHOP_USE_REPOSITORY_SOURCES
    /// <summary>
    /// Composes a digest-pinned portable MicroBundle closure through the existing
    /// Repository REST adapter and FSM_COS platform-to-Domain binding contract.
    /// </summary>
    /// <remarks>
    /// <paramref name="rootIdentities"/> contains portable ontology identities.
    /// Domain-owned numeric runtime IDs are discovered from materialized bundles and
    /// mapped explicitly before FSM_COS activation. The slot store is platform-local
    /// and must be stable for the lifetime of that platform.
    /// </remarks>
    public static async Task<RuntimeAssembly> ComposePortableAsync(
        ulong runtimeId,
        IEnumerable<TheSingularityWorkshop.MicroBundleDomain.PortableMicroBundleReference> rootIdentities,
        Uri repositoryEndpoint,
        string platformSlotStoreRoot,
        IMicroBundleConfigurationSource? configurationSource = null,
        HttpClient? httpClient = null,
        CancellationToken cancellationToken = default)
    {
        if (runtimeId == 0)
            throw new ArgumentOutOfRangeException(nameof(runtimeId));
        ArgumentNullException.ThrowIfNull(rootIdentities);
        ArgumentNullException.ThrowIfNull(repositoryEndpoint);
        ArgumentException.ThrowIfNullOrWhiteSpace(platformSlotStoreRoot);

        var roots = rootIdentities.ToArray();
        if (roots.Length == 0)
            throw new ArgumentException(
                "At least one portable composition root is required.",
                nameof(rootIdentities));

        if (roots.Any(root => !root.IsContentPinned) ||
            roots.Select(root => root.Ontology).Distinct(StringComparer.Ordinal).Count() != roots.Length)
            throw new ArgumentException(
                "Every portable root must have a unique canonical ontology and an exact SHA-256 content pin.",
                nameof(rootIdentities));

        using var ownedClient = httpClient is null ? new HttpClient() : null;
        var client = httpClient ?? ownedClient!;
        var repository = new TheSingularityWorkshop.MicroBundleRepository.Rest.RestMicroBundleRepository(
            repositoryEndpoint,
            new TheSingularityWorkshop.FSM_REST.HttpClientRestTransport(client));
        var slotIndex = new PlatformMicroBundleSlotIndex(
            new FileSystemPlatformMicroBundleSlotStore(platformSlotStoreRoot));
        var catalog = new TheSingularityWorkshop.MicroBundleRepository.FSM_COS.RestPortableMicroBundleCatalog(
            repository,
            new TheSingularityWorkshop.MicroBundleRepository.FSM_COS.AssemblyMicroBundleArtifactMaterializer(),
            slotIndex);

        var bindings = await catalog.PreloadClosureAsync(roots, cancellationToken);
        var runtimeRoots = new List<MicroBundleManifestEntry>(roots.Length);
        foreach (var root in roots)
        {
            if (!bindings.TryGetByOntology(root.Ontology, out var binding) || binding is null)
                throw new InvalidOperationException(
                    $"Portable root '{root.Ontology}' has no explicit platform-to-Domain binding.");

            if (!string.Equals(binding.Version, root.Version, StringComparison.Ordinal) ||
                !string.Equals(binding.VerifiedSha256, root.Sha256, StringComparison.Ordinal))
                throw new InvalidOperationException(
                    $"Portable root '{root.Ontology}' does not match its verified exact artifact identity.");

            // Domain IDs are discovered from the materialized bundles, never authored
            // into the portable Experience identity or guessed from Repository addresses.
            runtimeRoots.Add(new MicroBundleManifestEntry(
                binding.DomainBundleId,
                binding.Version,
                binding.VerifiedSha256));
        }

        var runtimeManifest = new RuntimeManifest(runtimeId, runtimeRoots);

        // FsmCos performs a second, pre-activation projection check over the entire
        // resolved closure before invoking any MicroBundle Load callback.
        return new FsmCos(catalog).Execute(
            runtimeManifest,
            configurationSource,
            providerResolver: null,
            domainBindingSet: bindings);
    }
#endif

    public static async Task<RuntimeAssembly> ComposeAsync(
        ExperienceManifest experience,
        Uri repositoryEndpoint,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(experience);
        ArgumentNullException.ThrowIfNull(repositoryEndpoint);

        if (!experience.UsesRepositoryArtifacts)
            return Compose(experience.ToRuntimeManifest(), experience.CreateConfigurationSource());

        var catalog = new RepositoryMicroBundleCatalog(
            repositoryEndpoint,
            experience);

        var runtimeManifest = experience.ToRuntimeManifest();
        await catalog.PreloadClosureAsync(
            runtimeManifest.Bundles.Select(bundle => bundle.BundleId),
            cancellationToken);

        var configurationSource = await catalog.CreateConfigurationSourceAsync(
            experience,
            experience.CreateConfigurationSource(),
            cancellationToken);
        return new FsmCos(catalog).Execute(runtimeManifest, configurationSource);
    }
}
