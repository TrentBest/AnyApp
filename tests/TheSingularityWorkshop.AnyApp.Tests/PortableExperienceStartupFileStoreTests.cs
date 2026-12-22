#if WORKSHOP_USE_REPOSITORY_SOURCES
using System.Security.Cryptography;
using TheSingularityWorkshop.MicroBundleRepository.Core;
using Xunit;

namespace TheSingularityWorkshop.AnyApp.Tests;

public sealed class PortableExperienceStartupFileStoreTests
{
    [Fact]
    public async Task SaveAndLoad_PromoteAddressAndManifestAsOneGeneration()
    {
        var root = CreateRoot();
        try
        {
            var store = new PortableExperienceStartupFileStore(root);
            var firstBytes = "first-manifest"u8.ToArray();
            var firstAddress = Address(81, "1.0.0", firstBytes);
            await store.SaveAsync(new PortableExperienceStartupSnapshot(firstAddress, firstBytes));

            var secondBytes = "second-manifest"u8.ToArray();
            var secondAddress = Address(81, "2.0.0", secondBytes);
            await store.SaveAsync(new PortableExperienceStartupSnapshot(secondAddress, secondBytes));

            var loaded = await store.LoadAsync(81);
            Assert.NotNull(loaded);
            Assert.Equal(secondAddress, loaded.Address);
            Assert.Equal(secondBytes, loaded.ManifestBytes);
            Assert.NotEqual(firstAddress, loaded.Address);
        }
        finally
        {
            DeleteRoot(root);
        }
    }

    [Fact]
    public async Task DifferentExperiencesKeepIndependentActiveGenerations()
    {
        var root = CreateRoot();
        try
        {
            var store = new PortableExperienceStartupFileStore(root);
            var firstBytes = "experience-81"u8.ToArray();
            var secondBytes = "experience-82"u8.ToArray();
            var firstAddress = Address(81, "1.0.0", firstBytes);
            var secondAddress = Address(82, "3.0.0", secondBytes);

            await store.SaveAsync(new PortableExperienceStartupSnapshot(firstAddress, firstBytes));
            await store.SaveAsync(new PortableExperienceStartupSnapshot(secondAddress, secondBytes));

            var first = await store.LoadAsync(81);
            var second = await store.LoadAsync(82);
            Assert.Equal(firstAddress, first!.Address);
            Assert.Equal(firstBytes, first.ManifestBytes);
            Assert.Equal(secondAddress, second!.Address);
            Assert.Equal(secondBytes, second.ManifestBytes);
        }
        finally
        {
            DeleteRoot(root);
        }
    }

    [Fact]
    public async Task Load_ReturnsNullWhenNoGenerationExistsForRequestedExperience()
    {
        var root = CreateRoot();
        try
        {
            var store = new PortableExperienceStartupFileStore(root);
            var bytes = "manifest"u8.ToArray();
            await store.SaveAsync(new PortableExperienceStartupSnapshot(Address(81, "1.0.0", bytes), bytes));

            Assert.Null(await store.LoadAsync(82));
        }
        finally
        {
            DeleteRoot(root);
        }
    }

    [Fact]
    public async Task Load_FailsClosedWhenActiveGenerationIsIncomplete()
    {
        var root = CreateRoot();
        try
        {
            var experienceRoot = Path.Combine(root, "experiences", "81");
            Directory.CreateDirectory(experienceRoot);
            await File.WriteAllTextAsync(
                Path.Combine(experienceRoot, "active-generation.txt"),
                Guid.NewGuid().ToString("N"));
            var store = new PortableExperienceStartupFileStore(root);

            await Assert.ThrowsAsync<InvalidDataException>(() => store.LoadAsync(81));
        }
        finally
        {
            DeleteRoot(root);
        }
    }

    [Fact]
    public async Task CancelledSaveDoesNotReplacePreviouslyPromotedGeneration()
    {
        var root = CreateRoot();
        try
        {
            var store = new PortableExperienceStartupFileStore(root);
            var originalBytes = "original"u8.ToArray();
            var originalAddress = Address(81, "1.0.0", originalBytes);
            await store.SaveAsync(new PortableExperienceStartupSnapshot(originalAddress, originalBytes));
            var pointerPath = Path.Combine(root, "experiences", "81", "active-generation.txt");
            var originalPointer = await File.ReadAllTextAsync(pointerPath);

            using var cancellation = new CancellationTokenSource();
            cancellation.Cancel();
            var replacementBytes = "replacement"u8.ToArray();
            await Assert.ThrowsAnyAsync<OperationCanceledException>(() =>
                store.SaveAsync(new PortableExperienceStartupSnapshot(
                    Address(81, "2.0.0", replacementBytes), replacementBytes), cancellation.Token));

            Assert.Equal(originalPointer, await File.ReadAllTextAsync(pointerPath));
            var loaded = await store.LoadAsync(81);
            Assert.Equal(originalAddress, loaded!.Address);
            Assert.Equal(originalBytes, loaded.ManifestBytes);
        }
        finally
        {
            DeleteRoot(root);
        }
    }

    private static ExperienceArtifactAddress Address(ulong id, string version, byte[] bytes) =>
        new(id, version, Convert.ToHexString(SHA256.HashData(bytes)).ToLowerInvariant());

    private static string CreateRoot() =>
        Path.Combine(Path.GetTempPath(), "AnyApp-PortableExperienceStartupFileStoreTests", Guid.NewGuid().ToString("N"));

    private static void DeleteRoot(string root)
    {
        if (Directory.Exists(root))
            Directory.Delete(root, recursive: true);
    }
}
#endif
