#if WORKSHOP_USE_REPOSITORY_SOURCES
using System.IO;
using System.ComponentModel;
using TheSingularityWorkshop.AnyApp;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Threading;
using System.Runtime.InteropServices;
using Microsoft.Win32;
using TheSingularityWorkshop.Physics.Acoustics;
using SingularitySFX.Core.Acoustics;
using TheSingularityWorkshop.FSM_UserIO;
using TheSingularityWorkshop.FSM_UserIO.WindowsAudio;

namespace TheSingularityWorkshop.AnyApp.Recording;

/// <summary>
/// Explicit, local-only entry point for the first native recording vertical slice.
/// Each source has its own affirmative consent checkbox and native adapter.
/// </summary>
public partial class RecordingSessionWindow : Window
{
    private readonly DispatcherTimer _telemetryTimer;
    private readonly WindowsAudioOutput _playbackOutput = new();
    private WindowsAudioOutputSession? _playbackSession;
    private RecordingCaptureSession? _session;
    private RecordingAudioConversionResult? _microphoneConversion;
    private RecordingAudioConversionResult? _systemAudioConversion;
    private bool _closing;

    public RecordingSessionWindow()
    {
        InitializeComponent();
        _telemetryTimer = new DispatcherTimer(DispatcherPriority.Background)
        {
            Interval = TimeSpan.FromMilliseconds(250)
        };
        _telemetryTimer.Tick += (_, _) => RefreshTelemetry();
        Loaded += (_, _) => RefreshDevices();
        Closed += (_, _) =>
        {
            _telemetryTimer.Stop();
            StopTakePlayback();
            _playbackOutput.Dispose();
        };
    }

    private void RefreshDevices_Click(object sender, RoutedEventArgs e) => RefreshDevices();

    private void MicrophoneSelectionChanged(object sender, SelectionChangedEventArgs e)
    {
        if (MicrophoneConsentCheck.IsChecked == true)
            MicrophoneConsentCheck.IsChecked = false;
        ConsentChanged(sender, e);
    }

    private void SystemAudioSelectionChanged(object sender, SelectionChangedEventArgs e)
    {
        if (SystemAudioConsentCheck.IsChecked == true)
            SystemAudioConsentCheck.IsChecked = false;
        ConsentChanged(sender, e);
    }

    private void RefreshDevices()
    {
        if (_session is not null)
        {
            StatusText.Text = "Stop or discard the current session before refreshing devices.";
            return;
        }

        try
        {
            var microphones = WindowsMicrophoneCapture.GetInputEndpoints();
            MicrophonePicker.ItemsSource = microphones;
            MicrophonePicker.SelectedItem = microphones.FirstOrDefault(item => item.IsDefaultMultimedia)
                ?? microphones.FirstOrDefault();
            MicrophoneConsentCheck.IsEnabled = microphones.Count > 0;
            if (microphones.Count == 0)
                MicrophoneConsentCheck.IsChecked = false;
        }
        catch (Exception exception)
        {
            MicrophonePicker.ItemsSource = Array.Empty<WindowsAudioInputEndpoint>();
            MicrophoneConsentCheck.IsEnabled = false;
            MicrophoneConsentCheck.IsChecked = false;
            StatusText.Text = $"Microphone enumeration unavailable · {exception.GetType().Name}";
        }

        try
        {
            var outputs = _playbackOutput.EnumerateEndpoints();
            OutputPicker.ItemsSource = outputs;
            OutputPicker.SelectedItem = outputs.FirstOrDefault(item => item.IsDefault)
                ?? outputs.FirstOrDefault();
            SystemAudioConsentCheck.IsEnabled = outputs.Count > 0;
            if (outputs.Count == 0)
                SystemAudioConsentCheck.IsChecked = false;
        }
        catch (Exception exception)
        {
            OutputPicker.ItemsSource = Array.Empty<WindowsAudioOutputEndpoint>();
            SystemAudioConsentCheck.IsEnabled = false;
            SystemAudioConsentCheck.IsChecked = false;
            StatusText.Text = $"System playback enumeration unavailable · {exception.GetType().Name}";
        }

        StatusText.Text = "Idle · device inventory refreshed; capture remains off";
        ConsentChanged(this, new RoutedEventArgs());
    }

    private void ConsentChanged(object sender, RoutedEventArgs e)
    {
        var microphoneSelected = MicrophoneConsentCheck.IsChecked == true &&
                                 MicrophonePicker.SelectedItem is WindowsAudioInputEndpoint;
        var systemAudioSelected = SystemAudioConsentCheck.IsChecked == true &&
                                  OutputPicker.SelectedItem is WindowsAudioOutputEndpoint;
        StartButton.IsEnabled = _session is null && (microphoneSelected || systemAudioSelected);
    }

    private void StartCapture_Click(object sender, RoutedEventArgs e)
    {
        if (_session is not null)
            return;

        var sources = new List<IRecordingCaptureSource>();

        if (MicrophoneConsentCheck.IsChecked == true &&
            MicrophonePicker.SelectedItem is WindowsAudioInputEndpoint microphone)
        {
            sources.Add(new WindowsMicrophoneRecordingSource(microphone.Id));
        }

        if (SystemAudioConsentCheck.IsChecked == true &&
            OutputPicker.SelectedItem is WindowsAudioOutputEndpoint output)
        {
            sources.Add(new WindowsSystemAudioRecordingSource(output.Id));
        }

        if (sources.Count == 0)
        {
            StatusText.Text = "No capture source is authorized.";
            return;
        }

        try
        {
            var manifest = CreateManifest(sources);
            var consent = RecordingCaptureConsent.FromExplicitUserAction(
                Guid.NewGuid(),
                DateTimeOffset.UtcNow,
                [.. sources.Select(source => new RecordingCaptureSourceIdentity(source.Kind, source.EndpointId))]);
            var session = new RecordingCaptureSession(manifest, sources);
            _session = session;
            session.Start(consent);

            SessionIdText.Text = $"Manifest: {manifest.Id} · v{manifest.Version} · {manifest.Venue.Id} v{manifest.Venue.Version}";
            StatusText.Text = "CAPTURING · sources are separate · local memory only";
            MicrophonePicker.IsEnabled = false;
            OutputPicker.IsEnabled = false;
            MicrophoneConsentCheck.IsEnabled = false;
            SystemAudioConsentCheck.IsEnabled = false;
            RefreshButton.IsEnabled = false;
            StartButton.IsEnabled = false;
            StopButton.IsEnabled = true;
            DiscardButton.IsEnabled = true;
            ConvertMicrophoneButton.IsEnabled = false;
            ConvertSystemAudioButton.IsEnabled = false;
            _microphoneConversion = null;
            _systemAudioConversion = null;
            RenderSaveMicrophoneButton.IsEnabled = false;
            RenderSaveSystemAudioButton.IsEnabled = false;
            RefreshConversionSummary();
            _telemetryTimer.Start();
            RefreshTelemetry();
        }
        catch (Exception exception)
        {
            StatusText.Text = $"Capture start failed · {exception.GetType().Name}: {exception.Message}";
            if (_session is not null)
            {
                try { _session.Dispose(); }
                catch (Exception cleanup) { StatusText.Text += $" · cleanup pending: {cleanup.Message}"; }
                if (_session.State == RecordingCaptureSessionState.Disposed)
                    _session = null;
                else
                {
                    StopButton.IsEnabled = _session.State == RecordingCaptureSessionState.StopFailed;
                    DiscardButton.IsEnabled = true;
                    StartButton.IsEnabled = false;
                }
            }
            else
            {
                foreach (var source in sources)
                {
                    try { source.Dispose(); }
                    catch { /* Preserve the original start failure in the UI. */ }
                }
            }
        }
    }

    private static RecordingSessionManifest CreateManifest(IReadOnlyCollection<IRecordingCaptureSource> sources)
    {
        var provenance = new AcousticDataProvenance(
            "AnyApp local session manifest", "1", "MIT",
            "Host-generated session identity and illustrative receiver placement.",
            permitsRedistribution: true, permitsDerivativeWorks: true);
        var frame = new AcousticCoordinateFrame("anyapp-local-studio-v1", "metre", "+Y", "right");
        var venue = new AcousticVenueProfile(
            "anyapp-local-studio", 1, "AnyApp Local Studio",
            AcousticFidelity.Illustrative, frame, provenance);
        var receiver = new AcousticMicrophone(
            "local-receiver-1", "Uncalibrated virtual receiver", "omnidirectional",
            new AcousticPosition(0d, 1.5d, 0d), new AcousticPosition(0d, 0d, -1d), 0);
        var rig = new AcousticMicrophoneRig("anyapp-local-rig-v1", [receiver]);
        var revisions = sources.ToDictionary(
            source => $"capture.{source.Kind}",
            source => source.EndpointId);
        return new RecordingSessionManifest(
            $"take-{DateTimeOffset.UtcNow:yyyyMMdd-HHmmss}-{Guid.NewGuid():N}",
            1, "local-score-unassigned", "local-performance-unassigned",
            revisions, venue, rig, 48_000,
            "native-source-streams-preserved-separately", deterministicSeed: 0);
    }

    private void StopCapture_Click(object sender, RoutedEventArgs e)
    {
        if (_session is null)
            return;

        try
        {
            _session.Stop();
            _telemetryTimer.Stop();
            StatusText.Text = "STOPPED · native sources confirmed stopped · buffers remain in memory";
            StopButton.IsEnabled = false;
            StartButton.IsEnabled = false;
            DiscardButton.IsEnabled = true;
            ConvertMicrophoneButton.IsEnabled = _session.GetBufferCount(AudioCaptureSourceKind.Microphone) > 0;
            ConvertSystemAudioButton.IsEnabled = _session.GetBufferCount(AudioCaptureSourceKind.SystemAudio) > 0;
            RefreshTelemetry();
        }
        catch (Exception exception)
        {
            StatusText.Text = $"STOP NOT CONFIRMED · retry required · {exception.GetType().Name}: {exception.Message}";
            StopButton.IsEnabled = true;
        }
    }

    private void DiscardSession_Click(object sender, RoutedEventArgs e)
    {
        if (_session is null)
            return;

        try
        {
            _session.Dispose();
            _session = null;
            _telemetryTimer.Stop();
            SessionIdText.Text = "No session created";
            MicrophoneCountText.Text = "0";
            SystemAudioCountText.Text = "0";
            MicrophoneFormatText.Text = "Native format: not observed";
            SystemAudioFormatText.Text = "Native format: not observed";
            _microphoneConversion = null;
            _systemAudioConversion = null;
            RenderSaveMicrophoneButton.IsEnabled = false;
            RenderSaveSystemAudioButton.IsEnabled = false;
            RefreshConversionSummary();
            ConvertMicrophoneButton.IsEnabled = false;
            ConvertSystemAudioButton.IsEnabled = false;
            StatusText.Text = "Session discarded from memory; no files were written.";
            MicrophonePicker.IsEnabled = true;
            OutputPicker.IsEnabled = true;
            MicrophoneConsentCheck.IsEnabled = MicrophonePicker.Items.Count > 0;
            SystemAudioConsentCheck.IsEnabled = OutputPicker.Items.Count > 0;
            MicrophoneConsentCheck.IsChecked = false;
            SystemAudioConsentCheck.IsChecked = false;
            RefreshButton.IsEnabled = true;
            DiscardButton.IsEnabled = false;
            StopButton.IsEnabled = false;
            StartButton.IsEnabled = false;
        }
        catch (Exception exception)
        {
            StatusText.Text = $"Discard blocked because native cleanup is not confirmed · {exception.Message}";
        }
    }

    private void ConvertMicrophone_Click(object sender, RoutedEventArgs e) =>
        ConvertSource(AudioCaptureSourceKind.Microphone);

    private void ConvertSystemAudio_Click(object sender, RoutedEventArgs e) =>
        ConvertSource(AudioCaptureSourceKind.SystemAudio);

    private void ConvertSource(AudioCaptureSourceKind source)
    {
        if (_session is null || _session.State != RecordingCaptureSessionState.Stopped)
        {
            ConvertedSignalText.Text = "Stop the native sources before conversion.";
            return;
        }

        if (!int.TryParse(ChannelIndexBox.Text, out var channelIndex) || channelIndex < 0)
        {
            ConvertedSignalText.Text = "Conversion rejected · channel index must be a non-negative integer.";
            return;
        }

        if (ResamplingPicker.SelectedItem is not ComboBoxItem selected ||
            !Enum.TryParse<RecordingResamplingMode>(selected.Tag?.ToString(), out var resamplingMode))
        {
            ConvertedSignalText.Text = "Conversion rejected · select an explicit sample-rate policy.";
            return;
        }

        try
        {
            var policy = new RecordingAudioConversionPolicy(
                _session.Manifest.SampleRateHz, channelIndex, resamplingMode);
            var result = RecordingNativeAudioConverter.Convert(
                _session.Manifest.Id, source, _session.GetBuffers(source), policy);

            if (source == AudioCaptureSourceKind.Microphone)
            {
                _microphoneConversion = result;
                RenderSaveMicrophoneButton.IsEnabled = true;
            }
            else
            {
                _systemAudioConversion = result;
                RenderSaveSystemAudioButton.IsEnabled = true;
            }

            RefreshConversionSummary();
            StatusText.Text = $"{source} mono signal prepared in memory.";
        }
        catch (Exception exception)
        {
            ConvertedSignalText.Text = $"CONVERSION REJECTED · {exception.GetType().Name}: {exception.Message}";
        }
    }

    private void RenderSaveMicrophone_Click(object sender, RoutedEventArgs e) =>
        RenderAndSave(AudioCaptureSourceKind.Microphone);

    private void RenderSaveSystemAudio_Click(object sender, RoutedEventArgs e) =>
        RenderAndSave(AudioCaptureSourceKind.SystemAudio);

    private void RenderAndSave(AudioCaptureSourceKind source)
    {
        if (_session is null || _session.State != RecordingCaptureSessionState.Stopped)
        {
            StatusText.Text = "Stop the capture session before rendering a take.";
            return;
        }

        var conversion = source == AudioCaptureSourceKind.Microphone
            ? _microphoneConversion
            : _systemAudioConversion;
        if (conversion is null)
        {
            StatusText.Text = $"Prepare the {source} mono signal before rendering.";
            return;
        }

        var dialog = new SaveFileDialog
        {
            Title = $"Save {source} rendered take",
            FileName = $"{_session.Manifest.Id}-{source}.take",
            DefaultExt = ".take",
            AddExtension = true,
            OverwritePrompt = false,
            Filter = "AnyApp rendered take (*.take)|*.take"
        };
        if (dialog.ShowDialog(this) != true)
            return;

        try
        {
            var request = CreateIllustrativePropagationRequest(_session.Manifest, source);
            var evidence = RecordingPhysicsPropagationAdapter.Calculate(
                request, new IllustrativeRoomResolver(_session.Manifest.Venue));
            var take = RecordingTakeRenderer.Render(
                _session.Manifest, request, conversion, evidence);
            var receipt = RecordingTakePackageStore.Write(dialog.FileName, take);
            StatusText.Text = $"TAKE SAVED · {receipt.Source} · {receipt.LengthBytes:N0} bytes · SHA-256 {receipt.Sha256}";
            ConvertedSignalText.Text = DescribeConversion(conversion) + Environment.NewLine +
                $"Rendered {take.RenderedAudio.ChannelCount} channels · {take.RenderedAudio.FrameCount:N0} frames · evidence {take.PropagationEvidenceSha256} · package verified at {receipt.Path}";
        }
        catch (Exception exception)
        {
            StatusText.Text = $"RENDER / SAVE FAILED · {exception.GetType().Name}: {exception.Message}";
        }
    }

    private void VerifyTake_Click(object sender, RoutedEventArgs e)
    {
        var dialog = new OpenFileDialog
        {
            Title = "Verify an AnyApp rendered take",
            DefaultExt = ".take",
            CheckFileExists = true,
            Multiselect = false,
            Filter = "AnyApp rendered take (*.take)|*.take|All files (*.*)|*.*"
        };
        if (dialog.ShowDialog(this) != true)
            return;

        try
        {
            var receipt = RecordingTakePackageStore.Verify(dialog.FileName);
            StatusText.Text = $"TAKE VERIFIED · {receipt.Source} · {receipt.LengthBytes:N0} bytes · SHA-256 {receipt.Sha256}";
            ConvertedSignalText.Text =
                $"Verified package · session {receipt.SessionManifestId} · endpoint {receipt.EndpointId} · " +
                $"{receipt.SourceFrameCount:N0} source frames @ {receipt.SampleRateHz:N0} Hz · " +
                $"{receipt.RenderedFrameCount:N0} rendered frames · {receipt.ChannelCount} channels · " +
                $"native {receipt.NativeSampleRateHz:N0} Hz / {receipt.NativeChannelCount} ch / " +
                $"{receipt.NativeBitsPerSample}-bit {receipt.NativeEncoding} · selected channel " +
                $"{receipt.SelectedChannelIndex} · {receipt.ResamplingPolicy}. Integrity verified; audio is not reconstructed or played.";
        }
        catch (Exception exception)
        {
            StatusText.Text = $"TAKE VERIFICATION FAILED · {exception.GetType().Name}: {exception.Message}";
        }
    }

    private void PlayTake_Click(object sender, RoutedEventArgs e)
    {
        var dialog = new OpenFileDialog
        {
            Title = "Play one verified receiver channel",
            DefaultExt = ".take",
            CheckFileExists = true,
            Multiselect = false,
            Filter = "AnyApp rendered take (*.take)|*.take|All files (*.*)|*.*"
        };
        if (dialog.ShowDialog(this) != true)
            return;

        if (!int.TryParse(RenderedChannelIndexBox.Text, out var channelIndex) || channelIndex < 0)
        {
            StatusText.Text = "PLAYBACK REJECTED · receiver channel index must be a non-negative integer.";
            return;
        }

        if (OutputPicker.SelectedItem is not WindowsAudioOutputEndpoint endpoint)
        {
            StatusText.Text = "PLAYBACK REJECTED · select an active Windows output endpoint first.";
            return;
        }

        if (_playbackSession is not null)
        {
            StopTakePlayback();
            StatusText.Text = "PLAYBACK STOPPING · wait for endpoint confirmation before starting another take.";
            return;
        }

        try
        {
            var package = RecordingTakePackageStore.Read(dialog.FileName);
            var channel = package.Channels.SingleOrDefault(candidate => candidate.ChannelIndex == channelIndex);
            if (channel is null)
            {
                StatusText.Text = $"PLAYBACK REJECTED · package has no receiver channel {channelIndex}.";
                return;
            }

            // Read() verifies the complete package before any samples reach the device boundary.
            // The native adapter receives the exact float32 samples; no WAV conversion,
            // clipping, resampling, downmixing, or implicit default-device routing occurs.
            var format = new WindowsAudioOutputFormat(
                channel.Signal.SampleRateHz, 1, 32, WindowsAudioSampleEncoding.IeeeFloat);
            var buffer = new WindowsAudioOutputBuffer(
                format, MemoryMarshal.AsBytes(channel.Signal.Samples.Span));
            var session = _playbackOutput.CreateSession(endpoint.Id, buffer);
            _playbackSession = session;
            session.Start();
            StopTakePlaybackButton.IsEnabled = true;
            StatusText.Text = $"PLAYING · {channel.MicrophoneId} / channel {channel.ChannelIndex} · " +
                $"{channel.Signal.FrameCount:N0} frames @ {channel.Signal.SampleRateHz:N0} Hz · " +
                $"endpoint {endpoint.FriendlyName}. Verified archival .take remains unchanged.";
            _ = ObservePlaybackAsync(session, endpoint.FriendlyName, channel.MicrophoneId, channel.ChannelIndex);
        }
        catch (Exception exception)
        {
            _playbackSession = null;
            StopTakePlaybackButton.IsEnabled = false;
            StatusText.Text = $"PLAYBACK FAILED · {exception.GetType().Name}: {exception.Message}";
        }
    }

    private async Task ObservePlaybackAsync(
        WindowsAudioOutputSession session, string endpointName, string microphoneId, int channelIndex)
    {
        WindowsAudioPlaybackResult result;
        try
        {
            result = await session.Completion.ConfigureAwait(false);
        }
        catch (Exception exception)
        {
            result = WindowsAudioPlaybackResult.Failed(exception);
        }

        try
        {
            await session.DisposeAsync().ConfigureAwait(false);
        }
        catch (Exception exception)
        {
            result = WindowsAudioPlaybackResult.Failed(exception);
        }

        await Dispatcher.InvokeAsync(() =>
        {
            if (ReferenceEquals(_playbackSession, session))
            {
                _playbackSession = null;
                StopTakePlaybackButton.IsEnabled = false;
                StatusText.Text = result.Status switch
                {
                    WindowsAudioPlaybackStatus.Completed =>
                        $"PLAYBACK COMPLETE · {microphoneId} / channel {channelIndex} · {endpointName}.",
                    WindowsAudioPlaybackStatus.Stopped =>
                        $"PLAYBACK STOPPED · {microphoneId} / channel {channelIndex} · {endpointName}.",
                    WindowsAudioPlaybackStatus.Cancelled =>
                        $"PLAYBACK CANCELLED · {microphoneId} / channel {channelIndex} · {endpointName}.",
                    _ => $"PLAYBACK FAILED · {result.Exception?.GetType().Name}: {result.Exception?.Message}"
                };
            }
        });
    }

    private void StopTakePlayback_Click(object sender, RoutedEventArgs e) => StopTakePlayback();

    private void StopTakePlayback()
    {
        var session = _playbackSession;
        if (session is null)
        {
            StopTakePlaybackButton.IsEnabled = false;
            return;
        }

        session.Stop();
        StatusText.Text = "STOP REQUESTED · waiting for the selected Windows endpoint to confirm playback stopped.";
    }

    private void ExportTake_Click(object sender, RoutedEventArgs e)
    {
        if (!int.TryParse(RenderedChannelIndexBox.Text, out var channelIndex) || channelIndex < 0)
        {
            StatusText.Text = "EXPORT REJECTED · receiver channel index must be a non-negative integer.";
            return;
        }

        var packageDialog = new OpenFileDialog
        {
            Title = "Select a verified AnyApp take to export",
            DefaultExt = ".take",
            CheckFileExists = true,
            Multiselect = false,
            Filter = "AnyApp rendered take (*.take)|*.take|All files (*.*)|*.*"
        };
        if (packageDialog.ShowDialog(this) != true)
            return;

        try
        {
            var package = RecordingTakePackageStore.Read(packageDialog.FileName);
            var channel = package.Channels.SingleOrDefault(candidate => candidate.ChannelIndex == channelIndex);
            if (channel is null)
            {
                StatusText.Text = $"EXPORT REJECTED · package has no receiver channel {channelIndex}.";
                return;
            }

            var saveDialog = new SaveFileDialog
            {
                Title = "Export selected verified receiver channel",
                DefaultExt = ".wav",
                AddExtension = true,
                OverwritePrompt = false,
                FileName = $"AnyApp-channel-{channel.ChannelIndex}.wav",
                Filter = "PCM WAV audio (*.wav)|*.wav"
            };
            if (saveDialog.ShowDialog(this) != true)
                return;
            if (File.Exists(saveDialog.FileName))
            {
                StatusText.Text = "EXPORT REJECTED · destination already exists; choose a new filename. Existing files are never overwritten.";
                return;
            }

            var wave = RecordingTakeWaveFileWriter.WriteMonoPcm16(saveDialog.FileName, channel.Signal);
            StatusText.Text = $"EXPORTED · {channel.MicrophoneId} / channel {channel.ChannelIndex} · " +
                $"{wave.FrameCount:N0} frames @ {wave.SampleRateHz:N0} Hz · " +
                $"{wave.ClippedSampleCount:N0} clipped samples · {wave.LengthBytes:N0} bytes. " +
                "The verified .take archive is unchanged. This file is a local export, not an upload or publication.";
        }
        catch (Exception exception)
        {
            StatusText.Text = $"EXPORT FAILED · {exception.GetType().Name}: {exception.Message}";
        }
    }

    private static AcousticPropagationRequest CreateIllustrativePropagationRequest(
        RecordingSessionManifest manifest, AudioCaptureSourceKind source) =>
        new(
            $"capture.{source}", new AcousticPosition(2d, 1.5d, 2d),
            84d, 1d, manifest.Venue, manifest.MicrophoneRig);

    private sealed class IllustrativeRoomResolver(AcousticVenueProfile venue) : IAcousticRoomResolver
    {
        private readonly AcousticRoomBinding _binding = CreateBinding(venue);

        public AcousticRoomBinding? Resolve(string venueId, int venueVersion) =>
            string.Equals(venue.Id, venueId, StringComparison.Ordinal) && venue.Version == venueVersion
                ? _binding
                : null;

        private static AcousticRoomBinding CreateBinding(AcousticVenueProfile venue)
        {
            var frame = venue.CoordinateFrame;
            var room = new AcousticRoomBox(
                "anyapp-illustrative-room",
                new AcousticPosition3(0d, 0d, 0d),
                new AcousticPosition3(12d, 4d, 10d),
                xMinReflectionCoefficient: 0.15d, xMaxReflectionCoefficient: 0.15d,
                yMinReflectionCoefficient: 0.10d, yMaxReflectionCoefficient: 0.10d,
                zMinReflectionCoefficient: 0.12d, zMaxReflectionCoefficient: 0.12d);
            return new AcousticRoomBinding(
                venue.Id, venue.Version, frame.Id, "anyapp-illustrative-geometry-r1",
                frame.LengthUnit, frame.UpAxis, frame.Handedness, room);
        }
    }

    private void RefreshConversionSummary()
    {
        var summaries = new List<string>();
        if (_microphoneConversion is not null)
            summaries.Add(DescribeConversion(_microphoneConversion));
        if (_systemAudioConversion is not null)
            summaries.Add(DescribeConversion(_systemAudioConversion));
        ConvertedSignalText.Text = summaries.Count == 0
            ? "No converted signal prepared. Conversion remains in memory; no render or file write occurs."
            : string.Join(Environment.NewLine, summaries);
    }

    private static string DescribeConversion(RecordingAudioConversionResult result) =>
        $"{result.Source} · endpoint {result.EndpointId} · {result.Signal.FrameCount:N0} mono frames @ {result.Signal.SampleRateHz:N0} Hz · native {result.NativeSampleRateHz:N0} Hz / {result.NativeChannelCount} ch / {result.NativeBitsPerSample}-bit {result.NativeEncoding} · selected channel {result.Policy.SelectedChannelIndex} · {result.Policy.ResamplingPolicy} · manifest {result.SessionManifestId}. Memory only; no render or file write.";

    private void RefreshTelemetry()
    {
        if (_session is null)
            return;

        RefreshSource(AudioCaptureSourceKind.Microphone, MicrophoneCountText, MicrophoneFormatText);
        RefreshSource(AudioCaptureSourceKind.SystemAudio, SystemAudioCountText, SystemAudioFormatText);

        if (_session.Failure is not null && _session.State == RecordingCaptureSessionState.Capturing)
        {
            var failure = _session.Failure.Message;
            StopCapture_Click(this, new RoutedEventArgs());
            StatusText.Text = _session.State == RecordingCaptureSessionState.Stopped
                ? $"AUTO-STOPPED · capture retention/format guard · {failure}"
                : $"CAPTURE GUARD TRIGGERED · STOP NOT CONFIRMED · {failure}";
        }
    }

    private void RefreshSource(AudioCaptureSourceKind kind, System.Windows.Controls.TextBlock count, System.Windows.Controls.TextBlock format)
    {
        var buffers = _session!.GetBuffers(kind);
        count.Text = buffers.Count.ToString("N0");
        var latest = buffers.LastOrDefault();
        format.Text = latest is null
            ? "Native format: awaiting first buffer"
            : $"Native: {latest.SampleRateHz:N0} Hz · {latest.ChannelCount} ch · {latest.BitsPerSample}-bit · {latest.Encoding}";
    }

    private void Close_Click(object sender, RoutedEventArgs e) => Close();

    protected override void OnClosing(CancelEventArgs e)
    {
        if (!_closing && _session is not null)
        {
            try
            {
                if (_session.State is RecordingCaptureSessionState.Capturing or RecordingCaptureSessionState.StopFailed)
                    _session.Stop();
                _session.Dispose();
                _session = null;
            }
            catch (Exception exception)
            {
                e.Cancel = true;
                StatusText.Text = $"Close cancelled · native capture cleanup is not confirmed: {exception.Message}";
                return;
            }
        }

        _closing = true;
        base.OnClosing(e);
    }
}
#endif
