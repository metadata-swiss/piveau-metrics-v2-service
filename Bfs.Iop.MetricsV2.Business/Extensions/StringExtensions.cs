namespace Bfs.Iop.MetricsV2.Business.Extensions;

public static class StringExtensions
{
    public static bool IsValidHttpUrl(this string? value) =>
        value is not null
        && Uri.TryCreate(value, UriKind.Absolute, out var uri)
        && (uri.Scheme == Uri.UriSchemeHttp || uri.Scheme == Uri.UriSchemeHttps)
        && !string.IsNullOrWhiteSpace(uri.Host);
}
