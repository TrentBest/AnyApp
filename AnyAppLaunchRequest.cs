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
            !string.Equals(uri.Host, "experience", StringComparison.OrdinalIgnoreCase))
        {
            return null;
        }

        var segments = uri.AbsolutePath
            .Split('/', StringSplitOptions.RemoveEmptyEntries);

        if (segments.Length != 3 ||
            !ulong.TryParse(segments[0], out var experienceId) ||
            experienceId == 0)
        {
            return null;
        }

        string version;
        string contentHash;
        try
        {
            version = Uri.UnescapeDataString(segments[1]);
            contentHash = Uri.UnescapeDataString(segments[2]);
        }
        catch (UriFormatException)
        {
            return null;
        }

        if (string.IsNullOrWhiteSpace(version) ||
            string.IsNullOrWhiteSpace(contentHash))
        {
            return null;
        }

        var token = GetUniqueQueryValue(uri, "token");

        return string.IsNullOrWhiteSpace(token)
            ? null
            : new AnyAppLaunchRequest(
                experienceId,
                version,
                contentHash,
                token);
    }

    private static string? GetUniqueQueryValue(Uri uri, string name)
    {
        var query = uri.Query.TrimStart('?');
        string? value = null;
        var found = false;

        foreach (var pair in query.Split('&', StringSplitOptions.RemoveEmptyEntries))
        {
            var separator = pair.IndexOf('=');
            if (separator <= 0)
                continue;

            string key;
            string candidate;
            try
            {
                key = Uri.UnescapeDataString(pair[..separator]);
                if (!string.Equals(key, name, StringComparison.OrdinalIgnoreCase))
                    continue;

                candidate = Uri.UnescapeDataString(pair[(separator + 1)..]);
            }
            catch (UriFormatException)
            {
                return null;
            }

            // A launch credential must have one unambiguous value.
            if (found)
                return null;

            found = true;
            value = candidate;
        }

        return value;
    }
}
