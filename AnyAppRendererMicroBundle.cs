using TheSingularityWorkshop.FSM_COS;
using TheSingularityWorkshop.MicroBundleDomain;
using TheSingularityWorkshop.Renderer;

namespace TheSingularityWorkshop.AnyApp;

/// <summary>
/// Adapts the source-built Renderer capability as a native AnyApp bundle.
/// The host's current composition also contains non-portable native bundles, so
/// repository-portable identity is intentionally not asserted for this built-in adapter.
/// </summary>
#if WORKSHOP_USE_REPOSITORY_SOURCES
internal sealed class AnyAppRendererMicroBundle : IMicroBundle, IMicroBundleResolvedConfiguration
#else
internal sealed class AnyAppRendererMicroBundle : IMicroBundle
#endif
{
    private readonly RendererMicroBundle _renderer = new();

    public MicroBundleDescriptor Descriptor => _renderer.Descriptor;
    public ulong Id => _renderer.Id;
    public IReadOnlyList<MicroBundleDependencyRequest> Dependencies => _renderer.Dependencies;
    public bool IsLoaded => _renderer.IsLoaded;

    public void Load(IMicroBundleLoadContext context) => _renderer.Load(context);

    public bool Arbitrate(IMicroBundleArbitrationContext context, int roundIndex) =>
        _renderer.Arbitrate(context, roundIndex);

#if WORKSHOP_USE_REPOSITORY_SOURCES
    public ReadOnlyMemory<byte> ExportResolvedConfiguration() =>
        _renderer.ExportResolvedConfiguration();
#endif
}
