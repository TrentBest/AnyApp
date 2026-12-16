using System.Net.Http;
using TheSingularityWorkshop.HeadlessAi;

namespace TheSingularityWorkshop.AnyApp;

/// <summary>
/// Production bridge from AnyApp's host-owned creative service to a preconfigured
/// HeadlessAi agent. The agent owns the selected endpoint profile and request-time
/// header provider; callers never receive either configuration object.
/// </summary>
public sealed class HeadlessAiCreativeModelInvoker : IAnyAppCreativeModelInvoker, IDisposable
{
    private readonly HeadlessAiAgent _agent;
    private readonly HttpClient? _ownedClient;

    public HeadlessAiCreativeModelInvoker(HeadlessAiAgent agent, HttpClient? ownedClient = null)
    {
        _agent = agent ?? throw new ArgumentNullException(nameof(agent));
        _ownedClient = ownedClient;
    }

    public async Task<AnyAppCreativeModelInvocation> InvokeAsync(
        string systemPrompt,
        string prompt,
        CancellationToken cancellationToken)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(systemPrompt);
        ArgumentException.ThrowIfNullOrWhiteSpace(prompt);

        var output = await _agent.SendAsync(
            new HeadlessAiInput($"{systemPrompt}\n\n{prompt}"),
            cancellationToken).ConfigureAwait(false);

        var metadata = output.Metadata;
        return new AnyAppCreativeModelInvocation(
            output.Content,
            ReadMetadata(metadata, "model") ?? ReadMetadata(metadata, "modelRevision"),
            ReadMetadata(metadata, "response_id") ?? ReadMetadata(metadata, "message_id") ?? ReadMetadata(metadata, "providerRequestId"),
            output.StatusCode.ToString());
    }

    public void Dispose() => _ownedClient?.Dispose();

    private static string? ReadMetadata(
        IReadOnlyDictionary<string, string>? metadata,
        string key)
    {
        if (metadata is null || !metadata.TryGetValue(key, out var value))
            return null;
        return value;
    }
}
