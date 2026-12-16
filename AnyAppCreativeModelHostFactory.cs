using System.Net.Http;
using TheSingularityWorkshop.HeadlessAi;

namespace TheSingularityWorkshop.AnyApp;

/// <summary>
/// Builds the optional local Hermit creative host from explicit AnyApp process
/// configuration. Provider choice and endpoint are never accepted from browser input.
/// </summary>
public static class AnyAppCreativeModelHostFactory
{
    public const string ProviderVariable = "ANYAPP_HERMIT_PROVIDER";
    public const string EndpointVariable = "ANYAPP_HERMIT_ENDPOINT";
    public const string ModelVariable = "ANYAPP_HERMIT_MODEL";
    public const string ApiKeyVariable = "ANYAPP_HERMIT_API_KEY";
    public const string ProfileVariable = "ANYAPP_HERMIT_PROFILE_ID";
    public const string MaxOutputTokensVariable = "ANYAPP_HERMIT_MAX_OUTPUT_TOKENS";

    public static bool TryCreateFromEnvironment(
        out AnyAppCreativeModelHost? host,
        out string status)
    {
        host = null;
        var provider = Environment.GetEnvironmentVariable(ProviderVariable);
        if (string.IsNullOrWhiteSpace(provider))
        {
            status = "Creative model host is not configured.";
            return false;
        }

        var endpointText = Environment.GetEnvironmentVariable(EndpointVariable);
        var modelId = Environment.GetEnvironmentVariable(ModelVariable);
        if (string.IsNullOrWhiteSpace(endpointText) || string.IsNullOrWhiteSpace(modelId))
        {
            status = "Creative model host configuration is incomplete.";
            return false;
        }

        if (!Uri.TryCreate(endpointText, UriKind.Absolute, out var endpoint))
        {
            status = "Creative model endpoint configuration is invalid.";
            return false;
        }

        // Check availability without retaining the secret; the request-time provider reads it again per call.
        if (string.IsNullOrWhiteSpace(Environment.GetEnvironmentVariable(ApiKeyVariable)))
        {
            status = "Creative model credential is not configured in the AnyApp process environment.";
            return false;
        }

        if (!int.TryParse(
                Environment.GetEnvironmentVariable(MaxOutputTokensVariable),
                out var maxOutputTokens))
            maxOutputTokens = 4096;
        if (maxOutputTokens is < 256 or > 16384)
        {
            status = "Creative model output-token configuration is outside the supported range.";
            return false;
        }

        IHeadlessAiAdapter adapter;
        var settings = new Dictionary<string, string>(StringComparer.Ordinal);
        var headers = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        string credentialHeader;

        switch (provider.Trim().ToLowerInvariant())
        {
            case "openai-responses":
                adapter = new OpenAiResponsesAdapter();
                settings["model"] = modelId;
                settings["max_output_tokens"] = maxOutputTokens.ToString(
                    System.Globalization.CultureInfo.InvariantCulture);
                credentialHeader = "Authorization";
                break;

            case "anthropic-messages":
                adapter = new AnthropicMessagesAdapter();
                settings["model"] = modelId;
                settings["max_tokens"] = maxOutputTokens.ToString(
                    System.Globalization.CultureInfo.InvariantCulture);
                headers["anthropic-version"] = "2023-06-01";
                credentialHeader = "x-api-key";
                break;

            case "gemini-generate-content":
                adapter = new GeminiGenerateContentAdapter();
                settings["max_output_tokens"] = maxOutputTokens.ToString(
                    System.Globalization.CultureInfo.InvariantCulture);
                credentialHeader = "x-goog-api-key";
                break;

            default:
                status = "Creative model provider is not one of the supported HeadlessAi adapters.";
                return false;
        }

        HttpClient? client = null;
        try
        {
            var profileId = Environment.GetEnvironmentVariable(ProfileVariable);
            if (string.IsNullOrWhiteSpace(profileId))
                profileId = "anyapp-hermit-local";

            var profile = new HeadlessAiProfile(
                profileId,
                endpoint,
                headers: headers,
                timeout: TimeSpan.FromSeconds(90),
                settings: settings,
                maxResponseBytes: 1_048_576);
            client = new HttpClient { Timeout = TimeSpan.FromSeconds(100) };
            var agent = new HeadlessAiAgent(
                client,
                profile,
                adapter,
                new EnvironmentHeadlessAiHeaderProvider(
                    ApiKeyVariable,
                    credentialHeader,
                    provider.Trim().Equals("openai-responses", StringComparison.OrdinalIgnoreCase)
                        ? "Bearer "
                        : string.Empty));
            var invoker = new HeadlessAiCreativeModelInvoker(agent, client);
            host = new AnyAppCreativeModelHost(
                invoker,
                profile.Id,
                agent.AdapterId,
                modelId,
                timeout: TimeSpan.FromSeconds(100));
            client = null; // Ownership transfers to the registered host through the invoker.
            status = "Creative model host configured.";
            return true;
        }
        catch (Exception exception) when (
            exception is ArgumentException or UriFormatException)
        {
            _ = exception;
            status = "Creative model host configuration failed validation.";
            return false;
        }
        finally
        {
            client?.Dispose();
        }
    }
}

/// <summary>Reads a secret from the host process environment for each HeadlessAi request.</summary>
public sealed class EnvironmentHeadlessAiHeaderProvider : IHeadlessAiRequestHeaderProvider
{
    private readonly string _environmentVariable;
    private readonly string _headerName;
    private readonly string _valuePrefix;

    public EnvironmentHeadlessAiHeaderProvider(
        string environmentVariable,
        string headerName,
        string valuePrefix = "")
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(environmentVariable);
        ArgumentException.ThrowIfNullOrWhiteSpace(headerName);
        _environmentVariable = environmentVariable;
        _headerName = headerName;
        _valuePrefix = valuePrefix ?? string.Empty;
    }

    public ValueTask<IReadOnlyDictionary<string, string>> GetHeadersAsync(
        HeadlessAiProfile profile,
        CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();
        var secret = Environment.GetEnvironmentVariable(_environmentVariable);
        if (string.IsNullOrWhiteSpace(secret))
            throw new InvalidOperationException("The configured creative-model credential is unavailable.");

        IReadOnlyDictionary<string, string> headers = new Dictionary<string, string>
        {
            [_headerName] = _valuePrefix + secret
        };
        return ValueTask.FromResult(headers);
    }
}
