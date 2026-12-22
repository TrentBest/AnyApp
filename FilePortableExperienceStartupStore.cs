using System.IO;
#if WORKSHOP_USE_REPOSITORY_SOURCES
using System.Text.Json;
using TheSingularityWorkshop.MicroBundleRepository.Core;

namespace TheSingularityWorkshop.AnyApp;

/// <summary>
/// File-backed portable startup cache. Address and exact manifest bytes are stored in one
/// envelope and promoted with a same-directory atomic rename.
/// </summary>
public sealed class FilePortableExperienceStartupStore : IPortableExperienceStartupStore
{
    private static readonly JsonSerializerOptions JsonOptions = new(JsonSerializerDefaults.Web)
    {
        UnmappedMemberHandling = System.Text.Json.Serialization.JsonUnmappedMemberHandling.Disallow
    };

    private readonly string _rootDirectory;

    public FilePortableExperienceStartupStore(string rootDirectory)
    {
        if (string.IsNullOrWhiteSpace(rootDirectory))
            throw new ArgumentException("A portable startup cache directory is required.", nameof(rootDirectory));
        _rootDirectory = Path.GetFullPath(rootDirectory);
    }

    public async Task<PortableExperienceStartupSnapshot?> LoadAsync(
        ulong experienceId,
        CancellationToken cancellationToken = default)
    {
        if (experienceId == 0)
            throw new ArgumentOutOfRangeException(nameof(experienceId));

        var path = GetPath(experienceId);
        if (!File.Exists(path))
            return null;

        var bytes = await File.ReadAllBytesAsync(path, cancellationToken).ConfigureAwait(false);
        var envelope = JsonSerializer.Deserialize<CacheEnvelope>(bytes, JsonOptions)
            ?? throw new InvalidDataException("Portable startup cache envelope is empty.");
        if (envelope.SchemaVersion != 1 ||
            envelope.ExperienceId != experienceId ||
            string.IsNullOrWhiteSpace(envelope.Version) ||
            string.IsNullOrWhiteSpace(envelope.ContentHash) ||
            envelope.ManifestBytesBase64 is null)
            throw new InvalidDataException("Portable startup cache envelope identity or schema is invalid.");

        byte[] manifestBytes;
        try { manifestBytes = Convert.FromBase64String(envelope.ManifestBytesBase64); }
        catch (FormatException exception)
        {
            throw new InvalidDataException("Portable startup cache manifest bytes are not valid Base64.", exception);
        }

        if (!string.Equals(Convert.ToBase64String(manifestBytes), envelope.ManifestBytesBase64, StringComparison.Ordinal))
            throw new InvalidDataException("Portable startup cache manifest bytes must use canonical Base64.");

        return new PortableExperienceStartupSnapshot(
            new ExperienceArtifactAddress(envelope.ExperienceId, envelope.Version, envelope.ContentHash),
            manifestBytes);
    }

    public async Task SaveAsync(
        PortableExperienceStartupSnapshot snapshot,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(snapshot);
        ArgumentNullException.ThrowIfNull(snapshot.Address);
        if (snapshot.Address.ExperienceId == 0 || snapshot.ManifestBytes is null || snapshot.ManifestBytes.Length == 0)
            throw new InvalidDataException("Portable startup cache snapshot is incomplete.");

        var envelope = new CacheEnvelope(
            1,
            snapshot.Address.ExperienceId,
            snapshot.Address.Version,
            snapshot.Address.ContentHash,
            Convert.ToBase64String(snapshot.ManifestBytes));
        var bytes = JsonSerializer.SerializeToUtf8Bytes(envelope, JsonOptions);

        Directory.CreateDirectory(_rootDirectory);
        var destination = GetPath(snapshot.Address.ExperienceId);
        var temporary = Path.Combine(_rootDirectory, $".{snapshot.Address.ExperienceId}.{Guid.NewGuid():N}.tmp");
        try
        {
            await using (var stream = new FileStream(
                temporary, FileMode.CreateNew, FileAccess.Write, FileShare.None,
                bufferSize: 4096, options: FileOptions.Asynchronous | FileOptions.WriteThrough))
            {
                await stream.WriteAsync(bytes, cancellationToken).ConfigureAwait(false);
                await stream.FlushAsync(cancellationToken).ConfigureAwait(false);
                stream.Flush(flushToDisk: true);
            }

            cancellationToken.ThrowIfCancellationRequested();
            File.Move(temporary, destination, overwrite: true);
        }
        finally
        {
            if (File.Exists(temporary))
                File.Delete(temporary);
        }
    }

    private string GetPath(ulong experienceId) =>
        Path.Combine(_rootDirectory, $"experience-{experienceId}.portable-startup.json");

    private sealed record CacheEnvelope(
        int SchemaVersion,
        ulong ExperienceId,
        string Version,
        string ContentHash,
        string ManifestBytesBase64);
}
#endif
