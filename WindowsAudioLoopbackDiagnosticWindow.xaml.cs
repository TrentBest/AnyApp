using System.ComponentModel;
using System.Threading;
using System.Windows;
using System.Windows.Threading;
using TheSingularityWorkshop.FSM_UserIO;
using TheSingularityWorkshop.FSM_UserIO.WindowsAudio;

namespace TheSingularityWorkshop.AnyApp;

/// <summary>
/// Explicit, opt-in native diagnostic for the FSM_UserIO Windows playback loopback adapter.
/// Buffer contents are discarded immediately; only counters and format metadata are retained.
/// </summary>
public partial class WindowsAudioLoopbackDiagnosticWindow : Window
{
    private readonly DispatcherTimer _telemetryTimer;
    private WindowsSystemAudioLoopbackCapture? _capture;
    private long _receivedBuffers;
    private long _receivedBytes;
    private string _format = "Not observed";
    private bool _closing;

    public WindowsAudioLoopbackDiagnosticWindow()
    {
        InitializeComponent();
        _telemetryTimer = new DispatcherTimer(DispatcherPriority.Background)
        {
            Interval = TimeSpan.FromMilliseconds(250)
        };
        _telemetryTimer.Tick += (_, _) => RefreshTelemetry();
        Loaded += (_, _) => RefreshEndpoints();
        Closed += (_, _) => _telemetryTimer.Stop();
    }

    private void RefreshEndpoints_Click(object sender, RoutedEventArgs e) => RefreshEndpoints();

    private void RefreshEndpoints()
    {
        if (_capture is not null)
        {
            AppendEvent("Stop capture before refreshing the endpoint list.");
            return;
        }

        try
        {
            var endpoints = WindowsSystemAudioLoopbackCapture.GetOutputEndpoints();
            EndpointPicker.ItemsSource = endpoints;
            EndpointPicker.SelectedItem = endpoints.FirstOrDefault(endpoint => endpoint.IsDefault)
                ?? endpoints.FirstOrDefault();
            StartButton.IsEnabled = endpoints.Count > 0;
            AppendEvent(endpoints.Count == 0
                ? "Windows reported no active playback endpoints."
                : $"Found {endpoints.Count} active playback endpoint(s).");
            StatusText.Text = endpoints.Count == 0 ? "Unavailable · no active endpoint" : "Ready · capture is off";
        }
        catch (Exception exception)
        {
            StartButton.IsEnabled = false;
            StatusText.Text = "Endpoint enumeration failed";
            AppendEvent($"Endpoint enumeration failed: {exception.GetType().Name}: {exception.Message}");
        }
    }

    private void StartCapture_Click(object sender, RoutedEventArgs e)
    {
        if (_capture is not null)
            return;

        if (EndpointPicker.SelectedItem is not WindowsAudioOutputEndpoint endpoint)
        {
            AppendEvent("Select an active playback endpoint before starting capture.");
            return;
        }

        var capture = new WindowsSystemAudioLoopbackCapture(endpoint.Id);
        capture.AudioDataAvailable += OnAudioDataAvailable;
        capture.StatusChanged += OnStatusChanged;
        capture.SubscriberFaulted += OnSubscriberFaulted;
        _capture = capture;

        try
        {
            var status = capture.Start();
            StatusText.Text = $"Observed · {status.State}";
            StartButton.IsEnabled = false;
            StopButton.IsEnabled = true;
            EndpointPicker.IsEnabled = false;
            _telemetryTimer.Start();
            AppendEvent($"User started system playback loopback on '{endpoint.FriendlyName}'.");
        }
        catch (Exception exception)
        {
            AppendEvent($"Capture start failed: {exception.GetType().Name}: {exception.Message}");
            ReleaseAfterFailedStart(capture);
        }
    }

    private void ReleaseAfterFailedStart(WindowsSystemAudioLoopbackCapture capture)
    {
        try
        {
            capture.Dispose();
            Detach(capture);
            _capture = null;
            StartButton.IsEnabled = EndpointPicker.Items.Count > 0;
            StopButton.IsEnabled = false;
            EndpointPicker.IsEnabled = true;
        }
        catch (Exception exception)
        {
            StatusText.Text = "Start failed · cleanup requires retry";
            StopButton.IsEnabled = true;
            AppendEvent($"Adapter cleanup is still pending: {exception.GetType().Name}: {exception.Message}");
        }
    }

    private void StopCapture_Click(object sender, RoutedEventArgs e)
    {
        try
        {
            StopCapture();
        }
        catch (Exception exception)
        {
            StatusText.Text = "Stop not confirmed · retry required";
            AppendEvent($"Capture stop failed: {exception.GetType().Name}: {exception.Message}");
        }
    }

    private void StopCapture()
    {
        var capture = _capture;
        if (capture is null)
            return;

        // Keep the adapter reference and controls alive if native stop times out.
        // The user can retry; closing the window is cancelled until teardown succeeds.
        capture.Stop();
        capture.Dispose();
        Detach(capture);
        _capture = null;
        _telemetryTimer.Stop();
        RefreshTelemetry();
        StatusText.Text = "Stopped · native resources released";
        StopButton.IsEnabled = false;
        StartButton.IsEnabled = EndpointPicker.Items.Count > 0;
        EndpointPicker.IsEnabled = true;
        AppendEvent("Capture stopped and adapter disposed.");
    }

    private void OnAudioDataAvailable(object? sender, AudioCaptureBufferEventArgs args)
    {
        Interlocked.Increment(ref _receivedBuffers);
        Interlocked.Add(ref _receivedBytes, args.Buffer.Length);
        Volatile.Write(ref _format,
            $"{args.SampleRate:N0} Hz · {args.Channels} ch · {args.BitsPerSample}-bit · {args.Encoding}");
        // The adapter owns the callback buffer. This host keeps only counters and
        // a format label; it does not copy, record, or persist the audio payload.
    }

    private void OnStatusChanged(object? sender, AudioCaptureSourceStatus status)
    {
        Dispatcher.BeginInvoke(new Action(() =>
        {
            StatusText.Text = $"Observed · {status.State}";
            AppendEvent($"Source state: {status.State}" +
                (string.IsNullOrWhiteSpace(status.ErrorCode) ? string.Empty : $" · {status.ErrorCode}") +
                (string.IsNullOrWhiteSpace(status.RecoveryGuidance) ? string.Empty : $" · {status.RecoveryGuidance}"));
            if (status.State is AudioCaptureSourceState.Failed or AudioCaptureSourceState.Unavailable)
            {
                StartButton.IsEnabled = false;
                StopButton.IsEnabled = _capture is not null;
            }\n        }));\n    }\n\n    private void OnSubscriberFaulted(object? sender, Exception exception)
    {
        Dispatcher.BeginInvoke(new Action(() =>
            AppendEvent($"Adapter reported subscriber fault: {exception.GetType().Name}: {exception.Message}")));
    }

    private void RefreshTelemetry()
    {
        BufferCountText.Text = Interlocked.Read(ref _receivedBuffers).ToString("N0");
        ByteCountText.Text = Interlocked.Read(ref _receivedBytes).ToString("N0");
        FormatText.Text = Volatile.Read(ref _format);
    }

    private void AppendEvent(string message)
    {
        EventLog.AppendText($"[{DateTimeOffset.Now:HH:mm:ss}] {message}{Environment.NewLine}");
        EventLog.ScrollToEnd();
    }

    private void Detach(WindowsSystemAudioLoopbackCapture capture)
    {
        capture.AudioDataAvailable -= OnAudioDataAvailable;
        capture.StatusChanged -= OnStatusChanged;
        capture.SubscriberFaulted -= OnSubscriberFaulted;
    }

    private void Close_Click(object sender, RoutedEventArgs e) => Close();

    protected override void OnClosing(CancelEventArgs e)
    {
        if (!_closing && _capture is not null)
        {
            try
            {
                StopCapture();
            }
            catch (Exception exception)
            {
                e.Cancel = true;
                AppendEvent($"Close cancelled because native stop is not confirmed: {exception.Message}");
                return;
            }
        }

        _closing = true;
        base.OnClosing(e);
    }
}