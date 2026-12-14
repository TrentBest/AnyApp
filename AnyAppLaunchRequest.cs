namespace TheSingularityWorkshop.AnyApp;

public sealed record AnyAppLaunchRequest(
    ulong ExperienceId,
    string Version,
    string ContentHash,
    string LaunchToken)
{
    public static AnyAppLaunchRequest? TryParse(string? value)
    {
        if (string.IsNullOrWhiteSpace(value) ||
            !Uri.TryCreate(value, UriKind.Absolute, out var uri) ||
            !string.Equals(uri.Scheme, "anyapp", StringComparison.OrdinalIgnoreCase) ||
            !string.Equals(uri.Host, "experience", StringComparison.OrdinalIgnoreCase) ||
            !string.IsNullOrEmpty(uri.UserInfo) ||
            uri.Port != -1 ||
            !string.IsNullOrEmpty(uri.Fragment))
        {
            return null;
        }

        // Require one canonical authority/path shape. Empty or extra path segments
        // are not normalized away because this URI is a host launch request.
        var segments = uri.AbsolutePath.Split('/');
        if (segments.Length != 4 ||
            segments[0].Length != 0 ||
            !ulong.TryParse(segments[1], out var experienceId) ||
            experienceId == 0)
        {
            return null;
        }

        string version;
        string contentHash;
        try
        {
            version = Uri.UnescapeDataString(segments[2]);
            contentHash = Uri.UnescapeDataString(segments[3]);
        }
        catch (UriFormatException)
        {
            return null;
        }

        if (!IsSafePathValue(version) || !IsSafePathValue(contentHash))
            return null;

        var token = GetUniqueQueryValue(uri, "token");
        return string.IsNullOrWhiteSpace(token) || token.Any(char.IsControl)
            ? null
            : new AnyAppLaunchRequest(experienceId, version, contentHash, token);
    }

    private static bool IsSafePathValue(string value) =>
        !string.IsNullOrWhiteSpace(value) &&
        !value.Contains('/') &&
        !value.Contains('\\') &&
        !value.Any(char.IsControl);

    private static string? GetUniqueQueryValue(Uri uri, string name)
    {
        var query = uri.Query.TrimStart('?');
        if (query.Length == 0)
            return null;

        // The launch contract has exactly one query field: the session token.
        // Reject unknown, empty, malformed, or repeated fields rather than
        // interpreting an ambiguous credential-bearing URL.
        var pairs = query.Split('&');
        if (pairs.Length != 1)
            return null;

        var separator = pairs[0].IndexOf('=');
        if (separator <= 0)
            return null;

        try
        {
            var key = Uri.UnescapeDataString(pairs[0][..separator]);
            if (!string.Equals(key, name, StringComparison.OrdinalIgnoreCase))
                return null;

            return Uri.UnescapeDataString(pairs[0][(separator + 1)..]);
        }
        catch (UriFormatException)
        {
            return null;
        }
    }
}
