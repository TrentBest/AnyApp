#if WORKSHOP_STORYBUILDER
using StoryBuilder.Core.Models;
using StoryBuilder.MicroBundle;
using StoryBuilder.Persistence;

namespace TheSingularityWorkshop.AnyApp;

/// <summary>
/// Validates a captured StoryBuilder composition package against this host's registered
/// MicroBundles and explicitly available capabilities, then exposes a native authoring
/// surface only when the complete package is valid.
/// </summary>
public sealed class AnyAppStoryBuilderCompositionPackageAdapter
{
    private readonly AnyAppMicroBundleCatalog _bundleCatalog;
    private readonly IReadOnlySet<string> _availableCapabilities;

    public AnyAppStoryBuilderCompositionPackageAdapter(
        AnyAppMicroBundleCatalog? bundleCatalog = null,
        IEnumerable<string>? availableCapabilities = null)
    {
        _bundleCatalog = bundleCatalog ?? new AnyAppMicroBundleCatalog();
        _availableCapabilities = new HashSet<string>(
            availableCapabilities ?? Array.Empty<string>(),
            StringComparer.Ordinal);
    }

    /// <summary>
    /// Validates exact package bytes before creating a native surface. Any validation or
    /// host-version failure returns no surface and therefore exposes no restored workspace.
    /// </summary>
    public AnyAppStoryBuilderPackageLoadResult Load(CompositionPackageArtifact artifact)
    {
        ArgumentNullException.ThrowIfNull(artifact);

        var validation = new CompositionPackageReader().ValidateAndRestore(
            artifact,
            _bundleCatalog.AvailableBundleIds,
            _availableCapabilities);

        if (!validation.IsValid ||
            validation.Manifest is null ||
            validation.Configuration is null ||
            validation.Session is null)
        {
            return AnyAppStoryBuilderPackageLoadResult.Failed(validation.Errors);
        }

        var hostErrors = new List<string>();
        foreach (var requirement in validation.Manifest.Bundles)
        {
            if (_bundleCatalog.TryResolve(requirement.BundleId, requirement.Version, out _))
                continue;

            if (requirement.Required)
            {
                hostErrors.Add(
                    $"Required MicroBundle '{requirement.BundleId}' version '{requirement.Version}' is not registered at that exact version in AnyApp.");
            }
        }

        if (hostErrors.Count > 0)
            return AnyAppStoryBuilderPackageLoadResult.Failed(
                hostErrors,
                validation.Manifest,
                validation.Configuration);

        return new AnyAppStoryBuilderPackageLoadResult(
            true,
            Array.Empty<string>(),
            validation.Manifest,
            validation.Configuration,
            new StoryBuilderAuthoringSurface(validation.Session));
    }
}

/// <summary>
/// The current host has no registered optional platform capabilities. Keeping this set
/// empty is deliberate: packages that require GPU, audio, filesystem, or other capabilities
/// fail closed until AnyApp implements and registers those capabilities.
/// </summary>
public sealed record AnyAppStoryBuilderPackageLoadResult(
    bool IsValid,
    IReadOnlyList<string> Errors,
    CompositionPackageManifest? Manifest,
    CompositionPackageConfiguration? Configuration,
    StoryBuilderAuthoringSurface? Surface)
{
    public static AnyAppStoryBuilderPackageLoadResult Failed(
        IReadOnlyList<string> errors,
        CompositionPackageManifest? manifest = null,
        CompositionPackageConfiguration? configuration = null) =>
        new(false, errors.ToArray(), manifest, configuration, null);
}
#endif
