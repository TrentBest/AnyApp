#if WORKSHOP_USE_REPOSITORY_SOURCES
using System.Security.Cryptography;
using TheSingularityWorkshop.MicroBundleDomain;
using TheSingularityWorkshop.MicroBundleRepository.Core;
using Xunit;

namespace TheSingularityWorkshop.AnyApp.Tests;

public sealed class PortableExperienceStartupCoordinatorTests
{
    [Fact]
    public async Task FirstLaunchFetchesExactPublicationAndCachesItsBytes()
    {
        var manifest = CreateManifest("1.0.0");
        var bytes = manifest.Serialize();
        var address = Address(manifest, bytes);
        var store = new MemoryStore();
        ExperienceArtifactAddress? requested = null;

        var decision = await PortableExperienceStartupCoordinator.ReconcileAsync(
            81, store,
            (_, _) => Task.FromResult<ExperienceArtifactAddress?>(address),
            (selected, _) =>
            {
                requested = selected;
                return Task.FromResult(bytes);
            });

        Assert.False(decision.IsStale);
        Assert.Same(address, requested);
        Assert.Equal(manifest.Serialize(), decision.Manifest!.Serialize());
        Assert.Equal(bytes, store.Snapshot!.ManifestBytes);
        Assert.Equal(address, store.Snapshot.Address);
    }

    [Fact]
    public async Task SamePublicationReusesValidatedCacheWithoutFetching()
    {
        var manifest = CreateManifest("1.0.0");
        var bytes = manifest.Serialize();
        var address = Address(manifest, bytes);
        var store = new MemoryStore();
        await store.SaveAsync(new PortableExperienceStartupSnapshot(address, bytes));

        var decision = await PortableExperienceStartupCoordinator.ReconcileAsync(
            81, store,
            (_, _) => Task.FromResult<ExperienceArtifactAddress?>(address),
            (_, _) => throw new InvalidOperationException("Same immutable publication must reuse the cache."));

        Assert.False(decision.IsStale);
        Assert.Equal(address, decision.Address);
    }

    [Fact]
    public async Task ChangedPublicationFetchesExactNewAddressBeforePromotingCache()
    {
        var oldManifest = CreateManifest("1.0.0");
        var oldBytes = oldManifest.Serialize();
        var oldAddress = Address(oldManifest, oldBytes);
        var currentManifest = CreateManifest("2.0.0");
        var currentBytes = currentManifest.Serialize();
        var currentAddress = Address(currentManifest, currentBytes);
        var store = new MemoryStore();
        await store.SaveAsync(new PortableExperienceStartupSnapshot(oldAddress, oldBytes));
        ExperienceArtifactAddress? requested = null;

        var decision = await PortableExperienceStartupCoordinator.ReconcileAsync(
            81, store,
            (_, _) => Task.FromResult<ExperienceArtifactAddress?>(currentAddress),
            (selected, _) =>
            {
                requested = selected;
                return Task.FromResult(currentBytes);
            });

        Assert.Equal(currentAddress, requested);
        Assert.Equal(currentAddress, store.Snapshot!.Address);
        Assert.Equal("2.0.0", decision.Manifest!.Version);
        Assert.False(decision.IsStale);
    }

    [Fact]
    public async Task CorruptCacheIsRejectedAndNotUsedWhenCatalogUnavailable()
    {
        var manifest = CreateManifest("1.0.0");
        var bytes = manifest.Serialize();
        var address = Address(manifest, bytes);
        var store = new MemoryStore
        {
            Snapshot = new PortableExperienceStartupSnapshot(address, [1, 2, 3])
        };

        var decision = await PortableExperienceStartupCoordinator.ReconcileAsync(
            81, store,
            (_, _) => throw new HttpRequestException("offline"),
            (_, _) => throw new InvalidOperationException("No fetch expected."));

        Assert.True(decision.ShouldBrowse);
        Assert.Null(decision.Manifest);
    }

    [Fact]
    public async Task ConfirmedUnpublicationReturnsBrowseInsteadOfLaunchingCachedManifest()
    {
        var manifest = CreateManifest("1.0.0");
        var bytes = manifest.Serialize();
        var address = Address(manifest, bytes);
        var store = new MemoryStore();
        await store.SaveAsync(new PortableExperienceStartupSnapshot(address, bytes));

        var decision = await PortableExperienceStartupCoordinator.ReconcileAsync(
            81, store,
            (_, _) => Task.FromResult<ExperienceArtifactAddress?>(null),
            (_, _) => throw new InvalidOperationException("No artifact fetch expected."));

        Assert.True(decision.ShouldBrowse);
        Assert.Null(decision.Manifest);
        Assert.Equal(address, store.Snapshot!.Address);
    }

    [Fact]
    public async Task CatalogUnavailableRetainsValidCacheAsStaleNotFresh()
    {
        var manifest = CreateManifest("1.0.0");
        var bytes = manifest.Serialize();
        var address = Address(manifest, bytes);
        var store = new MemoryStore();
        await store.SaveAsync(new PortableExperienceStartupSnapshot(address, bytes));

        var decision = await PortableExperienceStartupCoordinator.ReconcileAsync(
            81, store,
            (_, _) => throw new HttpRequestException("offline"),
            (_, _) => throw new InvalidOperationException("No fetch expected."));

        Assert.True(decision.IsStale);
        Assert.Equal(address, decision.Address);
        Assert.Equal("1.0.0", decision.Manifest!.Version);
    }

    [Fact]
    public async Task MismatchedFetchedBytesDoNotReplaceLastGoodCache()
    {
        var oldManifest = CreateManifest("1.0.0");
        var oldBytes = oldManifest.Serialize();
        var oldAddress = Address(oldManifest, oldBytes);
        var currentManifest = CreateManifest("2.0.0");
        var currentAddress = new ExperienceArtifactAddress(81, "2.0.0", new string('f', 64));
        var store = new MemoryStore();
        await store.SaveAsync(new PortableExperienceStartupSnapshot(oldAddress, oldBytes));

        var decision = await PortableExperienceStartupCoordinator.ReconcileAsync(
            81, store,
            (_, _) => Task.FromResult<ExperienceArtifactAddress?>(currentAddress),
            (_, _) => Task.FromResult(currentManifest.Serialize()));

        Assert.True(decision.IsStale);
        Assert.Equal(oldAddress, store.Snapshot!.Address);
        Assert.Equal("1.0.0", decision.Manifest!.Version);
    }

    private static PortableExperienceManifest CreateManifest(string version) =>
        PortableExperienceManifest.Create(81, version, 8100,
        [
            new PortableMicroBundleReference(
                "workshop:capability/root", "1.0.0", new string('a', 64))
        ]);

    private static ExperienceArtifactAddress Address(PortableExperienceManifest manifest, byte[] bytes) =>
        new(manifest.ExperienceId, manifest.Version,
            Convert.ToHexString(SHA256.HashData(bytes)).ToLowerInvariant());

    private sealed class MemoryStore : IPortableExperienceStartupStore
    {
        public PortableExperienceStartupSnapshot? Snapshot { get; set; }

        public Task<PortableExperienceStartupSnapshot?> LoadAsync(
            ulong experienceId, CancellationToken cancellationToken = default) =>
            Task.FromResult(Snapshot?.Address.ExperienceId == experienceId ? Snapshot : null);

        public Task SaveAsync(
            PortableExperienceStartupSnapshot snapshot, CancellationToken cancellationToken = default)
        {
            Snapshot = new PortableExperienceStartupSnapshot(snapshot.Address, snapshot.ManifestBytes.ToArray());
            return Task.CompletedTask;
        }
    }
}
#endif
