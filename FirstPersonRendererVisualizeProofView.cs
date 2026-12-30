using System.Globalization;
using System.Numerics;
using System.Windows;
using System.Windows.Media;
using System.Windows.Input;
using TheSingularityWorkshop.Renderer;
using TheSingularityWorkshop.Renderer.Diagnostics;
using TheSingularityWorkshop.Renderer.VisualizeAdapter;
using TheSingularityWorkshop.Visualize;

namespace TheSingularityWorkshop.AnyApp;

/// <summary>
/// Native first-person input proof that sends accepted host observer snapshots through Renderer
/// selection and Visualize frame adaptation before presenting a CPU/WPF diagnostic point field.
/// </summary>
/// <remarks>
/// This is an integration and camera proof, not a production environment, collision system,
/// Visualize GPU backend, or pixel-output proof. The diagnostic source is the Renderer-owned
/// deterministic scene workload. Resource resolution and backend execution remain separate gates.
/// </remarks>
public sealed class FirstPersonRendererVisualizeProofView : FrameworkElement, IDisposable
{
    private const string ObserverId = "anyapp-native-walkabout-observer";
    private const string SourceId = "anyapp-renderer-diagnostic-field";
    private const string PanelId = "anyapp-native-walkabout-panel";
    private const long SourceRevision = 1;
    private const string SourceRevisionId = "renderer-diagnostic-field:revision-1";

    private static readonly IReadOnlyList<RenderDrawCommand> Candidates =
        RendererDiagnosticScene.CreateCommands(1_000)
            .Select(command => new RenderDrawCommand(
                command.Geometry,
                command.Material,
                Matrix4x4.CreateTranslation(
                    command.WorldTransform.M41 * 18f,
                    command.WorldTransform.M42 * 18f,
                    -30f),
                command.IndexCount,
                command.FirstIndex,
                command.BaseVertex,
                command.Representation,
                command.Instances,
                command.InstanceCount,
                command.FirstInstance,
                command.Entity,
                command.PartId))
            .ToArray();

    private readonly FirstPersonHostController _controller =
        new("world-right-handed-y-up", "meters");
    private readonly WpfFirstPersonInputAdapter _input;
    private readonly ObserverPanelFrameRouter _router = new();
    private readonly RendererFrameAdapter _visualizeAdapter = new();
    private VisualizerFrame? _frame;
    private FirstPersonObserverSnapshot _observer;
    private long _frameSequence;
    private bool _disposed;

    public FirstPersonRendererVisualizeProofView(Window hostWindow)
    {
        ArgumentNullException.ThrowIfNull(hostWindow);
        Focusable = true;
        ClipToBounds = true;
        _observer = _controller.Snapshot;
        _input = new WpfFirstPersonInputAdapter(hostWindow, _controller);
        _input.SnapshotChanged += OnSnapshotChanged;
        SizeChanged += OnSizeChanged;
        Loaded += OnLoaded;
        RefreshFrame(_observer);
    }

    private void OnLoaded(object sender, RoutedEventArgs args)
    {
        Focus();
        Keyboard.Focus(this);
        RefreshFrame(_controller.Snapshot);
    }

    private void OnSizeChanged(object sender, SizeChangedEventArgs args) =>
        RefreshFrame(_controller.Snapshot);

    private void OnSnapshotChanged(FirstPersonObserverSnapshot snapshot) =>
        RefreshFrame(snapshot);

    private void RefreshFrame(FirstPersonObserverSnapshot observer)
    {
        if (_disposed || ActualWidth <= 0 || ActualHeight <= 0)
            return;

        _observer = observer;
        var selection = RenderCommandReducer.Reduce(Candidates, RendererRepresentation.Interactive);
        var aspect = (float)(ActualWidth / ActualHeight);
        var projection = Matrix4x4.CreatePerspectiveFieldOfView(
            MathF.PI / 3f,
            Math.Clamp(aspect, 0.25f, 4f),
            0.1f,
            500f);

        // One accepted host snapshot supplies both the view transform and observer provenance.
        var rendererFrame = FirstPersonObserverRenderFrameAdapter.Create(
            ObserverId,
            observer,
            SourceId,
            SourceRevision,
            selection.Commands,
            projection,
            SourceRevisionId);

        var envelope = new ObserverFrameEnvelope(
            ObserverId,
            observer.Revision,
            SourceRevision,
            checked(++_frameSequence),
            rendererFrame);

        if (!_router.TryRoute(envelope, [PanelId]) ||
            !_router.TryGetFrame(PanelId, out var routed) ||
            routed is null)
            return;

        // Visualize receives only the frame that survived host provenance routing.
        // It does not recalculate camera or representation policy.
        _frame = _visualizeAdapter.AdaptWithProvenance(routed.Frame).Frame;
        InvalidateVisual();
    }

    protected override void OnRender(DrawingContext drawingContext)
    {
        base.OnRender(drawingContext);
        var width = ActualWidth;
        var height = ActualHeight;
        if (width <= 0 || height <= 0)
            return;

        drawingContext.DrawRectangle(
            new SolidColorBrush(Color.FromRgb(3, 9, 19)),
            null,
            new Rect(0, 0, width, height));

        DrawReticle(drawingContext, width, height);
        if (_frame is null)
        {
            DrawLabel(drawingContext, "WAITING FOR NATIVE OBSERVER FRAME", 18, 18,
                Color.FromRgb(0, 234, 255), 12);
            return;
        }

        var viewProjection = _frame.View.View * _frame.View.Projection;
        var visible = 0;
        foreach (var command in _frame.Commands)
        {
            var world = new Vector4(
                command.WorldTransform.M41,
                command.WorldTransform.M42,
                command.WorldTransform.M43,
                1f);
            var clip = Vector4.Transform(world, viewProjection);
            if (!float.IsFinite(clip.W) || clip.W <= 0.001f)
                continue;

            var ndcX = clip.X / clip.W;
            var ndcY = clip.Y / clip.W;
            if (!float.IsFinite(ndcX) || !float.IsFinite(ndcY) ||
                ndcX is < -1f or > 1f || ndcY is < -1f or > 1f)
                continue;

            var x = (ndcX * 0.5f + 0.5f) * (float)width;
            var y = (0.5f - ndcY * 0.5f) * (float)height;
            var color = command.Representation switch
            {
                VisualizerRepresentation.Semantic => Color.FromRgb(92, 111, 130),
                VisualizerRepresentation.Aggregate => Color.FromRgb(0, 145, 210),
                VisualizerRepresentation.Distant => Color.FromRgb(0, 205, 230),
                VisualizerRepresentation.Near => Color.FromRgb(210, 72, 230),
                VisualizerRepresentation.Interactive => Color.FromRgb(255, 207, 86),
                _ => Colors.White
            };
            var radius = command.Representation == VisualizerRepresentation.Interactive ? 3.2 : 2.2;
            drawingContext.DrawEllipse(new SolidColorBrush(color), null, new Point(x, y), radius, radius);
            visible++;
        }

        DrawLabel(drawingContext,
            "ANYAPP // NATIVE FIRST-PERSON · RENDERER → VISUALIZE",
            18, 16, Color.FromRgb(0, 234, 255), 12);
        DrawLabel(drawingContext,
            "WASD / ARROWS MOVE   ·   RIGHT MOUSE DRAG LOOK   ·   RELEASE RIGHT BUTTON TO STOP LOOK",
            18, 38, Color.FromRgb(155, 184, 198), 10);
        DrawLabel(drawingContext,
            string.Create(CultureInfo.InvariantCulture,
                $"OBSERVER {_observer.Revision:D4}  |  SOURCE {SourceRevision:D4}  |  FRAME {_frameSequence:D4}  |  VISIBLE {visible:N0}/{_frame.Commands.Count:N0}"),
            18, height - 44, Color.FromRgb(0, 234, 255), 10);
        DrawLabel(drawingContext,
            string.Create(CultureInfo.InvariantCulture,
                $"POSITION {_observer.X,7:0.0}  {_observer.Y,6:0.0}  {_observer.Z,7:0.0}   YAW {_observer.YawDegrees,6:0.0}°   PITCH {_observer.PitchDegrees,6:0.0}°"),
            18, height - 24, Color.FromRgb(155, 184, 198), 10);
    }

    private static void DrawReticle(DrawingContext drawingContext, double width, double height)
    {
        var pen = new Pen(new SolidColorBrush(Color.FromArgb(190, 0, 234, 255)), 1);
        var centerX = width / 2;
        var centerY = height / 2;
        drawingContext.DrawLine(pen, new Point(centerX - 8, centerY), new Point(centerX - 3, centerY));
        drawingContext.DrawLine(pen, new Point(centerX + 3, centerY), new Point(centerX + 8, centerY));
        drawingContext.DrawLine(pen, new Point(centerX, centerY - 8), new Point(centerX, centerY - 3));
        drawingContext.DrawLine(pen, new Point(centerX, centerY + 3), new Point(centerX, centerY + 8));
    }

    private void DrawLabel(
        DrawingContext drawingContext,
        string value,
        double x,
        double y,
        Color color,
        double fontSize)
    {
        var formatted = new FormattedText(
            value,
            CultureInfo.InvariantCulture,
            FlowDirection.LeftToRight,
            new Typeface("Consolas"),
            fontSize,
            new SolidColorBrush(color),
            VisualTreeHelper.GetDpi(this).PixelsPerDip);
        drawingContext.DrawText(formatted, new Point(x, y));
    }

    public void Dispose()
    {
        if (_disposed)
            return;
        _disposed = true;
        _input.SnapshotChanged -= OnSnapshotChanged;
        _input.Dispose();
        SizeChanged -= OnSizeChanged;
        Loaded -= OnLoaded;
    }
}
