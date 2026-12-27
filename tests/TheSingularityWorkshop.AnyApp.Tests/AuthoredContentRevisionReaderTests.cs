using System.Net;
using System.Text;
using TheSingularityWorkshop.Experiences.Contracts;
using Xunit;

namespace TheSingularityWorkshop.AnyApp.Tests;

public sealed class AuthoredContentRevisionReaderTests
{
    private const string Revision = "abcdef0123456789abcdef0123456789abcdef01";

    [Fact]
    public async Task ReadAsyncRequestsTheExactCommitAndRepositoryRelativePath()
    {
        Uri? requestedUri = null;
        using var reader = CreateReader((request, _) =>
        {
            requestedUri = request.RequestUri;
            return Task.FromResult(TextResponse(HttpStatusCode.OK, "# Domino Studio"));
        });

        var content = await reader.ReadAsync(
            "experiences/DominoStudio/README.md",
            Revision);

        Assert.Equal("# Domino Studio", content);
        Assert.Equal(
            $"https://raw.githubusercontent.com/TrentBest/TheSingularityWorkshop.Experiences/{Revision}/experiences/DominoStudio/README.md",
            requestedUri?.AbsoluteUri);
    }


    [Fact]
    public async Task ConcreteGitHubReaderLoadsCuratedCorpusForBoundedSearchAndExactRetrieval()
    {
        var files = new Dictionary<string, string>(StringComparer.Ordinal)
        {
            ["experiences/EXPERIENCE_DIRECTORY.md"] = "# Exhibit Directory\\n\\nExplore the exhibits.",
            ["experiences/SingularityExploratorium/README.md"] = "# Singularity Exploratorium\\n\\nWonder first.",
            ["experiences/DominoStudio/README.md"] = "# Domino Studio\\n\\nExplore discrete causality.",
            ["experiences/MarbleRun/README.md"] = "# Marble Run\\n\\nExplore gravity, ramps, tracks, and collisions."
        };
        using var reader = CreateReader((request, _) =>
        {
            var marker = $"/{Revision}/";
            var requestPath = request.RequestUri!.AbsolutePath;
            var markerIndex = requestPath.IndexOf(marker, StringComparison.Ordinal);
            Assert.True(markerIndex >= 0, "Every request must pin the exact commit SHA.");
            var sourcePath = Uri.UnescapeDataString(requestPath[(markerIndex + marker.Length)..]);
            return Task.FromResult(files.TryGetValue(sourcePath, out var content)
                ? TextResponse(HttpStatusCode.OK, content)
                : new HttpResponseMessage(HttpStatusCode.NotFound));
        });

        var source = CuratedAuthoredContentSource.CreateExploratorium(Revision);
        var catalog = await source.LoadAsync(reader);
        var page = catalog.Search(new AuthoredContentSearchRequest("gravity"));

        var hit = Assert.Single(page.Items);
        Assert.Equal("exploratorium.marble-run", hit.ContentId);
        Assert.Equal(Revision, hit.SourceRevision);

        var retrieved = catalog.Retrieve(hit.ContentId, hit.SourceRevision);
        Assert.Equal(AuthoredContentRetrievalStatus.Found, retrieved.Status);
        Assert.Equal(
            "# Marble Run\\n\\nExplore gravity, ramps, tracks, and collisions.",
            retrieved.Content);
    }

    [Fact]
    public async Task ReadAsyncReturnsNullWhenExactRevisionDoesNotContainThePath()
    {
        using var reader = CreateReader((_, _) =>
            Task.FromResult(new HttpResponseMessage(HttpStatusCode.NotFound)));

        Assert.Null(await reader.ReadAsync("experiences/missing.md", Revision));
    }

    [Fact]
    public async Task ReadAsyncRejectsUnsafePathsAndMalformedRevisionsBeforeNetworkAccess()
    {
        using var reader = CreateReader((_, _) =>
            throw new InvalidOperationException("The request must not reach the network."));

        await Assert.ThrowsAsync<ArgumentException>(
            () => reader.ReadAsync("../secrets.txt", Revision).AsTask());
        await Assert.ThrowsAsync<ArgumentException>(
            () => reader.ReadAsync("/absolute/path.md", Revision).AsTask());
        await Assert.ThrowsAsync<ArgumentException>(
            () => reader.ReadAsync("experiences\\..\\secrets.md", Revision).AsTask());
        await Assert.ThrowsAsync<ArgumentException>(
            () => reader.ReadAsync("experiences/README.md", "development").AsTask());
    }

    [Fact]
    public async Task ReadAsyncRejectsContentLargerThanTheCatalogLimit()
    {
        using var reader = CreateReader((_, _) =>
            Task.FromResult(new HttpResponseMessage(HttpStatusCode.OK)
            {
                Content = new StringContent(new string('x', 1_048_577), Encoding.UTF8, "text/plain")
            }));

        await Assert.ThrowsAsync<InvalidDataException>(
            () => reader.ReadAsync("experiences/large.md", Revision).AsTask());
    }

    [Fact]
    public async Task ReadAsyncRejectsInvalidUtf8InsteadOfSilentlyReplacingBytes()
    {
        using var reader = CreateReader((_, _) =>
            Task.FromResult(new HttpResponseMessage(HttpStatusCode.OK)
            {
                Content = new ByteArrayContent([0xff, 0xfe, 0xfd])
            }));

        await Assert.ThrowsAsync<DecoderFallbackException>(
            () => reader.ReadAsync("experiences/invalid-utf8.md", Revision).AsTask());
    }

    [Fact]
    public async Task ReadAsyncPropagatesHttpFailuresAndCancellation()
    {
        using var failedReader = CreateReader((_, _) =>
            Task.FromResult(new HttpResponseMessage(HttpStatusCode.ServiceUnavailable)));

        await Assert.ThrowsAsync<HttpRequestException>(
            () => failedReader.ReadAsync("experiences/README.md", Revision).AsTask());

        using var cancellation = new CancellationTokenSource();
        cancellation.Cancel();
        using var cancelledReader = CreateReader((_, token) =>
            Task.FromCanceled<HttpResponseMessage>(token));

        await Assert.ThrowsAnyAsync<OperationCanceledException>(
            () => cancelledReader.ReadAsync("experiences/README.md", Revision, cancellation.Token).AsTask());
    }

    private static TestReader CreateReader(
        Func<HttpRequestMessage, CancellationToken, Task<HttpResponseMessage>> sendAsync) =>
        new(new HttpClient(new StubHandler(sendAsync)));

    private static HttpResponseMessage TextResponse(HttpStatusCode statusCode, string content) =>
        new(statusCode)
        {
            Content = new StringContent(content, Encoding.UTF8, "text/plain")
        };

    private sealed class TestReader(HttpClient httpClient) : TheSingularityWorkshop.Experiences.Contracts.IAuthoredContentRevisionReader, IDisposable
    {
        private readonly GitHubRawAuthoredContentRevisionReader _reader = new(httpClient);

        public ValueTask<string?> ReadAsync(
            string sourcePath,
            string sourceRevision,
            CancellationToken cancellationToken = default) =>
            _reader.ReadAsync(sourcePath, sourceRevision, cancellationToken);

        public void Dispose() => httpClient.Dispose();
    }

    private sealed class StubHandler(
        Func<HttpRequestMessage, CancellationToken, Task<HttpResponseMessage>> sendAsync) : HttpMessageHandler
    {
        protected override Task<HttpResponseMessage> SendAsync(
            HttpRequestMessage request,
            CancellationToken cancellationToken) =>
            sendAsync(request, cancellationToken);
    }
}
