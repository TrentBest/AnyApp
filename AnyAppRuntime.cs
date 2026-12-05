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

        var catalog = new AnyAppMicroBundleCatalog();
        var cos = new FsmCos(catalog);
#if WORKSHOP_USE_REPOSITORY_SOURCES
        var domainBindingSet = AnyAppPlatformBindings.Create(catalog.Bundles);
        return cos.Execute(
            manifest,
            configurationSource,
            providerResolver: null,
            domainBindingSet);
#else
        return cos.Execute(manifest, configurationSource);
#endif
    }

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
#if WORKSHOP_USE_REPOSITORY_SOURCES
        var artifactCatalogue = experience.GetArtifactCatalogue();
        var verifiedDigests = artifactCatalogue.ToDictionary(
            identity => identity.BundleId,
            identity => identity.ContentHash);
        var materializedBundles = artifactCatalogue
            .Select(identity => catalog.TryResolve(identity.BundleId, out var bundle) ? bundle : null)
            .OfType<TheSingularityWorkshop.MicroBundleDomain.IMicroBundle>()
            .ToArray();
        var domainBindingSet = AnyAppPlatformBindings.Create(materializedBundles, verifiedDigests);
        return new FsmCos(catalog).Execute(
            runtimeManifest,
            configurationSource,
            providerResolver: null,
            domainBindingSet);
#else
        return new FsmCos(catalog).Execute(runtimeManifest, configurationSource);
#endif
    }
}
