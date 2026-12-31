using TheSingularityWorkshop.FSM_COS;
using TheSingularityWorkshop.MicroBundleDomain;
using TheSingularityWorkshop.Renderer;

namespace TheSingularityWorkshop.AnyApp;

/// <summary>Resolves the single scene-snapshot provider owned by a composed runtime.</summary>
/// <remarks>
/// Discovery is deliberately passive: it never captures a snapshot. Zero or ambiguous
/// providers fail closed so host composition cannot silently bind an arbitrary scene.
/// </remarks>
public static class FirstPersonRenderSceneSourceResolver
{
    /// <summary>Creates a source lease from the unique scene provider in a composed runtime.</summary>
    public static FirstPersonRenderSceneSourceLease CreateLease(RuntimeAssembly runtime)
    {
        ArgumentNullException.ThrowIfNull(runtime);
        return CreateLease(runtime.Bundles);
    }

    /// <summary>Creates a source lease from the unique scene provider among loaded bundles.</summary>
    public static FirstPersonRenderSceneSourceLease CreateLease(IEnumerable<IMicroBundle> bundles)
    {
        ArgumentNullException.ThrowIfNull(bundles);

        var providers = bundles.OfType<IRenderSceneSnapshotSource>().ToArray();
        if (providers.Length == 0)
            throw new InvalidOperationException(
                "The composed runtime does not contain an IRenderSceneSnapshotSource provider.");

        if (providers.Length > 1)
            throw new InvalidOperationException(
                $"The composed runtime contains {providers.Length} IRenderSceneSnapshotSource providers; an explicit binding is required.");

        return new FirstPersonRenderSceneSourceLease(providers[0]);
    }
}
