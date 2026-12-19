#if WORKSHOP_USE_REPOSITORY_SOURCES
using System.Net;
using System.Text;
using System.Text.Json;
using TheSingularityWorkshop.MicroBundleDomain;
using Xunit;

namespace TheSingularityWorkshop.AnyApp.Tests;

public sealed class PortableExperienceRepositoryClientTests
{
    [Fact]
    public async Task StorePublishAndReadPublished_KeepArtifactAndPointerOperationsSeparate()
    {
        var handler = new ExperienceRepositoryHandler();
        using var http = new HttpClient(handler);
        using var repository = new PortableExperienceRepositoryClient(
            new Uri("https://repository.example/"), httpClient: http);
        var experience = PortableExperienceManifest.Create(
            81,
            "1.2.0",
            8100,
            [new PortableMicroBundleReference(
                "workshop:capability/root",
                "1.0.0",
                new string('a', 64))]);

        var address = await repository.StoreAsync(experience);

        Assert.Equal(1, handler.ArtifactWrites);
        Assert.Equal(0, handler.PublicationWrites);
        Assert.Null(await repository.GetPublishedAddressAsync(81));

        await repository.PublishAsync(address);
        var loaded = await repository.ReadPublishedAsync(81);

        Assert.Equal(1, handler.PublicationWrites);
        Assert.NotNull(loaded);
        Assert.Equal(experience.Serialize(), loaded.Serialize());
        Assert.Equal(address, await repository.GetPublishedAddressAsync(81));

        await repository.UnpublishAsync(81);
        Assert.Null(await repository.GetPublishedAddressAsync(81));
        Assert.Equal(1, handler.PublicationDeletes);
    }

    [Fact]
    public async Task PublishAsyncRejectsArtifactWhoseDocumentIdentityDoesNotMatchAddress()
    {
        var handler = new ExperienceRepositoryHandler();
        using var http = new HttpClient(handler);
        using var repository = new PortableExperienceRepositoryClient(
            new Uri("https://repository.example/"), httpClient: http);
        var experience = PortableExperienceManifest.Create(
            81,
            "1.2.0",
            8100,
            [new PortableMicroBundleReference(
                "workshop:capability/root",
                "1.0.0",
                new string('a', 64))]);
        var content = experience.Serialize();
        var address = new TheSingularityWorkshop.MicroBundleRepository.Core.ExperienceArtifactAddress(
            82,
            "1.2.0",
            Convert.ToHexString(System.Security.Cryptography.SHA256.HashData(content)).ToLowerInvariant());
        handler.SeedArtifact(address, content);

        await Assert.ThrowsAsync<InvalidDataException>(() => repository.PublishAsync(address));
        Assert.Equal(0, handler.PublicationWrites);
    }

    private sealed class ExperienceRepositoryHandler : HttpMessageHandler
    {
        private readonly Dictionary<string, (ulong ExperienceId, string Version, string ContentHash, string ContentBase64)> _artifacts = new();
        private readonly Dictionary<ulong, (string Version, string ContentHash)> _publications = new();

        public int ArtifactWrites { get; private set; }
        public int PublicationWrites { get; private set; }
        public int PublicationDeletes { get; private set; }

        public void SeedArtifact(
            TheSingularityWorkshop.MicroBundleRepository.Core.ExperienceArtifactAddress address,
            byte[] content)
        {
            _artifacts[ArtifactPath(address)] = (
                address.ExperienceId,
                address.Version,
                address.ContentHash,
                Convert.ToBase64String(content));
        }

        protected override async Task<HttpResponseMessage> SendAsync(
            HttpRequestMessage request,
            CancellationToken cancellationToken)
        {
            var path = request.RequestUri!.AbsolutePath;
            if (request.Method == HttpMethod.Delete && path.EndsWith("/publication", StringComparison.Ordinal))
            {
                var id = ulong.Parse(path.Split('/')[3], System.Globalization.CultureInfo.InvariantCulture);
                _publications.Remove(id);
                PublicationDeletes++;
                return new HttpResponseMessage(HttpStatusCode.NoContent);
            }

            if (request.Method == HttpMethod.Put && path.EndsWith("/publication", StringComparison.Ordinal))
            {
                var id = ulong.Parse(path.Split('/')[3], System.Globalization.CultureInfo.InvariantCulture);
                using var document = JsonDocument.Parse(await request.Content!.ReadAsStringAsync(cancellationToken));
                var root = document.RootElement;
                _publications[id] = (root.GetProperty("version").GetString()!, root.GetProperty("contentHash").GetString()!);
                PublicationWrites++;
                return new HttpResponseMessage(HttpStatusCode.NoContent);
            }

            if (request.Method == HttpMethod.Get && path.EndsWith("/publication", StringComparison.Ordinal))
            {
                var id = ulong.Parse(path.Split('/')[3], System.Globalization.CultureInfo.InvariantCulture);
                if (!_publications.TryGetValue(id, out var publication))
                    return new HttpResponseMessage(HttpStatusCode.NotFound);
                return Json(new
                {
                    experienceId = id,
                    version = publication.Version,
                    contentHash = publication.ContentHash
                });
            }

            if (request.Method == HttpMethod.Put && path.Contains("/api/experiences/", StringComparison.Ordinal))
            {
                using var document = JsonDocument.Parse(await request.Content!.ReadAsStringAsync(cancellationToken));
                var root = document.RootElement;
                var id = root.GetProperty("experienceId").GetUInt64();
                var version = root.GetProperty("version").GetString()!;
                var hash = root.GetProperty("contentHash").GetString()!;
                var contentBase64 = root.GetProperty("contentBase64").GetString()!;
                _artifacts[$"/api/experiences/{id}/{version}/{hash}"] = (id, version, hash, contentBase64);
                ArtifactWrites++;
                return new HttpResponseMessage(HttpStatusCode.NoContent);
            }

            if (request.Method == HttpMethod.Get && _artifacts.TryGetValue(path, out var artifact))
                return Json(new
                {
                    experienceId = artifact.ExperienceId,
                    version = artifact.Version,
                    contentHash = artifact.ContentHash,
                    contentBase64 = artifact.ContentBase64
                });

            return new HttpResponseMessage(HttpStatusCode.NotFound);
        }

        private static string ArtifactPath(
            TheSingularityWorkshop.MicroBundleRepository.Core.ExperienceArtifactAddress address) =>
            $"/api/experiences/{address.ExperienceId}/{address.Version}/{address.ContentHash}";

        private static HttpResponseMessage Json<T>(T value) =>
            new(HttpStatusCode.OK)
            {
                Content = new StringContent(JsonSerializer.Serialize(value), Encoding.UTF8, "application/json")
            };
    }
}
#endif
