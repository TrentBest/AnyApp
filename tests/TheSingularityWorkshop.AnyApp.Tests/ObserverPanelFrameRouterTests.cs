using System.Numerics;
using TheSingularityWorkshop.Renderer;
using Xunit;

namespace TheSingularityWorkshop.AnyApp.Tests;

public sealed class ObserverPanelFrameRouterTests
{
    [Fact]
    public void OneObserverFrameCanFanOutToTwoPanelsWithoutReevaluation()
    {
        var frame = CreateFrame();
        var envelope = new ObserverFrameEnvelope(
            "observer-main", observerRevision: 4, sourceRevision: 12, frameSequence: 8, frame);
        var router = new ObserverPanelFrameRouter();

        router.Route(envelope, ["panel-left", "panel-right"]);

        Assert.True(router.TryGetFrame("panel-left", out var left));
        Assert.True(router.TryGetFrame("panel-right", out var right));
        Assert.Same(envelope, left);
        Assert.Same(envelope, right);
        Assert.Same(frame, left!.Frame);
        Assert.Equal(8L, right!.FrameSequence);
    }

    [Fact]
    public void DifferentObserversRetainIndependentFrameProvenance()
    {
        var router = new ObserverPanelFrameRouter();
        var near = new ObserverFrameEnvelope(
            "observer-near", observerRevision: 3, sourceRevision: 12, frameSequence: 20, CreateFrame());
        var distant = new ObserverFrameEnvelope(
            "observer-distant", observerRevision: 9, sourceRevision: 12, frameSequence: 21, CreateFrame());

        router.Route(near, ["near-panel"]);
        router.Route(distant, ["distant-panel"]);

        Assert.True(router.TryGetFrame("near-panel", out var nearResult));
        Assert.True(router.TryGetFrame("distant-panel", out var distantResult));
        Assert.Equal("observer-near", nearResult!.ObserverId);
        Assert.Equal(3L, nearResult.ObserverRevision);
        Assert.Equal("observer-distant", distantResult!.ObserverId);
        Assert.Equal(9L, distantResult.ObserverRevision);
        Assert.Equal(12L, nearResult.SourceRevision);
        Assert.Equal(12L, distantResult.SourceRevision);
    }

    [Fact]
    public void ReplacingOnePanelFrameDoesNotMutateAnotherObserversPanel()
    {
        var router = new ObserverPanelFrameRouter();
        var firstObserver = new ObserverFrameEnvelope(
            "observer-a", 1, 5, 1, CreateFrame());
        var secondObserver = new ObserverFrameEnvelope(
            "observer-b", 1, 5, 1, CreateFrame());
        var revisedFirstObserver = new ObserverFrameEnvelope(
            "observer-a", 2, 5, 2, CreateFrame());

        router.Route(firstObserver, ["a-panel"]);
        router.Route(secondObserver, ["b-panel"]);
        router.Route(revisedFirstObserver, ["a-panel"]);

        Assert.True(router.TryGetFrame("a-panel", out var a));
        Assert.True(router.TryGetFrame("b-panel", out var b));
        Assert.Same(revisedFirstObserver, a);
        Assert.Same(secondObserver, b);
        Assert.Equal(1L, b!.ObserverRevision);
    }

    [Fact]
    public void OlderObserverRevisionCannotReplacePublishedFrame()
    {
        var router = new ObserverPanelFrameRouter();
        var current = new ObserverFrameEnvelope("observer-a", 8, 12, 30, CreateFrame());
        var stale = new ObserverFrameEnvelope("observer-a", 7, 13, 31, CreateFrame());

        Assert.True(router.TryRoute(current, ["panel"]));
        Assert.False(router.TryRoute(stale, ["panel"]));

        Assert.True(router.TryGetFrame("panel", out var actual));
        Assert.Same(current, actual);
    }

    [Fact]
    public void OlderSourceRevisionCannotReplaceNewerObserverFrame()
    {
        var router = new ObserverPanelFrameRouter();
        var current = new ObserverFrameEnvelope("observer-a", 8, 12, 30, CreateFrame());
        var staleSource = new ObserverFrameEnvelope("observer-a", 9, 11, 31, CreateFrame());

        Assert.True(router.TryRoute(current, ["panel"]));
        Assert.False(router.TryRoute(staleSource, ["panel"]));

        Assert.True(router.TryGetFrame("panel", out var actual));
        Assert.Same(current, actual);
    }

    [Fact]
    public void StaleFanOutIsRejectedAtomicallyAcrossAllTargetPanels()
    {
        var router = new ObserverPanelFrameRouter();
        var newer = new ObserverFrameEnvelope("observer-a", 5, 10, 20, CreateFrame());
        var other = new ObserverFrameEnvelope("observer-b", 1, 1, 1, CreateFrame());
        var stale = new ObserverFrameEnvelope("observer-a", 4, 11, 21, CreateFrame());

        Assert.True(router.TryRoute(newer, ["already-newer"]));
        Assert.True(router.TryRoute(other, ["would-have-been-overwritten"]));

        Assert.False(router.TryRoute(stale, ["would-have-been-overwritten", "already-newer"]));

        Assert.True(router.TryGetFrame("would-have-been-overwritten", out var untouched));
        Assert.Same(other, untouched);
        Assert.True(router.TryGetFrame("already-newer", out var retained));
        Assert.Same(newer, retained);
    }

    [Fact]
    public void DifferentObserverCanRebindPanelToNewSession()
    {
        var router = new ObserverPanelFrameRouter();
        var oldSession = new ObserverFrameEnvelope("session-old", 100, 100, 100, CreateFrame());
        var newSession = new ObserverFrameEnvelope("session-new", 0, 0, 0, CreateFrame());

        Assert.True(router.TryRoute(oldSession, ["panel"]));
        Assert.True(router.TryRoute(newSession, ["panel"]));

        Assert.True(router.TryGetFrame("panel", out var actual));
        Assert.Same(newSession, actual);
    }

    private static RenderFrame CreateFrame() => new(
        new RenderView(Vector3.Zero, Matrix4x4.Identity, Matrix4x4.Identity),
        Array.Empty<RenderDrawCommand>());
}
