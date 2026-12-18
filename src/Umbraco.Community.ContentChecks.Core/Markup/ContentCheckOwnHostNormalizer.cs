namespace Umbraco.Community.ContentChecks.Core.Markup;

/// <summary>
/// Turns an absolute (<c>https://host/path</c>) or protocol-relative (<c>//host/path</c>) address on
/// one of the site's own hosts into its path and query, so it matches the relative form the rest of
/// attribution compares in. Addresses to other hosts, and anything already relative, are left alone.
/// Built once per run from a small host set.
/// </summary>
internal sealed class ContentCheckOwnHostNormalizer
{
    private readonly HashSet<string> _hosts;

    private ContentCheckOwnHostNormalizer(HashSet<string> hosts) => _hosts = hosts;

    /// <summary>
    /// Gets a normaliser with no own hosts, which changes nothing.
    /// </summary>
    public static ContentCheckOwnHostNormalizer None { get; } = new([]);

    /// <summary>
    /// Builds a normaliser for a run.
    /// </summary>
    /// <param name="domainNames">The domain names assigned in Umbraco to the page's root, as stored
    /// (<c>host</c>, <c>host/segment</c>, or with a scheme and port).</param>
    /// <param name="pageUrl">The URL the page was fetched from, or <c>null</c>.</param>
    /// <returns>The normaliser.</returns>
    public static ContentCheckOwnHostNormalizer Create(IEnumerable<string> domainNames, string? pageUrl)
    {
        var hosts = new HashSet<string>(StringComparer.Ordinal);
        foreach (var name in domainNames.Append(pageUrl ?? string.Empty))
        {
            var authority = ReadAuthority(name, allowBareDomain: true);
            if (authority is not null && HostKey(authority) is { } key)
            {
                hosts.Add(key);
            }
        }

        return hosts.Count == 0 ? None : new ContentCheckOwnHostNormalizer(hosts);
    }

    /// <summary>
    /// Normalises an address.
    /// </summary>
    /// <param name="url">The address, entities already decoded and trimmed.</param>
    /// <returns>Its path, query and fragment when it is absolute or protocol-relative on an own host; otherwise <paramref name="url"/> unchanged.</returns>
    public string Normalize(string url)
    {
        if (_hosts.Count == 0 || ReadAuthority(url, allowBareDomain: false) is not { } authority || HostKey(authority) is not { } key || !_hosts.Contains(key))
        {
            return url;
        }

        var rest = url[(url.IndexOf("//", StringComparison.Ordinal) + 2 + authority.Length)..];
        return rest.Length == 0 || rest[0] is '?' or '#' ? "/" + rest : rest;
    }

    // The authority of "http(s)://auth/..." or "//auth/...", or of a stored domain name; null for anything else.
    private static string? ReadAuthority(string value, bool allowBareDomain)
    {
        value = value.Trim();
        int start;
        if (value.StartsWith("//", StringComparison.Ordinal))
        {
            start = 2;
        }
        else if (value.StartsWith("http://", StringComparison.OrdinalIgnoreCase) || value.StartsWith("https://", StringComparison.OrdinalIgnoreCase))
        {
            start = value.IndexOf("//", StringComparison.Ordinal) + 2;
        }
        else if (!allowBareDomain || value.Contains("://", StringComparison.Ordinal) || value.StartsWith('/'))
        {
            return null;
        }
        else
        {
            start = 0; // a stored domain name such as "mysite.com/en"
        }

        var end = value.IndexOfAny(['/', '?', '#'], start);
        var authority = end < 0 ? value[start..] : value[start..end];
        return authority.Length > 0 ? authority : null;
    }

    // Lower-case host, plus the port unless it is a default one.
    private static string? HostKey(string authority)
    {
        if (!Uri.TryCreate("http://" + authority, UriKind.Absolute, out var uri) || uri.Host.Length == 0)
        {
            return null;
        }

        return uri.Port is 80 or 443 ? uri.Host : $"{uri.Host}:{uri.Port}";
    }
}
