using System.IO;
using System.Net;
using System.Net.Http;
using System.Text;
using TheSingularityWorkshop.Experiences.Contracts;

namespace TheSingularityWorkshop.AnyApp;

/// <summary>
/// Reads public Experiences source documents from one exact Git commit using GitHub's raw-content
/// endpoint. The caller owns the HttpClient and remains responsible for authorization before
/// exposing the resulting catalog to a user or model.
/// </summary>
public sealed class GitHubRawAuthoredContentRevisionReader : IAuthoredContentRevisionReader
{
    private const int MaximumContentBytes = 1_048_576;
    private const string RepositoryOwner = "TrentBest";
    private const string RepositoryName = "TheSingularityWorkshop.Experiences";
    private static readonly UTF8Encoding StrictUtf8 = new(false, true);
    private readonly HttpClient _httpClient;

    public GitHubRawAuthoredContentRevisionReader(HttpClient httpClient)
    {
        ArgumentNullException.ThrowIfNull(httpClient);
        _httpClient = httpClient;
    }

    public async ValueTask<string?> ReadAsync(
        string sourcePath,
        string sourceRevision,
        CancellationToken cancellationToken = default)
    {
        var encodedPath = ValidateAndEncodePath(sourcePath);
        ValidateCommitRevision(sourceRevision);

        using var request = new HttpRequestMessage(
            HttpMethod.Get,
            $"https://raw.githubusercontent.com/{RepositoryOwner}/{RepositoryName}/{sourceRevision}/{encodedPath}");
        request.Headers.Accept.ParseAdd("text/plain");

        using var response = await _httpClient.SendAsync(
            request,
            HttpCompletionOption.ResponseHeadersRead,
            cancellationToken).ConfigureAwait(false);

        if (response.StatusCode == HttpStatusCode.NotFound)
            return null;

        response.EnsureSuccessStatusCode();

        if (response.Content.Headers.ContentLength is > MaximumContentBytes)
            throw new InvalidDataException(
                $"Authored source '{sourcePath}' exceeds the {MaximumContentBytes}-byte retrieval limit.");

        await using var source = await response.Content.ReadAsStreamAsync(cancellationToken)
            .ConfigureAwait(false);
        using var content = new MemoryStream();
        var buffer = new byte[81920];
        while (true)
        {
            var bytesRead = await source.ReadAsync(buffer.AsMemory(), cancellationToken)
                .ConfigureAwait(false);
            if (bytesRead == 0)
                break;

            if (content.Length + bytesRead > MaximumContentBytes)
                throw new InvalidDataException(
                    $"Authored source '{sourcePath}' exceeds the {MaximumContentBytes}-byte retrieval limit.");

            content.Write(buffer, 0, bytesRead);
        }

        return StrictUtf8.GetString(content.GetBuffer(), 0, checked((int)content.Length));
    }

    private static void ValidateCommitRevision(string sourceRevision)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(sourceRevision);
        if (sourceRevision.Length != 40 || sourceRevision.Any(character => !Uri.IsHexDigit(character)))
            throw new ArgumentException(
                "Authored source revisions must be exact 40-character Git commit SHAs.",
                nameof(sourceRevision));
    }

    private static string ValidateAndEncodePath(string sourcePath)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(sourcePath);
        if (sourcePath.StartsWith("/", StringComparison.Ordinal) ||
            sourcePath.Contains('\\') ||
            sourcePath.Contains('?') ||
            sourcePath.Contains('#'))
        {
            throw new ArgumentException("Authored source paths must be safe repository-relative paths.", nameof(sourcePath));
        }

        var segments = sourcePath.Split('/');
        if (segments.Any(segment =>
                segment.Length == 0 ||
                segment is "." or ".." ||
                segment.Any(char.IsControl)))
        {
            throw new ArgumentException("Authored source paths must not contain empty, dot, or control-character segments.", nameof(sourcePath));
        }

        return string.Join("/", segments.Select(Uri.EscapeDataString));
    }
}
