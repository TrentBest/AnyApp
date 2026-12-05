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
    /// <paramref name="rootIdentities"/> contains portable ontology identities;
    /// <paramref name="manifest"/> contains Domain-owned numeric runtime IDs.
    /// Each root must match exactly one pinned manifest entry after materialization.
    /// The slot store is platform-local and must be stable for the lifetime of that platform.
    /// </remarks>
    public static async Task<RuntimeAssembly> ComposePortableAsync(
        RuntimeManifest manifest,
        IEnumerable<TheSingularityWorkshop.MicroBundleDomain.PortableMicroBundleReference> rootIdentities,
        Uri repositoryEndpoint,
        string platformSlotStoreRoot,
        IMicroBundleConfigurationSource? configurationSource = null,
        HttpClient? httpClient = null,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(manifest);
        ArgumentNullException.ThrowIfNull(rootIdentities);
        ArgumentNullException.ThrowIfNull(repositoryEndpoint);
        ArgumentException.ThrowIfNullOrWhiteSpace(platformSlotStoreRoot);

        var roots = rootIdentities.ToArray();
        if (roots.Length == 0 || roots.Length != manifest.Bundles.Count)
            throw new ArgumentException(
                "Portable root identities must correspond one-to-one with the runtime manifest's composition roots.",
                nameof(rootIdentities));

        if (roots.Any(root => !root.IsContentPinned) ||
            roots.Select(root => root.Ontology).Distinct(StringComparer.Ordinal).Count() != roots.Length)
            throw new ArgumentException(
                "Every portable root must have a unique canonical ontology and an exact SHA-256 content pin.",
                nameof(rootIdentities));

        if (manifest.Bundles.Any(root => !root.IsPinned) ||
            manifest.Bundles.Select(root => root.BundleId).Distinct().Count() != manifest.Bundles.Count)
            throw new ArgumentException(
                "Every runtime composition root must have a unique Domain ID, exact version, and matching SHA-256 content pin.",
                nameof(manifest));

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
        var expectedRootIds = new HashSet<ulong>();
        foreach (var root in roots)
        {
            if (!bindings.TryGetByOntology(root.Ontology, out var binding) || binding is null)
                throw new InvalidOperationException(
                    $"Portable root '{root.Ontology}' has no explicit platform-to-Domain binding.");

            if (!string.Equals(binding.Version, root.Version, StringComparison.Ordinal) ||
                !string.Equals(binding.VerifiedSha256, root.Sha256, StringComparison.Ordinal))
                throw new InvalidOperationException(
                    $"Portable root '{root.Ontology}' does not match its verified exact artifact identity.");

            expectedRootIds.Add(binding.DomainBundleId);
        }

        foreach (var request in manifest.Bundles)
        {
            var binding = bindings.Bindings.SingleOrDefault(candidate =>
                candidate.DomainBundleId == request.BundleId);
            if (binding is null ||
                !expectedRootIds.Remove(request.BundleId) ||
                !string.Equals(binding.Version, request.Version, StringComparison.Ordinal) ||
                !string.Equals(binding.VerifiedSha256, request.ContentHash, StringComparison.Ordinal))
                throw new InvalidOperationException(
                    $"Runtime manifest root {request.BundleId} does not match exactly one verified portable root binding.");
        }

        if (expectedRootIds.Count != 0)
            throw new InvalidOperationException(
                "One or more portable roots are absent from the runtime manifest's composition roots.");

        // FsmCos performs a second, pre-activation projection check over the entire
        // resolved closure before invoking any MicroBundle Load callback.
        return new FsmCos(catalog).Execute(
            manifest,
            configurationSource,
            providerResolver: null,
            bindings);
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
