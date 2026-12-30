namespace Bfs.Iop.MetricsV2.Business.Extensions;

public static class StringExtensions
{
    // I14Y publishes HTTPS links while older RDF exports use the HTTP authority URI.
    internal static string? EuAuthorityCode(this string value, string httpBase)
    {
        var uri = value.Trim();
        if (uri.StartsWith("https://", StringComparison.OrdinalIgnoreCase))
        {
            uri = "http://" + uri["https://".Length..];
        }

        if (!uri.StartsWith(httpBase, StringComparison.OrdinalIgnoreCase))
        {
            return null;
        }

        var code = uri[httpBase.Length..].TrimEnd('/');
        return code.Length > 0 && !code.AsSpan().ContainsAny('/', '?', '#') && !code.Any(char.IsWhiteSpace)
            ? code : null;
    }

    public static bool IsValidHttpUrl(this string? value) =>
        value is not null
        && Uri.TryCreate(value, UriKind.Absolute, out var uri)
        && (uri.Scheme == Uri.UriSchemeHttp || uri.Scheme == Uri.UriSchemeHttps)
        && !string.IsNullOrWhiteSpace(uri.Host);
}
