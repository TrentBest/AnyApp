using System.IO;
using System.Security.Cryptography;
using TheSingularityWorkshop.MicroBundleDomain;
using System.Net.Http;
using TheSingularityWorkshop.FSM_COS;
using TheSingularityWorkshop.MicroBundleRepository.Core;
using TheSingularityWorkshop.MicroBundleRepository.Rest;

namespace TheSingularityWorkshop.AnyApp;

/// <summary>
/// Preloads repository-backed MicroBundles before synchronous FSM_COS composition.
/// Repository delivery remains separate from materialization and arbitration.
/// </summary>
public sealed class RepositoryMicroBundleCatalog : IMicroBundleCatalog
{
    private readonly RestMicroBundleRepository _repository;
    private readonly IReadOnlyDictionary<ulong, MicroBundleArtifactAddress> _addresses;
    private readonly Dictionary<ulong, IMicroBundle> _loaded = new();
    private readonly IReadOnlyDictionary<ulong, IMicroBundle> _hostOwnedBundles;
    private readonly string _cacheDirectory;
    private const long MaximumCachedArtifactBytes = 256L * 1024 * 1024;

    public RepositoryMicroBundleCatalog(
        Uri repositoryEndpoint,
        ExperienceManifest manifest,
        HttpClient? httpClient = null,
        string? cacheDirectory = null,
        IEnumerable<IMicroBundle>? hostOwnedBundles = null)
    {
        ArgumentNullException.ThrowIfNull(repositoryEndpoint);
        ArgumentNullException.ThrowIfNull(manifest);

        if (!manifest.UsesRepositoryArtifacts)
            throw new ArgumentException(
                "The Experience manifest must provide artifact identity for every MicroBundle request.",
                nameof(manifest));

        var addresses = new Dictionary<ulong, MicroBundleArtifactAddress>();
        foreach (var identity in manifest.GetArtifactCatalogue())
        {
            if (!identity.HasArtifactIdentity)
                throw new ArgumentException(
                    $"Artifact catalogue entry for MicroBundle {identity.BundleId} must pin a non-empty version and SHA-256 content hash.",
                    nameof(manifest));

            var address = new MicroBundleArtifactAddress(
                identity.BundleId,
                identity.ArtifactVersion,
                identity.ContentHash);
            if (addresses.TryGetValue(identity.BundleId, out var existing))
            {
                if (existing != address)
                    throw new ArgumentException(
                        $"Artifact catalogue contains conflicting immutable identities for MicroBundle {identity.BundleId}.",
                        nameof(manifest));
                throw new ArgumentException(
                    $"Artifact catalogue contains duplicate identity entries for MicroBundle {identity.BundleId}.",
                    nameof(manifest));
            }

            addresses.Add(identity.BundleId, address);
        }

        var hostBundles = new Dictionary<ulong, IMicroBundle>();
        foreach (var bundle in hostOwnedBundles ?? [])
        {
            ArgumentNullException.ThrowIfNull(bundle);
            if (!hostBundles.TryAdd(bundle.Id, bundle))
                throw new ArgumentException(
                    $"Host-owned MicroBundle ID {bundle.Id} was supplied more than once.",
                    nameof(hostOwnedBundles));
        }

        var collisions = hostBundles.Keys.Where(addresses.ContainsKey).ToArray();
        if (collisions.Length > 0)
            throw new ArgumentException(
                $"Host-owned MicroBundle ID {collisions[0]} conflicts with an immutable repository artifact identity.",
                nameof(hostOwnedBundles));

        foreach (var request in manifest.Bundles)
        {
            if (!addresses.TryGetValue(request.BundleId, out var address))
                throw new ArgumentException(
                    $"Composition root MicroBundle {request.BundleId} is missing from the artifact catalogue.",
                    nameof(manifest));
            if (request.HasArtifactIdentity &&
                (request.ArtifactVersion != address.Version ||
                 !string.Equals(request.ContentHash, address.ContentHash, StringComparison.OrdinalIgnoreCase)))
                throw new ArgumentException(
                    $"Composition root MicroBundle {request.BundleId} conflicts with its immutable artifact catalogue identity.",
                    nameof(manifest));
        }

        if (manifest.ResolvedPlan is not null)
        {
            foreach (var bundleId in manifest.ResolvedPlan.LoadOrder)
            {
                if (!addresses.ContainsKey(bundleId) && !hostBundles.ContainsKey(bundleId))
                    throw new InvalidOperationException(
                        $"Resolved load order references MicroBundle {bundleId}, which is absent from both the Experience artifact catalogue and the host-owned capability catalog.");
            }
        }

        _addresses = addresses;
        _hostOwnedBundles = hostBundles;
        _cacheDirectory = Path.GetFullPath(cacheDirectory ?? Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
            "TheSingularityWorkshop",
            "MicroBundleCache"));
        var client = httpClient ?? new HttpClient();
        _repository = new RestMicroBundleRepository(
            repositoryEndpoint,
            new TheSingularityWorkshop.FSM_REST.HttpClientRestTransport(client));
    }

    public async Task PreloadClosureAsync(
        IEnumerable<ulong> rootBundleIds,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(rootBundleIds);

        var pending = new Queue<ulong>(rootBundleIds);
        var visited = new HashSet<ulong>();

        while (pending.Count > 0)
        {
            cancellationToken.ThrowIfCancellationRequested();

            var bundleId = pending.Dequeue();
            if (!visited.Add(bundleId) || _loaded.ContainsKey(bundleId))
                continue;

            if (_hostOwnedBundles.TryGetValue(bundleId, out var hostOwnedBundle))
            {
                _loaded.Add(bundleId, hostOwnedBundle);
                foreach (var dependency in hostOwnedBundle.Dependencies)
                    pending.Enqueue(dependency.BundleId);
                continue;
            }

            if (!_addresses.TryGetValue(bundleId, out var address))
                throw new InvalidOperationException(
                    $"No repository address is registered for MicroBundle {bundleId}.");

            var artifact = await GetArtifactWithCacheAsync(address, cancellationToken);
            if (artifact is null)
                throw new InvalidOperationException(
                    $"MicroBundle artifact {address} was not found in the repository or local cache.");

            var bundle = RepositoryAssemblyMicroBundleMaterializer.Materialize(artifact);
            ArgumentNullException.ThrowIfNull(bundle);

            if (bundle.Id != bundleId)
                throw new InvalidOperationException(
                    $"Materialized artifact {address} produced MicroBundle {bundle.Id}.");
            if (!string.Equals(bundle.Descriptor.Version, address.Version, StringComparison.Ordinal))
                throw new InvalidOperationException(
                    $"Materialized artifact {address} produced version '{bundle.Descriptor.Version}'.");

            _loaded.Add(bundle.Id, bundle);

            foreach (var dependency in bundle.Dependencies)
                pending.Enqueue(dependency.BundleId);
        }
    }

    public async Task<IMicroBundleConfigurationSource> CreateConfigurationSourceAsync(
        ExperienceManifest manifest,
        IMicroBundleConfigurationSource? localOverrides = null,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(manifest);
        var values = new Dictionary<(ulong BundleId, string Version), ReadOnlyMemory<byte>>();

        foreach (var identity in manifest.GetResolvedConfigurationCatalogue())
        {
            if (!identity.HasConfigurationIdentity)
                throw new InvalidOperationException(
                    $"Resolved configuration catalogue entry for MicroBundle {identity.BundleId} must pin bundle version, artifact version, and SHA-256 hash.");

            var address = new MicroBundleArtifactAddress(
                identity.BundleId,
                identity.ConfigurationArtifactVersion,
                identity.ConfigurationContentHash);
            var artifact = await GetArtifactWithCacheAsync(address, cancellationToken);
            byte[] bytes;
            if (artifact is not null)
            {
                bytes = artifact.Content.ToArray();
            }
            else if (localOverrides is not null &&
                     localOverrides.TryGetConfiguration(manifest.RuntimeId, identity.BundleId, identity.BundleVersion, out var localConfiguration))
            {
                // Local sidecars/overrides are accepted as a cache only when their bytes
                // match the immutable identity recorded in the manifest.
                bytes = localConfiguration.ToArray();
                var actualHash = Convert.ToHexString(SHA256.HashData(bytes)).ToLowerInvariant();
                if (!string.Equals(actualHash, identity.ConfigurationContentHash, StringComparison.OrdinalIgnoreCase))
                    throw new InvalidOperationException(
                        $"Local resolved configuration for MicroBundle {identity.BundleId} does not match its published SHA-256 identity.");
            }
            else
            {
                throw new InvalidOperationException(
                    $"Resolved configuration artifact {address} for MicroBundle {identity.BundleId} was not found.");
            }

            if (!values.TryAdd((identity.BundleId, identity.BundleVersion), bytes))
                throw new InvalidOperationException(
                    $"Experience manifest declares resolved configuration more than once for MicroBundle {identity.BundleId}.");
        }

        return new RepositoryConfigurationSource(manifest.RuntimeId, values, localOverrides);
    }

    private sealed class RepositoryConfigurationSource(
        ulong runtimeId,
        IReadOnlyDictionary<(ulong BundleId, string Version), ReadOnlyMemory<byte>> values,
        IMicroBundleConfigurationSource? fallback) : IMicroBundleConfigurationSource
    {
        public bool TryGetConfiguration(
            ulong requestedRuntimeId,
            ulong bundleId,
            string version,
            out ReadOnlyMemory<byte> configuration)
        {
            if (requestedRuntimeId == runtimeId &&
                values.TryGetValue((bundleId, version), out configuration))
                return true;

            if (fallback is not null &&
                fallback.TryGetConfiguration(requestedRuntimeId, bundleId, version, out configuration))
                return true;

            configuration = default;
            return false;
        }
    }

    private async Task<MicroBundleArtifact?> GetArtifactWithCacheAsync(
        MicroBundleArtifactAddress address,
        CancellationToken cancellationToken)
    {
        var cachePath = GetCachePath(address);
        if (File.Exists(cachePath))
        {
            try
            {
                var info = new FileInfo(cachePath);
                if (info.Length <= MaximumCachedArtifactBytes)
                {
                    var bytes = await File.ReadAllBytesAsync(cachePath, cancellationToken);
                    return new MicroBundleArtifact(address, bytes);
                }
            }
            catch (ArgumentException)
            {
                // The cache entry's bytes do not match the immutable content hash.
            }

            try { File.Delete(cachePath); }
            catch (IOException) { /* A failed delete must not make unverified bytes trusted. */ }
            catch (UnauthorizedAccessException) { /* Fall through to repository retrieval. */ }
        }

        var artifact = await _repository.GetAsync(address, cancellationToken);
        if (artifact is null)
            return null;

        await WriteCacheAsync(cachePath, artifact.Content, cancellationToken);
        return artifact;
    }

    private string GetCachePath(MicroBundleArtifactAddress address) =>
        Path.Combine(
            _cacheDirectory,
            address.BundleId.ToString(System.Globalization.CultureInfo.InvariantCulture),
            address.Version,
            $"{address.ContentHash}.artifact");

    private async Task WriteCacheAsync(
        string cachePath,
        ReadOnlyMemory<byte> content,
        CancellationToken cancellationToken)
    {
        if (content.Length > MaximumCachedArtifactBytes)
            throw new InvalidOperationException(
                $"Artifact exceeds the local cache limit of {MaximumCachedArtifactBytes} bytes.");

        var directory = Path.GetDirectoryName(cachePath)
            ?? throw new InvalidOperationException("Artifact cache path has no parent directory.");
        Directory.CreateDirectory(directory);
        var temporaryPath = cachePath + "." + Guid.NewGuid().ToString("N") + ".tmp";
        try
        {
            await File.WriteAllBytesAsync(temporaryPath, content.ToArray(), cancellationToken);
            File.Move(temporaryPath, cachePath, overwrite: true);
        }
        finally
        {
            if (File.Exists(temporaryPath))
                File.Delete(temporaryPath);
        }
    }

    public bool TryResolve(ulong bundleId, out IMicroBundle? bundle) =>
        _loaded.TryGetValue(bundleId, out bundle);

    public bool TryResolve(ulong bundleId, string version, out IMicroBundle? bundle)
    {
        if (!_loaded.TryGetValue(bundleId, out bundle) || bundle is null)
            return false;

        if (string.IsNullOrWhiteSpace(version) ||
            string.Equals(bundle.Descriptor.Version, version, StringComparison.Ordinal))
            return true;

        bundle = null;
        return false;
    }
}
