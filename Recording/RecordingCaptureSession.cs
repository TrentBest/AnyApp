#if WORKSHOP_USE_REPOSITORY_SOURCES
using System.Collections.ObjectModel;
using System.IO;
using TheSingularityWorkshop.FSM_UserIO;
using TheSingularityWorkshop.FSM_UserIO.WindowsAudio;
using SingularitySFX.Core.Acoustics;

namespace TheSingularityWorkshop.AnyApp;

/// <summary>
/// Evidence that the user explicitly authorized this exact set of capture sources.
/// UI code must create this only in response to an affirmative capture action.
/// </summary>
public sealed record RecordingCaptureSourceIdentity
{
    public RecordingCaptureSourceIdentity(AudioCaptureSourceKind kind, string endpointId)
    {
        if (!Enum.IsDefined(kind)) throw new ArgumentOutOfRangeException(nameof(kind));
        ArgumentException.ThrowIfNullOrWhiteSpace(endpointId);
        Kind = kind;
        EndpointId = endpointId;
    }
    public AudioCaptureSourceKind Kind { get; }
    public string EndpointId { get; }
}

public sealed class RecordingCaptureConsent
{
    private RecordingCaptureConsent(Guid userActionId, DateTimeOffset grantedAt, IEnumerable<RecordingCaptureSourceIdentity> sources)
    {
        if (userActionId == Guid.Empty) throw new ArgumentException("A user action identity is required.", nameof(userActionId));
        if (grantedAt == default) throw new ArgumentOutOfRangeException(nameof(grantedAt));
        ArgumentNullException.ThrowIfNull(sources);
        var snapshot = sources.ToHashSet();
        if (snapshot.Count == 0 || snapshot.Any(source => source is null))
            throw new ArgumentException("Consent must name at least one exact capture endpoint.", nameof(sources));
        UserActionId = userActionId;
        GrantedAt = grantedAt;
        AuthorizedSources = new ReadOnlySet<RecordingCaptureSourceIdentity>(snapshot);
    }
    public Guid UserActionId { get; }
    public DateTimeOffset GrantedAt { get; }
    public IReadOnlySet<RecordingCaptureSourceIdentity> AuthorizedSources { get; }
    public static RecordingCaptureConsent FromExplicitUserAction(Guid userActionId, DateTimeOffset grantedAt, params RecordingCaptureSourceIdentity[] sources) =>
        new(userActionId, grantedAt, sources);
}

public enum RecordingCaptureSessionState
{
    Created,
    Starting,
    Capturing,
    StopFailed,
    Stopped,
    Cancelled,
    Failed,
    Disposed
}

/// <summary>One immutable native-format audio buffer retained by the local recording session.</summary>
public sealed class RecordingCapturedAudioBuffer
{
    private readonly byte[] _payload;

    internal RecordingCapturedAudioBuffer(
        AudioCaptureSourceKind source,
        string endpointId,
        DateTimeOffset capturedAt,
        AudioCaptureBufferEventArgs args)
    {
        ArgumentNullException.ThrowIfNull(args);
        if (args.Buffer is null || args.Buffer.Length == 0)
            throw new ArgumentException("A captured audio buffer must contain data.", nameof(args));
        if (args.SampleRate < 1 || args.Channels < 1 || args.BitsPerSample < 1 ||
            string.IsNullOrWhiteSpace(args.Encoding))
            throw new ArgumentException("Native audio format metadata is incomplete.", nameof(args));

        Source = source;
        ArgumentException.ThrowIfNullOrWhiteSpace(endpointId);
        EndpointId = endpointId;
        CapturedAt = capturedAt;
        SampleRateHz = args.SampleRate;
        ChannelCount = args.Channels;
        BitsPerSample = args.BitsPerSample;
        Encoding = args.Encoding;
        _payload = args.Buffer.ToArray();
    }

    public AudioCaptureSourceKind Source { get; }
    public string EndpointId { get; }
    public DateTimeOffset CapturedAt { get; }
    public int SampleRateHz { get; }
    public int ChannelCount { get; }
    public int BitsPerSample { get; }
    public string Encoding { get; }
    public ReadOnlyMemory<byte> Payload => _payload;
}

/// <summary>
/// Host-owned capture orchestration bound to an immutable SFX recording manifest.
/// Microphone and system loopback remain separate source streams; native bytes and format
/// metadata are retained without guessing a conversion policy or contacting a service.
/// </summary>
public sealed class RecordingCaptureSession : IDisposable
{
    public const long DefaultMaximumCapturedBytes = 128L * 1024 * 1024;
    public const int MaximumCaptureDurationSecondsPerSource = 60;

    private readonly object _gate = new();
    private readonly IRecordingCaptureSource[] _sources;
    private readonly List<IRecordingCaptureSource> _startedSources = [];
    private readonly List<RecordingCapturedAudioBuffer> _buffers = [];
    private readonly Dictionary<IRecordingCaptureSource, EventHandler<AudioCaptureBufferEventArgs>> _handlers = [];
    private readonly Dictionary<AudioCaptureSourceKind, double> _capturedDurationSeconds = [];
    private readonly long _maximumCapturedBytes;
    private long _capturedBytes;
    private RecordingCaptureSessionState _state = RecordingCaptureSessionState.Created;
    private DateTimeOffset? _startedAt;
    private DateTimeOffset? _stoppedAt;
    private Exception? _failure;
    private bool _disposed;

    internal RecordingCaptureSession(
        RecordingSessionManifest manifest,
        IEnumerable<IRecordingCaptureSource> sources,
        long maximumCapturedBytes = DefaultMaximumCapturedBytes)
    {
        Manifest = manifest ?? throw new ArgumentNullException(nameof(manifest));
        if (maximumCapturedBytes < 1)
            throw new ArgumentOutOfRangeException(nameof(maximumCapturedBytes));
        _maximumCapturedBytes = maximumCapturedBytes;
        ArgumentNullException.ThrowIfNull(sources);
        _sources = sources.ToArray();
        if (_sources.Length == 0 || _sources.Any(source => source is null))
            throw new ArgumentException("A recording session requires at least one capture source.", nameof(sources));
        if (_sources.Any(source => string.IsNullOrWhiteSpace(source.EndpointId)))
            throw new ArgumentException("Every capture source must identify its selected endpoint.", nameof(sources));
        if (_sources.Select(source => source.Kind).Distinct().Count() != _sources.Length)
            throw new ArgumentException("A recording session can attach only one adapter per source kind.", nameof(sources));
    }

    public RecordingSessionManifest Manifest { get; }

    public RecordingCaptureSessionState State
    {
        get { lock (_gate) return _state; }
    }

    public DateTimeOffset? StartedAt
    {
        get { lock (_gate) return _startedAt; }
    }

    public DateTimeOffset? StoppedAt
    {
        get { lock (_gate) return _stoppedAt; }
    }

    public Exception? Failure
    {
        get { lock (_gate) return _failure; }
    }

    public long CapturedByteCount
    {
        get { lock (_gate) return _capturedBytes; }
    }

    public long MaximumCapturedBytes => _maximumCapturedBytes;

    public IReadOnlyList<RecordingCapturedAudioBuffer> GetBuffers(AudioCaptureSourceKind source)
    {
        lock (_gate)
            return Array.AsReadOnly(_buffers.Where(buffer => buffer.Source == source).ToArray());
    }

    public int GetBufferCount(AudioCaptureSourceKind source)
    {
        lock (_gate)
            return _buffers.Count(buffer => buffer.Source == source);
    }

    /// <summary>
    /// Starts only the sources covered by the explicit consent record. A partial start
    /// failure rolls back every source that already started.
    /// </summary>
    public void Start(RecordingCaptureConsent consent, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(consent);
        lock (_gate)
        {
            ObjectDisposedException.ThrowIf(_disposed, this);
            if (_state != RecordingCaptureSessionState.Created)
                throw new InvalidOperationException($"A recording session in state {_state} cannot be started.");
            var requested = _sources.Select(source => new RecordingCaptureSourceIdentity(source.Kind, source.EndpointId)).ToHashSet();
            if (!requested.SetEquals(consent.AuthorizedSources))
                throw new UnauthorizedAccessException("Consent must explicitly authorize exactly the configured capture sources.");
            cancellationToken.ThrowIfCancellationRequested();
            _state = RecordingCaptureSessionState.Starting;
            _startedAt = DateTimeOffset.UtcNow;
        }

        try
        {
            foreach (var source in _sources)
            {
                cancellationToken.ThrowIfCancellationRequested();
                EventHandler<AudioCaptureBufferEventArgs> handler = (_, args) => OnAudioDataAvailable(source, args);
                source.AudioDataAvailable += handler;
                lock (_gate)
                    _handlers.Add(source, handler);

                var status = source.Start();
                if (status.State != AudioCaptureSourceState.Capturing)
                    throw new InvalidOperationException(
                        $"Capture source {source.Kind} did not enter Capturing state (reported {status.State}).");
                lock (_gate)
                    _startedSources.Add(source);
            }

            lock (_gate)
                _state = RecordingCaptureSessionState.Capturing;
        }
        catch (Exception exception)
        {
            var rollbackFailures = RollbackStartedSources();
            lock (_gate)
            {
                _failure = exception;
                _state = rollbackFailures.Count > 0
                    ? RecordingCaptureSessionState.StopFailed
                    : exception is OperationCanceledException
                        ? RecordingCaptureSessionState.Cancelled
                        : RecordingCaptureSessionState.Failed;
                _stoppedAt = DateTimeOffset.UtcNow;
            }

            if (rollbackFailures.Count > 0)
                throw new AggregateException("Recording capture failed and one or more started sources could not be stopped.", [exception, .. rollbackFailures]);
            throw;
        }
    }

    public void Stop() => StopCore(cancelled: false);

    /// <summary>Stops acquisition and marks the session as user-cancelled without deleting captured buffers.</summary>
    public void Cancel() => StopCore(cancelled: true);

    private void StopCore(bool cancelled)
    {
        lock (_gate)
        {
            ObjectDisposedException.ThrowIf(_disposed, this);
            if (_state is RecordingCaptureSessionState.Stopped or RecordingCaptureSessionState.Cancelled)
                return;
            if (_state is not (RecordingCaptureSessionState.Capturing or RecordingCaptureSessionState.StopFailed))
                throw new InvalidOperationException($"A recording session in state {_state} cannot be stopped.");
        }

        var failures = RollbackStartedSources();
        lock (_gate)
        {
            _stoppedAt = DateTimeOffset.UtcNow;
            if (failures.Count > 0)
            {
                _failure = new AggregateException("One or more capture sources did not confirm stop.", failures);
                _state = RecordingCaptureSessionState.StopFailed;
            }
            else
            {
                _state = cancelled ? RecordingCaptureSessionState.Cancelled : RecordingCaptureSessionState.Stopped;
                DetachHandlers();
            }
        }

        if (failures.Count > 0)
            throw new AggregateException("One or more capture sources did not confirm stop; the session remains retryable.", failures);
    }

    private List<Exception> RollbackStartedSources()
    {
        IRecordingCaptureSource[] started;
        lock (_gate)
            started = _startedSources.ToArray();

        var failures = new List<Exception>();
        foreach (var source in started.Reverse())
        {
            try
            {
                source.Stop();
                lock (_gate)
                    _startedSources.Remove(source);
            }
            catch (Exception exception)
            {
                failures.Add(exception);
            }
        }
        return failures;
    }

    private void OnAudioDataAvailable(IRecordingCaptureSource source, AudioCaptureBufferEventArgs args)
    {
        try
        {
            ArgumentNullException.ThrowIfNull(args);
            if (args.Buffer is null || args.Buffer.Length == 0 ||
                args.SampleRate < 1 || args.Channels < 1 || args.BitsPerSample < 8 ||
                args.BitsPerSample % 8 != 0 || string.IsNullOrWhiteSpace(args.Encoding))
                throw new InvalidDataException("Capture callback supplied an invalid native audio buffer or format.");

            var bytesPerFrame = checked((args.BitsPerSample / 8) * args.Channels);
            if (args.Buffer.Length % bytesPerFrame != 0)
                throw new InvalidDataException("Capture callback supplied an incomplete interleaved audio frame.");

            var durationSeconds = (args.Buffer.Length / (double)bytesPerFrame) / args.SampleRate;
            lock (_gate)
            {
                if (_state is not (RecordingCaptureSessionState.Starting or RecordingCaptureSessionState.Capturing or RecordingCaptureSessionState.StopFailed) ||
                    _failure is not null)
                    return;

                var sourceDuration = _capturedDurationSeconds.GetValueOrDefault(source.Kind);
                if (_capturedBytes + args.Buffer.Length > _maximumCapturedBytes)
                {
                    _failure = new InvalidDataException(
                        $"Recording retention reached its {_maximumCapturedBytes:N0}-byte session limit.");
                    return;
                }

                if (sourceDuration + durationSeconds > MaximumCaptureDurationSecondsPerSource)
                {
                    _failure = new InvalidDataException(
                        $"Capture source {source.Kind} exceeded the {MaximumCaptureDurationSecondsPerSource}-second retention limit.");
                    return;
                }

                _buffers.Add(new RecordingCapturedAudioBuffer(source.Kind, source.EndpointId, DateTimeOffset.UtcNow, args));
                _capturedBytes += args.Buffer.Length;
                _capturedDurationSeconds[source.Kind] = sourceDuration + durationSeconds;
            }
        }
        catch (Exception exception)
        {
            lock (_gate)
            {
                if (_failure is null &&
                    _state is RecordingCaptureSessionState.Starting or RecordingCaptureSessionState.Capturing or RecordingCaptureSessionState.StopFailed)
                    _failure = exception;
            }
        }
    }

    private void DetachHandlers()
    {
        foreach (var (source, handler) in _handlers)
            source.AudioDataAvailable -= handler;
        _handlers.Clear();
    }

    public void Dispose()
    {
        lock (_gate)
        {
            if (_disposed)
                return;
        }

        if (State is RecordingCaptureSessionState.Capturing or RecordingCaptureSessionState.StopFailed)
            Stop();

        List<Exception> failures = [];
        lock (_gate)
            DetachHandlers();
        foreach (var source in _sources)
        {
            try { source.Dispose(); }
            catch (Exception exception) { failures.Add(exception); }
        }

        if (failures.Count > 0)
            throw new AggregateException("One or more recording capture adapters could not be disposed.", failures);

        lock (_gate)
        {
            _disposed = true;
            _state = RecordingCaptureSessionState.Disposed;
        }
    }
}

internal interface IRecordingCaptureSource : IDisposable
{
    AudioCaptureSourceKind Kind { get; }
    string EndpointId { get; }
    event EventHandler<AudioCaptureBufferEventArgs>? AudioDataAvailable;
    AudioCaptureSourceStatus Start();
    void Stop();
}

/// <summary>Read-only set wrapper so consent cannot be mutated after it is issued.</summary>
internal sealed class ReadOnlySet<T>(ISet<T> values) : IReadOnlySet<T>
{
    public int Count => values.Count;
    public bool Contains(T item) => values.Contains(item);
    public bool IsProperSubsetOf(IEnumerable<T> other) => values.IsProperSubsetOf(other);
    public bool IsProperSupersetOf(IEnumerable<T> other) => values.IsProperSupersetOf(other);
    public bool IsSubsetOf(IEnumerable<T> other) => values.IsSubsetOf(other);
    public bool IsSupersetOf(IEnumerable<T> other) => values.IsSupersetOf(other);
    public bool Overlaps(IEnumerable<T> other) => values.Overlaps(other);
    public bool SetEquals(IEnumerable<T> other) => values.SetEquals(other);
    public IEnumerator<T> GetEnumerator() => values.GetEnumerator();
    System.Collections.IEnumerator System.Collections.IEnumerable.GetEnumerator() => GetEnumerator();
}
#endif
