using System.Diagnostics;
using System.Text.Json;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using System.Windows.Threading;
using TheSingularityWorkshop.FSM_UserIO;

namespace TheSingularityWorkshop.AnyApp;

/// <summary>
/// Opt-in native WPF acquisition adapter for the shared first-person host controller.
/// It owns device event acquisition only; movement/look semantics remain in the host controller.
/// </summary>
public sealed class WpfFirstPersonInputAdapter : IDisposable
{
    private const string KeyboardSource = "anyapp.wpf.keyboard";
    private const string PointerSource = "anyapp.wpf.pointer";
    private readonly Window _window;
    private readonly FirstPersonHostController _controller;
    private readonly DispatcherTimer _movementTimer;
    private readonly Stopwatch _clock = Stopwatch.StartNew();
    private readonly HashSet<Key> _heldKeys = [];
    private long? _keyboardLease;
    private long? _pointerLease;
    private TimeSpan _lastTick;
    private Point _lastPointer;
    private DateTimeOffset _lastObservedAt = DateTimeOffset.UnixEpoch;
    private bool _disposed;

    public WpfFirstPersonInputAdapter(Window window, FirstPersonHostController controller)
    {
        _window = window ?? throw new ArgumentNullException(nameof(window));
        _controller = controller ?? throw new ArgumentNullException(nameof(controller));

        _movementTimer = new DispatcherTimer(DispatcherPriority.Input, _window.Dispatcher)
        {
            Interval = TimeSpan.FromMilliseconds(16)
        };
        _movementTimer.Tick += OnMovementTick;

        _window.PreviewKeyDown += OnKeyDown;
        _window.PreviewKeyUp += OnKeyUp;
        _window.PreviewMouseDown += OnMouseDown;
        _window.PreviewMouseUp += OnMouseUp;
        _window.PreviewMouseMove += OnMouseMove;
        _window.PreviewGotKeyboardFocus += OnPreviewGotKeyboardFocus;
        _window.Deactivated += OnDeactivated;
        _window.Activated += OnActivated;
        _window.Closed += OnClosed;
        _window.LostKeyboardFocus += OnLostKeyboardFocus;
        _window.LostMouseCapture += OnLostMouseCapture;
    }

    /// <summary>Raised after an accepted observer update; subscribers receive an immutable snapshot.</summary>
    public event Action<FirstPersonObserverSnapshot>? SnapshotChanged;

    private void OnKeyDown(object sender, KeyEventArgs args)
    {
        if (_disposed || args.Key is Key.Escape or Key.LeftAlt or Key.RightAlt ||
            IsTextEntryTarget(Keyboard.FocusedElement))
            return;

        var key = args.Key == Key.System ? args.SystemKey : args.Key;
        if (!IsMovementKey(key))
            return;

        EnsureKeyboardLease();
        _heldKeys.Add(key);
        _lastTick = _clock.Elapsed;
        _movementTimer.Start();
        args.Handled = true;
    }

    private void OnKeyUp(object sender, KeyEventArgs args)
    {
        var key = args.Key == Key.System ? args.SystemKey : args.Key;
        if (!IsMovementKey(key))
            return;

        var wasHeld = _heldKeys.Remove(key);
        if (wasHeld && _heldKeys.Count == 0)
        {
            _movementTimer.Stop();
            ReleaseKeyboardLease();
        }
        args.Handled = wasHeld;
    }

    private void OnMouseDown(object sender, MouseButtonEventArgs args)
    {
        if (_disposed || args.ChangedButton != MouseButton.Right ||
            IsTextEntryTarget(Keyboard.FocusedElement))
            return;

        EnsurePointerLease();
        _lastPointer = args.GetPosition(_window);
        if (!Mouse.Capture(_window, CaptureMode.Element))
        {
            ReleasePointerLease();
            return;
        }
        args.Handled = true;
    }

    private void OnMouseMove(object sender, MouseEventArgs args)
    {
        if (_disposed || _pointerLease is null || Mouse.Captured != _window ||
            args.RightButton != MouseButtonState.Pressed)
            return;

        var current = args.GetPosition(_window);
        var delta = new FirstPersonNavigationDelta(0d, 0d,
            (current.X - _lastPointer.X) * 0.2d,
            (current.Y - _lastPointer.Y) * 0.2d);
        _lastPointer = current;
        Apply(PointerSource, _pointerLease.Value,
            FirstPersonHostController.LookIntent, delta, 0d);
    }

    private void OnMouseUp(object sender, MouseButtonEventArgs args)
    {
        if (args.ChangedButton != MouseButton.Right)
            return;

        if (Mouse.Captured == _window)
            Mouse.Capture(null);
        ReleasePointerLease();
        args.Handled = true;
    }

    private void OnLostMouseCapture(object sender, MouseEventArgs args)
    {
        if (_pointerLease is not null && Mouse.Captured != _window)
            ReleasePointerLease();
    }

    private void OnMovementTick(object? sender, EventArgs args)
    {
        if (_disposed || _keyboardLease is null || _heldKeys.Count == 0)
            return;

        var now = _clock.Elapsed;
        var elapsed = Math.Clamp((now - _lastTick).TotalSeconds, 0d, 0.1d);
        _lastTick = now;
        var forward = (_heldKeys.Contains(Key.W) || _heldKeys.Contains(Key.Up) ? 1d : 0d)
            - (_heldKeys.Contains(Key.S) || _heldKeys.Contains(Key.Down) ? 1d : 0d);
        var strafe = (_heldKeys.Contains(Key.D) || _heldKeys.Contains(Key.Right) ? 1d : 0d)
            - (_heldKeys.Contains(Key.A) || _heldKeys.Contains(Key.Left) ? 1d : 0d);
        if (forward == 0d && strafe == 0d)
            return;

        Apply(KeyboardSource, _keyboardLease.Value, FirstPersonHostController.MoveIntent,
            new FirstPersonNavigationDelta(forward, strafe, 0d, 0d), elapsed);
    }

    private void Apply(string source, long lease, string intent, FirstPersonNavigationDelta delta, double elapsed)
    {
        var observedAt = DateTimeOffset.UtcNow;
        if (observedAt < _lastObservedAt)
            observedAt = _lastObservedAt;
        _lastObservedAt = observedAt;

        var payload = JsonSerializer.SerializeToUtf8Bytes(delta);
        var interaction = new SemanticInteraction(
            new SemanticIntent(intent),
            new InteractionContext(Guid.NewGuid(), ParticipantId: "anyapp.native-player"),
            new SemanticObservation("anyapp.wpf.input", observedAt, source, elapsed),
            new SemanticExpression("anyapp.first-person.navigation", observedAt, source),
            new SemanticPayload("application/json", FirstPersonHostController.NavigationPayloadSchema, payload));

        if (_controller.TryApply(source, lease, interaction, elapsed, observedAt, out var snapshot))
            SnapshotChanged?.Invoke(snapshot);
    }

    private void EnsureKeyboardLease() =>
        _keyboardLease ??= _controller.AcquireSource(KeyboardSource);

    private void EnsurePointerLease() =>
        _pointerLease ??= _controller.AcquireSource(PointerSource);

    private void ReleaseKeyboardLease()
    {
        if (_keyboardLease is { } lease)
            _controller.ReleaseSource(KeyboardSource, lease);
        _keyboardLease = null;
    }

    private void ReleasePointerLease()
    {
        if (_pointerLease is { } lease)
            _controller.ReleaseSource(PointerSource, lease);
        _pointerLease = null;
    }

    private void OnDeactivated(object? sender, EventArgs args) => SuspendInput();

    private void OnLostKeyboardFocus(object sender, KeyboardFocusChangedEventArgs args)
    {
        if (args.NewFocus is null)
            SuspendInput();
    }

    private void OnPreviewGotKeyboardFocus(object sender, KeyboardFocusChangedEventArgs args)
    {
        if (IsTextEntryTarget(args.NewFocus))
            SuspendInput();
        else if (!_disposed)
            _controller.RegainFocus();
    }

    private void OnActivated(object? sender, EventArgs args)
    {
        if (!_disposed)
            _controller.RegainFocus();
    }

    private void OnClosed(object? sender, EventArgs args) => Dispose();

    private void SuspendInput()
    {
        _movementTimer.Stop();
        _heldKeys.Clear();
        if (Mouse.Captured == _window)
            Mouse.Capture(null);
        _keyboardLease = null;
        _pointerLease = null;
        _controller.LoseFocus();
    }

    private static bool IsTextEntryTarget(IInputElement? target) =>
        target is TextBoxBase or PasswordBox or ComboBox { IsEditable: true };

    private static bool IsMovementKey(Key key) =>
        key is Key.W or Key.A or Key.S or Key.D or Key.Up or Key.Down or Key.Left or Key.Right;

    public void Dispose()
    {
        if (_disposed)
            return;
        _disposed = true;
        SuspendInput();
        _movementTimer.Tick -= OnMovementTick;
        _window.PreviewKeyDown -= OnKeyDown;
        _window.PreviewKeyUp -= OnKeyUp;
        _window.PreviewMouseDown -= OnMouseDown;
        _window.PreviewMouseUp -= OnMouseUp;
        _window.PreviewMouseMove -= OnMouseMove;
        _window.PreviewGotKeyboardFocus -= OnPreviewGotKeyboardFocus;
        _window.Deactivated -= OnDeactivated;
        _window.Activated -= OnActivated;
        _window.Closed -= OnClosed;
        _window.LostKeyboardFocus -= OnLostKeyboardFocus;
        _window.LostMouseCapture -= OnLostMouseCapture;
    }
}
