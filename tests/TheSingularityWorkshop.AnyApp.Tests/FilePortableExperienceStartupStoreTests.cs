#if WORKSHOP_USE_REPOSITORY_SOURCES
using System.Security.Cryptography;
using TheSingularityWorkshop.MicroBundleDomain;
using TheSingularityWorkshop.MicroBundleRepository.Core;
using Xunit;

namespace TheSingularityWorkshop.AnyApp.Tests;

public sealed class FilePortableExperienceStartupStoreTests
{
    [Fact]
    public async Task SaveAndLoad_RoundTripsAddressAndExactManifestBytesAsOneGeneration()
    {
        var root = Path.Combine(Path.GetTempPath(), "AnyAppPortableStartup", Guid.NewGuid().ToString("N"));
        try
        {
            var store = new FilePortableExperienceStartupStore(root);
            var manifest = PortableExperienceManifest.Create(81, "1.0.0", 8100,
            [
                new PortableMicroBundleReference(
                    "workshop:capability/root", "1.0.0", new string('a', 64))
            ]);
            var bytes = manifest.Serialize();
            var address = new ExperienceArtifactAddress(
                81, "1.0.0",
                Convert.ToHexString(SHA256.HashData(bytes)).ToLowerInvariant());

            await store.SaveAsync(new PortableExperienceStartupSnapshot(address, bytes));
            var loaded = await store.LoadAsync(81);

            Assert.NotNull(loaded);
            Assert.Equal(address, loaded.Address);
            Assert.Equal(bytes, loaded.ManifestBytes);
            Assert.Null(await store.LoadAsync(82));
        }
        finally
        {
            if (Directory.Exists(root))
                Directory.Delete(root, recursive: true);
        }
    }

    [Fact]
    public async Task LoadRejectsTornOrMismatchedEnvelope()
    {
        var root = Path.Combine(Path.GetTempPath(), "AnyAppPortableStartup", Guid.NewGuid().ToString("N"));
        try
        {
            Directory.CreateDirectory(root);
            await File.WriteAllTextAsync(
                Path.Combine(root, "experience-81.portable-startup.json"),
                """{"schemaVersion":1,"experienceId":82,"version":"1.0.0","contentHash":"aaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaa","manifestBytesBase64":"AA=="}""");

            var store = new FilePortableExperienceStartupStore(root);
            await Assert.ThrowsAsync<InvalidDataException>(() => store.LoadAsync(81));
        }
        finally
        {
            if (Directory.Exists(root))
                Directory.Delete(root, recursive: true);
        }
    }
}
#endif
