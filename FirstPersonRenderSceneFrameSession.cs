using System.Numerics;
using TheSingularityWorkshop.FSM_COS;
using TheSingularityWorkshop.MicroBundleDomain;
using TheSingularityWorkshop.Renderer;

namespace TheSingularityWorkshop.AnyApp;

/// <summary>
/// Owns the scene-source lease for one composed runtime's first-person frame session.
/// </summary>
/// <remarks>
/// Resolve once when the host session is created, then reuse this object for every frame.
/// The persistent lease enforces source identity and monotonic snapshot revisions across
/// the session; it does not select representations or execute a rendering backend.
/// </remarks>
public sealed class FirstPersonRenderSceneFrameSession
{
    private readonly FirstPersonRenderSceneSourceLease _sourceLease;

    /// <summary>Creates a frame session bound to the unique scene provider in a composed runtime.</summary>
    public FirstPersonRenderSceneFrameSession(RuntimeAssembly runtime)
    {
        ArgumentNullException.ThrowIfNull(runtime);
        _sourceLease = FirstPersonRenderSceneSourceResolver.CreateLease(runtime);
    }

    /// <summary>Creates a frame session bound to the unique provider among runtime bundles.</summary>
    public FirstPersonRenderSceneFrameSession(IEnumerable<IMicroBundle> runtimeBundles)
    {
        ArgumentNullException.ThrowIfNull(runtimeBundles);
        _sourceLease = FirstPersonRenderSceneSourceResolver.CreateLease(runtimeBundles);
    }

    /// <summary>Captures the next source snapshot and stamps it with the supplied host observer state.</summary>
    public RenderFrame CreateFrame(
        string observerId,
        FirstPersonObserverSnapshot observer,
        Matrix4x4 projection) =>
        CreatePresentation(observerId, observer, projection).Frame;

    /// <summary>Captures one coherent scene publication and stamps its first-person observer frame.</summary>
    public FirstPersonRenderScenePresentation CreatePresentation(
        string observerId,
        FirstPersonObserverSnapshot observer,
        Matrix4x4 projection) =>
        FirstPersonRenderSceneFrameAdapter.CreatePresentation(_sourceLease, observerId, observer, projection);
}
