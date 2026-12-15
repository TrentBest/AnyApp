namespace TheSingularityWorkshop.AnyApp;

/// <summary>
/// Host-owned, provider-neutral request boundary for one Hermit creative stage.
/// The caller may select a purpose and supply bounded content, but cannot select
/// a provider, profile, model, endpoint, credential, or transport option.
/// </summary>
public sealed record AnyAppCreativeModelRequest(
    string Schema,
    Guid CorrelationId,
    string Purpose,
    string SystemPrompt,
    string Prompt);

/// <summary>Provider response facts observed by the trusted host adapter.</summary>
public sealed record AnyAppCreativeModelInvocation(
    string Text,
    string? ModelRevision = null,
    string? ProviderRequestId = null,
    string? ResponseStatus = null);

/// <summary>Only host-configured identity and provider-observed metadata enter provenance.</summary>
public sealed record AnyAppCreativeModelProvenance(
    string ProfileId,
    string AdapterId,
    string ModelId,
    string? ModelRevision,
    string? ProviderRequestId,
    string ResponseStatus,
    DateTimeOffset CompletedAt);

public sealed record AnyAppCreativeModelResponse(
    string Schema,
    Guid CorrelationId,
    string Text,
    AnyAppCreativeModelProvenance Provenance);

/// <summary>
/// The AnyApp host supplies this adapter. Its implementation is responsible for
/// calling HeadlessAi with host-owned profile/configuration and request-time secrets.
/// </summary>
public interface IAnyAppCreativeModelInvoker
{
    Task<AnyAppCreativeModelInvocation> InvokeAsync(
        string systemPrompt,
        string prompt,
        CancellationToken cancellationToken);
}

/// <summary>
/// Validates and executes a single creative-model request using host-selected
/// provider identity. This service deliberately contains no browser or HTTP code;
/// the authenticated AnyApp bridge is the only permitted transport owner.
/// </summary>
public sealed class AnyAppCreativeModelHost : IDisposable
{
    public const string RequestSchema = "hermit.model-generation-request/1";
    public const string ResponseSchema = "hermit.model-generation-response/1";
    public const int MaxSystemPromptCharacters = 8_000;
    public const int MaxPromptCharacters = 32_000;
    public const int MaxOutputCharacters = 48_000;

    private static readonly HashSet<string> AllowedPurposes =
        new(StringComparer.Ordinal) { "topic", "creation", "reflection", "revision" };

    private readonly IAnyAppCreativeModelInvoker _invoker;
    private readonly string _profileId;
    private readonly string _adapterId;
    private readonly string _modelId;
    private readonly TimeSpan _timeout;

    public AnyAppCreativeModelHost(
        IAnyAppCreativeModelInvoker invoker,
        string profileId,
        string adapterId,
        string modelId,
        TimeSpan? timeout = null)
    {
        _invoker = invoker ?? throw new ArgumentNullException(nameof(invoker));
        _profileId = RequireIdentity(profileId, nameof(profileId));
        _adapterId = RequireIdentity(adapterId, nameof(adapterId));
        _modelId = RequireIdentity(modelId, nameof(modelId));
        _timeout = timeout ?? TimeSpan.FromSeconds(90);
        if (_timeout <= TimeSpan.Zero || _timeout > TimeSpan.FromMinutes(5))
            throw new ArgumentOutOfRangeException(nameof(timeout));
    }

    public async Task<AnyAppCreativeModelResponse> GenerateAsync(
        AnyAppCreativeModelRequest request,
        CancellationToken cancellationToken = default)
    {
        Validate(request);
        cancellationToken.ThrowIfCancellationRequested();

        using var timeout = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
        timeout.CancelAfter(_timeout);

        AnyAppCreativeModelInvocation invocation;
        try
        {
            invocation = await _invoker.InvokeAsync(
                request.SystemPrompt,
                request.Prompt,
                timeout.Token).ConfigureAwait(false);
        }
        catch (OperationCanceledException) when (!cancellationToken.IsCancellationRequested)
        {
            throw new TimeoutException("The configured creative-model invocation timed out.");
        }

        if (invocation is null || string.IsNullOrWhiteSpace(invocation.Text))
            throw new InvalidOperationException("The configured creative-model adapter returned no text.");
        if (invocation.Text.Length > MaxOutputCharacters)
            throw new InvalidOperationException("The creative-model output exceeded the host limit.");

        var provenance = new AnyAppCreativeModelProvenance(
            _profileId,
            _adapterId,
            _modelId,
            CleanOptional(invocation.ModelRevision),
            CleanOptional(invocation.ProviderRequestId),
            CleanOptional(invocation.ResponseStatus) ?? "succeeded",
            DateTimeOffset.UtcNow);

        return new AnyAppCreativeModelResponse(
            ResponseSchema,
            request.CorrelationId,
            invocation.Text,
            provenance);
    }

    public void Dispose()
    {
        if (_invoker is IDisposable disposable)
            disposable.Dispose();
    }

    private static void Validate(AnyAppCreativeModelRequest request)
    {
        ArgumentNullException.ThrowIfNull(request);
        if (!string.Equals(request.Schema, RequestSchema, StringComparison.Ordinal))
            throw new ArgumentException("Unsupported creative-model request schema.", nameof(request));
        if (request.CorrelationId == Guid.Empty)
            throw new ArgumentException("A non-empty correlation ID is required.", nameof(request));
        if (!AllowedPurposes.Contains(request.Purpose))
            throw new ArgumentException("The creative-model purpose is not supported.", nameof(request));
        if (string.IsNullOrWhiteSpace(request.SystemPrompt) ||
            request.SystemPrompt.Length > MaxSystemPromptCharacters)
            throw new ArgumentException("The system prompt is empty or exceeds the host limit.", nameof(request));
        if (string.IsNullOrWhiteSpace(request.Prompt) ||
            request.Prompt.Length > MaxPromptCharacters)
            throw new ArgumentException("The prompt is empty or exceeds the host limit.", nameof(request));
    }

    private static string RequireIdentity(string value, string parameterName)
    {
        if (string.IsNullOrWhiteSpace(value) || value.Length > 128)
            throw new ArgumentException("A bounded host-configured identity is required.", parameterName);
        return value;
    }

    private static string? CleanOptional(string? value)
    {
        if (string.IsNullOrWhiteSpace(value))
            return null;
        if (value.Length > 256 || value.Any(char.IsControl))
            throw new InvalidOperationException("Provider metadata was malformed.");
        return value;
    }
}
