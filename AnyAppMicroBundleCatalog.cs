using TheSingularityWorkshop.MicroBundleDomain;
using TheSingularityWorkshop.FSM_COS;
using TheSingularityWorkshop.Experiences.Moniker;
using TheSingularityWorkshop.Experiences.Moniker.Motion.Wave;
using TheSingularityWorkshop.Renderer;
#if WORKSHOP_STORYBUILDER
using StoryBuilder.MicroBundle;
#endif

namespace TheSingularityWorkshop.AnyApp;

/// <summary>
/// The current native host catalog. Repository materialization will replace this
/// compiled catalog once published MicroBundles can be delivered independently.
/// </summary>
public sealed class AnyAppMicroBundleCatalog : IMicroBundleCatalog
{
    private readonly IReadOnlyDictionary<ulong, IMicroBundle> _bundles;

    /// <summary>
    /// Creates the native catalog and adds host-owned runtime bundles supplied by the caller.
    /// This is the injection seam for live Experience capabilities whose lifetime belongs to
    /// the host (for example, a scene provider backed by an already-created local session).
    /// </summary>
    public AnyAppMicroBundleCatalog(IEnumerable<IMicroBundle>? hostOwnedBundles = null)
    {
        var bundles = new Dictionary<ulong, IMicroBundle>
        {
            [MonikerMicroBundle.BundleId] = new MonikerMicroBundle(),
            [MonikerWaveMotionMicroBundle.BundleId] = new MonikerWaveMotionMicroBundle(),
            [ForgeMicroBundle.BundleId] = new ForgeMicroBundle(),
            [RendererMicroBundle.BundleId] = new AnyAppRendererMicroBundle(),
#if WORKSHOP_STORYBUILDER
            [StoryBuilderAuthoringBundle.BundleId] = new StoryBuilderAuthoringBundle(),
#endif
        };

        foreach (var bundle in hostOwnedBundles ?? [])
        {
            ArgumentNullException.ThrowIfNull(bundle);
            if (!bundles.TryAdd(bundle.Id, bundle))
                throw new InvalidOperationException(
                    $"Host-owned MicroBundle ID {bundle.Id} is already registered in the AnyApp catalog.");
        }

        _bundles = bundles;
    }

    /// <summary>Bundle identities actually registered in this host catalog.</summary>
    public IReadOnlyCollection<ulong> AvailableBundleIds => _bundles.Keys.ToArray();

    public bool TryResolve(ulong bundleId, out IMicroBundle? bundle) =>
        _bundles.TryGetValue(bundleId, out bundle);

    public bool TryResolve(ulong bundleId, string version, out IMicroBundle? bundle)
    {
        if (!_bundles.TryGetValue(bundleId, out bundle) || bundle is null)
            return false;

        if (string.IsNullOrWhiteSpace(version) ||
            string.Equals(bundle.Descriptor.Version, version, StringComparison.Ordinal))
            return true;

        bundle = null;
        return false;
    }
}
