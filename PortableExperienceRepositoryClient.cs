#if WORKSHOP_USE_REPOSITORY_SOURCES
using System.IO;
using System.Net.Http;
using System.Security.Cryptography;
using TheSingularityWorkshop.FSM_COS;
using TheSingularityWorkshop.FSM_REST;
using TheSingularityWorkshop.MicroBundleRepository.Core;
using TheSingularityWorkshop.MicroBundleRepository.Rest;

namespace TheSingularityWorkshop.AnyApp;

/// <summary>
/// Stores, publishes, reads, and activates AnyApp's portable Experience document through
/// Repository's opaque immutable-artifact and mutable-publication contracts.
/// </summary>
/// <remarks>
/// Artifact storage and publication-pointer movement are intentionally separate operations.
/// The Repository transports bytes; this adapter owns the AnyApp document codec and activation.
/// </remarks>
public sealed class PortableExperienceRepositoryClient : IDisposable
{
    private readonly RestExperienceClient _reader;
    private readonly RestExperiencePublisher _publisher;
    private readonly HttpClient? _ownedHttpClient;
    private readonly Uri _repositoryEndpoint;

    public PortableExperienceRepositoryClient(
        Uri repositoryEndpoint,
        string? publisherApiKey = null,
        HttpClient? httpClient = null)
    {
        ArgumentNullException.ThrowIfNull(repositoryEndpoint);
        if (!repositoryEndpoint.IsAbsoluteUri)
            throw new ArgumentException("The Repository endpoint must be absolute.", nameof(repositoryEndpoint));

        _repositoryEndpoint = repositoryEndpoint.AbsoluteUri.EndsWith("/", StringComparison.Ordinal)
            ? repositoryEndpoint
            : new Uri(repositoryEndpoint.AbsoluteUri + "/", UriKind.Absolute);

        var client = httpClient ?? new HttpClient();
        if (httpClient is null)
            _ownedHttpClient = client;

        var transport = new HttpClientRestTransport(client);
        _reader = new RestExperienceClient(_repositoryEndpoint, transport);
        _publisher = new RestExperiencePublisher(_repositoryEndpoint, transport, publisherApiKey);
    }

    /// <summary>Serializes, content-addresses, uploads, and verifies a portable Experience without publishing its pointer.</summary>
    public async Task<ExperienceArtifactAddress> StoreAsync(
        PortableExperienceManifest experience,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(experience);
        experience.Validate();

        var content = experience.Serialize();
        var address = new ExperienceArtifactAddress(
            experience.ExperienceId,
            experience.Version,
            Sha256(content));
        var artifact = new ExperienceArtifact(address, content);
        await _publisher.PutAsync(artifact, cancellationToken);
        return address;
    }

    /// <summary>Moves the Experience publication pointer to an already stored, validated artifact.</summary>
    public async Task PublishAsync(
        ExperienceArtifactAddress address,
        CancellationToken cancellationToken = default)
    {
        ValidateAddress(address);
        var artifact = await _reader.GetArtifactAsync(address, cancellationToken)
            ?? throw new InvalidOperationException("Cannot publish an Experience artifact that is not present in the Repository.");

        var experience = PortableExperienceManifest.Parse(artifact.Content);
        ValidateDocumentAddress(experience, address);
        await _publisher.PublishAsync(new ExperiencePublication(address), cancellationToken);
    }

    /// <summary>Returns the current publication address, or null when the Experience is unpublished.</summary>
    public ValueTask<ExperienceArtifactAddress?> GetPublishedAddressAsync(
        ulong experienceId,
        CancellationToken cancellationToken = default) =>
        _reader.GetPublishedAddressAsync(experienceId, cancellationToken);

    /// <summary>Removes the mutable publication pointer while preserving immutable artifact bytes.</summary>
    public ValueTask UnpublishAsync(
        ulong experienceId,
        CancellationToken cancellationToken = default) =>
        _publisher.UnpublishAsync(experienceId, cancellationToken);

    /// <summary>Reads, hash-verifies, parses, and validates one immutable portable Experience artifact.</summary>
    public async Task<PortableExperienceManifest> ReadAsync(
        ExperienceArtifactAddress address,
        CancellationToken cancellationToken = default)
    {
        ValidateAddress(address);
        var artifact = await _reader.GetArtifactAsync(address, cancellationToken)
            ?? throw new InvalidOperationException("The requested portable Experience artifact was not found.");
        var experience = PortableExperienceManifest.Parse(artifact.Content);
        ValidateDocumentAddress(experience, address);
        return experience;
    }

    /// <summary>
    /// Composes the exact manifest selected by portable startup reconciliation. This method
    /// deliberately does not re-read Repository's mutable publication pointer.
    /// </summary>
    /// <remarks>
    /// A stale cached decision is still only a cached manifest identity. Composition must
    /// independently retrieve and verify its pinned MicroBundle closure; this method does not
    /// claim offline activation when that closure is unavailable locally.
    /// </remarks>
    public Task<RuntimeAssembly> ComposeSelectedAsync(
        PortableExperienceStartupDecision decision,
        string platformSlotStoreRoot,
        IMicroBundleConfigurationSource? hostLocalConfigurationSource = null,
        HttpClient? httpClient = null,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(decision);
        if (decision.ShouldBrowse || decision.Manifest is null || decision.Address is null)
            throw new InvalidOperationException("Startup did not select a portable Experience for composition.");

        decision.Manifest.Validate();
        ValidateAddress(decision.Address);
        ValidateDocumentAddress(decision.Manifest, decision.Address);

        return PortableExperienceStartupComposition.InvokeSelectedAsync(
            decision,
            manifest => AnyAppRuntime.ComposePortableAsync(
                manifest,
                _repositoryEndpoint,
                platformSlotStoreRoot,
                hostLocalConfigurationSource,
                httpClient,
                cancellationToken));
    }

    /// <summary>Reads the current publication pointer and validates the immutable document it names.</summary>
    public async Task<PortableExperienceManifest?> ReadPublishedAsync(
        ulong experienceId,
        CancellationToken cancellationToken = default)
    {
        var address = await _reader.GetPublishedAddressAsync(experienceId, cancellationToken);
        if (address is null)
            return null;
        return await ReadAsync(address, cancellationToken);
    }

    /// <summary>Reads the current publication and composes it through the portable FSM_COS path.</summary>
    public async Task<RuntimeAssembly> ComposePublishedAsync(
        ulong experienceId,
        string platformSlotStoreRoot,
        IMicroBundleConfigurationSource? hostLocalConfigurationSource = null,
        HttpClient? httpClient = null,
        CancellationToken cancellationToken = default)
    {
        var experience = await ReadPublishedAsync(experienceId, cancellationToken)
            ?? throw new InvalidOperationException($"Experience {experienceId} has no current publication.");
        return await AnyAppRuntime.ComposePortableAsync(
            experience,
            _repositoryEndpoint,
            platformSlotStoreRoot,
            hostLocalConfigurationSource,
            httpClient,
            cancellationToken);
    }

    private static void ValidateAddress(ExperienceArtifactAddress address)
    {
        ArgumentNullException.ThrowIfNull(address);
        if (address.ExperienceId == 0 ||
            string.IsNullOrWhiteSpace(address.Version) ||
            address.Version.Contains('/') ||
            address.Version.Contains('\\') ||
            address.ContentHash is not { Length: 64 } ||
            address.ContentHash.Any(character => !Uri.IsHexDigit(character)) ||
            !string.Equals(address.ContentHash, address.ContentHash.ToLowerInvariant(), StringComparison.Ordinal))
        {
            throw new ArgumentException("The portable Experience artifact address is invalid.", nameof(address));
        }
    }

    private static void ValidateDocumentAddress(
        PortableExperienceManifest experience,
        ExperienceArtifactAddress address)
    {
        if (experience.ExperienceId != address.ExperienceId ||
            !string.Equals(experience.Version, address.Version, StringComparison.Ordinal))
            throw new InvalidDataException("The portable Experience document identity does not match its Repository artifact address.");
    }

    private static string Sha256(ReadOnlySpan<byte> content) =>
        Convert.ToHexString(SHA256.HashData(content)).ToLowerInvariant();

    public void Dispose() => _ownedHttpClient?.Dispose();
}

/// <summary>Small seam that guarantees startup composition consumes the selected manifest instance.</summary>
internal static class PortableExperienceStartupComposition
{
    internal static Task<RuntimeAssembly> InvokeSelectedAsync(
        PortableExperienceStartupDecision decision,
        Func<PortableExperienceManifest, Task<RuntimeAssembly>> compose)
    {
        ArgumentNullException.ThrowIfNull(decision);
        ArgumentNullException.ThrowIfNull(compose);
        if (decision.ShouldBrowse || decision.Manifest is null || decision.Address is null)
            throw new InvalidOperationException("Startup did not select a portable Experience for composition.");
        return compose(decision.Manifest);
    }
}
#endif
