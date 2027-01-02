using System.Net.Http;
using TheSingularityWorkshop.FSM_COS;

namespace TheSingularityWorkshop.AnyApp;

public static class AnyAppRuntime
{
    public const ulong RuntimeId = MonikerExperience.RuntimeId;

    public static RuntimeAssembly Compose(
        RuntimeManifest manifest,
        IMicroBundleConfigurationSource? configurationSource = null,
        IEnumerable<TheSingularityWorkshop.MicroBundleDomain.IMicroBundle>? hostOwnedBundles = null)
    {
        ArgumentNullException.ThrowIfNull(manifest);

        var cos = new FsmCos(new AnyAppMicroBundleCatalog(hostOwnedBundles));
        return cos.Execute(manifest, configurationSource);
    }

#if WORKSHOP_USE_REPOSITORY_SOURCES
    /// <summary>
    /// Composes the canonical Experiences-owned manifest through the portable Repository/FSM_COS path.
    /// The host supplies its runtime/session identity separately; no local numeric handle is read from the manifest.
    /// </summary>
    public static Task<RuntimeAssembly> ComposePortableAsync(
        TheSingularityWorkshop.Experiences.Contracts.ExperienceManifest experience,
        ulong runtimeId,
        Uri repositoryEndpoint,
        string platformSlotStoreRoot,
        IMicroBundleConfigurationSource? hostLocalConfigurationSource = null,
        HttpClient? httpClient = null,
        CancellationToken cancellationToken = default)
    {
        var roots = ToPortableReferences(experience);
        return ComposePortableAsync(
            runtimeId,
            roots,
            repositoryEndpoint,
            platformSlotStoreRoot,
            hostLocalConfigurationSource,
            httpClient,
            cancellationToken);
    }

    /// <summary>
    /// Projects the canonical Experiences artifact roots into portable MicroBundle references.
    /// Canonical ordering matches ExperienceManifest.ToCanonicalJson(); repository handles,
    /// FSM_COS slots, and Domain numeric IDs are never copied into the manifest.
    /// </summary>
    internal static IReadOnlyList<TheSingularityWorkshop.MicroBundleDomain.PortableMicroBundleReference>
        ToPortableReferences(TheSingularityWorkshop.Experiences.Contracts.ExperienceManifest experience)
    {
        ArgumentNullException.ThrowIfNull(experience);
        experience.Validate();
        return Array.AsReadOnly(experience.Artifacts
            .OrderBy(artifact => artifact.StableKey, StringComparer.Ordinal)
            .Select(artifact => new TheSingularityWorkshop.MicroBundleDomain.PortableMicroBundleReference(
                artifact.BundleId,
                artifact.Version,
                artifact.Sha256))
            .ToArray());
    }

    /// <summary>
    /// Composes a digest-pinned portable MicroBundle closure through the existing
    /// Repository REST adapter and FSM_COS portable-root contract.
    /// </summary>
    /// <remarks>
    /// <paramref name="rootIdentities"/> contains portable ontology identities.
    /// Domain-owned numeric runtime IDs are discovered by the Repository materializer
    /// and reconciled by FSM_COS through the explicit platform-to-Domain binding set.
    /// The slot store is platform-local and must be stable for the lifetime of that platform.
    /// </remarks>
    public static async Task<RuntimeAssembly> ComposePortableAsync(
        ulong runtimeId,
        IEnumerable<TheSingularityWorkshop.MicroBundleDomain.PortableMicroBundleReference> rootIdentities,
        Uri repositoryEndpoint,
        string platformSlotStoreRoot,
        IMicroBundleConfigurationSource? configurationSource = null,
        HttpClient? httpClient = null,
        CancellationToken cancellationToken = default,
        IEnumerable<PortableExperienceConfigurationSnapshot>? configurationSnapshots = null)
    {
        if (runtimeId == 0)
            throw new ArgumentOutOfRangeException(nameof(runtimeId));
        ArgumentNullException.ThrowIfNull(rootIdentities);
        ArgumentNullException.ThrowIfNull(repositoryEndpoint);
        ArgumentException.ThrowIfNullOrWhiteSpace(platformSlotStoreRoot);

        var roots = rootIdentities.ToArray();
        ValidatePortableRoots(roots);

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
        var resolvedConfigurationSource = configurationSnapshots is null
            ? configurationSource
            : new PortableExperienceConfigurationSource(runtimeId, configurationSnapshots, bindings, configurationSource);
        return ComposePortable(runtimeId, roots, catalog, bindings, resolvedConfigurationSource);
    }

    /// <summary>Composes a complete portable Experience document, including its resolved configuration snapshots.</summary>
    /// <remarks>
    /// Configuration snapshots are bound only after Repository materialization has produced
    /// the explicit FSM_COS ontology-to-Domain binding set. Host-local fallback configuration
    /// remains separate and is consulted only for identities without a portable snapshot.
    /// </remarks>
    public static Task<RuntimeAssembly> ComposePortableAsync(
        PortableExperienceManifest experience,
        Uri repositoryEndpoint,
        string platformSlotStoreRoot,
        IMicroBundleConfigurationSource? hostLocalConfigurationSource = null,
        HttpClient? httpClient = null,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(experience);
        experience.Validate();
        return ComposePortableAsync(
            experience.RuntimeId,
            experience.ToPortableReferences(),
            repositoryEndpoint,
            platformSlotStoreRoot,
            hostLocalConfigurationSource,
            httpClient,
            cancellationToken,
            experience.Configurations);
    }

    /// <summary>
    /// Composes an already-preloaded portable closure through FSM_COS's portable manifest
    /// entry point. The catalog and binding set must originate from the same preload.
    /// </summary>
    internal static RuntimeAssembly ComposePortable(
        ulong runtimeId,
        IReadOnlyList<TheSingularityWorkshop.MicroBundleDomain.PortableMicroBundleReference> rootIdentities,
        IMicroBundleCatalog catalog,
        PlatformMicroBundleDomainBindingSet bindings,
        IMicroBundleConfigurationSource? configurationSource = null)
    {
        if (runtimeId == 0)
            throw new ArgumentOutOfRangeException(nameof(runtimeId));
        ArgumentNullException.ThrowIfNull(rootIdentities);
        ArgumentNullException.ThrowIfNull(catalog);
        ArgumentNullException.ThrowIfNull(bindings);

        var roots = rootIdentities.ToArray();
        ValidatePortableRoots(roots);

        var portableManifest = new PortableRuntimeManifest(
            runtimeId,
            Array.AsReadOnly(roots));

        IPortableFsmCos cos = new FsmCos(catalog);
        return cos.ExecutePortable(portableManifest, bindings, configurationSource);
    }

    private static void ValidatePortableRoots(
        IReadOnlyList<TheSingularityWorkshop.MicroBundleDomain.PortableMicroBundleReference> roots)
    {
        if (roots.Count == 0)
            throw new ArgumentException(
                "At least one portable composition root is required.",
                nameof(roots));

        if (roots.Any(root => !root.IsContentPinned) ||
            roots.Select(root => root.Ontology).Distinct(StringComparer.Ordinal).Count() != roots.Count)
            throw new ArgumentException(
                "Every portable root must have a unique canonical ontology and an exact SHA-256 content pin.",
                nameof(roots));
    }
#endif

    public static async Task<RuntimeAssembly> ComposeAsync(
        ExperienceManifest experience,
        Uri repositoryEndpoint,
        CancellationToken cancellationToken = default,
        IEnumerable<TheSingularityWorkshop.MicroBundleDomain.IMicroBundle>? hostOwnedBundles = null)
    {
        ArgumentNullException.ThrowIfNull(experience);
        ArgumentNullException.ThrowIfNull(repositoryEndpoint);

        if (!experience.UsesRepositoryArtifacts)
            return Compose(
                experience.ToRuntimeManifest(),
                experience.CreateConfigurationSource(),
                hostOwnedBundles);

        var catalog = new RepositoryMicroBundleCatalog(
            repositoryEndpoint,
            experience,
            hostOwnedBundles: hostOwnedBundles);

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
