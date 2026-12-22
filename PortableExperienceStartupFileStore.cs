#if WORKSHOP_USE_REPOSITORY_SOURCES
using System.IO;
using System.Text.Json;
using TheSingularityWorkshop.MicroBundleRepository.Core;

namespace TheSingularityWorkshop.AnyApp;

/// <summary>
/// Local, atomic-generation cache for one portable Experience publication.
/// This is a startup cache, not authoritative world persistence or an offline
/// MicroBundle closure store.
/// </summary>
public sealed class PortableExperienceStartupFileStore : IPortableExperienceStartupStore
{
    private static readonly JsonSerializerOptions JsonOptions = new(JsonSerializerDefaults.Web);
    private readonly string _rootDirectory;
    private readonly SemaphoreSlim _gate = new(1, 1);

    public PortableExperienceStartupFileStore(string rootDirectory)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(rootDirectory);
        _rootDirectory = Path.GetFullPath(rootDirectory);
    }

    public async Task<PortableExperienceStartupSnapshot?> LoadAsync(
        ulong experienceId,
        CancellationToken cancellationToken = default)
    {
        if (experienceId == 0)
            throw new ArgumentOutOfRangeException(nameof(experienceId));

        await _gate.WaitAsync(cancellationToken).ConfigureAwait(false);
        try
        {
            var experienceRoot = Path.Combine(_rootDirectory, "experiences", experienceId.ToString(System.Globalization.CultureInfo.InvariantCulture));
            var pointerPath = Path.Combine(experienceRoot, "active-generation.txt");
            if (!File.Exists(pointerPath))
                return null;

            var generation = (await File.ReadAllTextAsync(pointerPath, cancellationToken).ConfigureAwait(false)).Trim();
            if (generation.Length != 32 || generation.Any(character => !Uri.IsHexDigit(character)))
                throw new InvalidDataException("The portable Experience cache generation pointer is invalid.");

            var generationPath = Path.Combine(experienceRoot, "generations", generation);
            var addressPath = Path.Combine(generationPath, "publication.json");
            var manifestPath = Path.Combine(generationPath, "manifest.bin");
            if (!File.Exists(addressPath) || !File.Exists(manifestPath))
                throw new InvalidDataException("The active portable Experience cache generation is incomplete.");

            var record = JsonSerializer.Deserialize<PublicationRecord>(
                await File.ReadAllTextAsync(addressPath, cancellationToken).ConfigureAwait(false), JsonOptions)
                ?? throw new InvalidDataException("The portable Experience publication record is empty.");
            if (record.ExperienceId == 0 || string.IsNullOrWhiteSpace(record.Version) ||
                record.ContentHash is not { Length: 64 } ||
                record.ContentHash.Any(character => !((character >= '0' && character <= '9') ||
                                                       (character >= 'a' && character <= 'f'))))
                throw new InvalidDataException("The portable Experience publication record is invalid.");

            var bytes = await File.ReadAllBytesAsync(manifestPath, cancellationToken).ConfigureAwait(false);
            if (record.ExperienceId != experienceId)
                return null;

            return new PortableExperienceStartupSnapshot(
                new ExperienceArtifactAddress(record.ExperienceId, record.Version, record.ContentHash),
                bytes);
        }
        finally
        {
            _gate.Release();
        }
    }

    public async Task SaveAsync(
        PortableExperienceStartupSnapshot snapshot,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(snapshot);
        ArgumentNullException.ThrowIfNull(snapshot.Address);
        if (snapshot.Address.ExperienceId == 0 || string.IsNullOrWhiteSpace(snapshot.Address.Version) ||
            snapshot.Address.ContentHash is not { Length: 64 } ||
            snapshot.Address.ContentHash.Any(character => !((character >= '0' && character <= '9') ||
                                                              (character >= 'a' && character <= 'f'))))
            throw new ArgumentException("The portable Experience publication address is invalid.", nameof(snapshot));
        if (snapshot.ManifestBytes is null || snapshot.ManifestBytes.Length == 0)
            throw new ArgumentException("The portable Experience manifest bytes are required.", nameof(snapshot));

        await _gate.WaitAsync(cancellationToken).ConfigureAwait(false);
        string? generationPath = null;
        try
        {
            cancellationToken.ThrowIfCancellationRequested();
            var experienceRoot = Path.Combine(
                _rootDirectory, "experiences",
                snapshot.Address.ExperienceId.ToString(System.Globalization.CultureInfo.InvariantCulture));
            var generationsPath = Path.Combine(experienceRoot, "generations");
            Directory.CreateDirectory(generationsPath);
            var generation = Guid.NewGuid().ToString("N");
            generationPath = Path.Combine(generationsPath, generation);
            Directory.CreateDirectory(generationPath);

            var record = new PublicationRecord(
                snapshot.Address.ExperienceId,
                snapshot.Address.Version,
                snapshot.Address.ContentHash);
            await File.WriteAllTextAsync(
                Path.Combine(generationPath, "publication.json"),
                JsonSerializer.Serialize(record, JsonOptions),
                cancellationToken).ConfigureAwait(false);
            await File.WriteAllBytesAsync(
                Path.Combine(generationPath, "manifest.bin"),
                snapshot.ManifestBytes.ToArray(),
                cancellationToken).ConfigureAwait(false);

            cancellationToken.ThrowIfCancellationRequested();
            var pointerPath = Path.Combine(experienceRoot, "active-generation.txt");
            var temporaryPointer = Path.Combine(experienceRoot, $"active-generation.{generation}.tmp");
            try
            {
                await File.WriteAllTextAsync(temporaryPointer, generation, cancellationToken).ConfigureAwait(false);
                cancellationToken.ThrowIfCancellationRequested();
                File.Move(temporaryPointer, pointerPath, overwrite: true);
            }
            finally
            {
                if (File.Exists(temporaryPointer))
                    File.Delete(temporaryPointer);
            }
        }
        catch
        {
            if (generationPath is not null && Directory.Exists(generationPath))
                Directory.Delete(generationPath, recursive: true);
            throw;
        }
        finally
        {
            _gate.Release();
        }
    }

    private sealed record PublicationRecord(ulong ExperienceId, string Version, string ContentHash);
}
#endif
