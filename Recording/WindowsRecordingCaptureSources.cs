#if WORKSHOP_USE_REPOSITORY_SOURCES
using TheSingularityWorkshop.FSM_UserIO;
using TheSingularityWorkshop.FSM_UserIO.WindowsAudio;

namespace TheSingularityWorkshop.AnyApp;

internal sealed class WindowsMicrophoneRecordingSource : IRecordingCaptureSource
{
    private readonly WindowsMicrophoneCapture _capture;

    public WindowsMicrophoneRecordingSource(string endpointId)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(endpointId);
        EndpointId = endpointId;
        _capture = new WindowsMicrophoneCapture(endpointId);
    }

    public AudioCaptureSourceKind Kind => AudioCaptureSourceKind.Microphone;
    public string EndpointId { get; }
    public event EventHandler<AudioCaptureBufferEventArgs>? AudioDataAvailable
    {
        add => _capture.AudioDataAvailable += value;
        remove => _capture.AudioDataAvailable -= value;
    }

    public AudioCaptureSourceStatus Start() => _capture.Start();
    public void Stop() => _capture.Stop();
    public void Dispose() => _capture.Dispose();
}

internal sealed class WindowsSystemAudioRecordingSource : IRecordingCaptureSource
{
    private readonly WindowsSystemAudioLoopbackCapture _capture;

    public WindowsSystemAudioRecordingSource(string endpointId)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(endpointId);
        EndpointId = endpointId;
        _capture = new WindowsSystemAudioLoopbackCapture(endpointId);
    }

    public AudioCaptureSourceKind Kind => AudioCaptureSourceKind.SystemAudio;
    public string EndpointId { get; }
    public event EventHandler<AudioCaptureBufferEventArgs>? AudioDataAvailable
    {
        add => _capture.AudioDataAvailable += value;
        remove => _capture.AudioDataAvailable -= value;
    }

    public AudioCaptureSourceStatus Start() => _capture.Start();
    public void Stop() => _capture.Stop();
    public void Dispose() => _capture.Dispose();
}
#endif
