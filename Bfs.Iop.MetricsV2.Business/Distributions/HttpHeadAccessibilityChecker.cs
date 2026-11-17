using Bfs.Iop.MetricsV2.Abstractions.Distributions;

namespace Bfs.Iop.MetricsV2.Business.Distributions;

public sealed class HttpHeadAccessibilityChecker(HttpClient httpClient) : IUrlAccessibilityChecker
{
    public async Task<bool> IsAccessibleAsync(string url, CancellationToken cancellationToken)
    {
        if (!UrlValidator.IsValidHttpUrl(url))
        {
            return false;
        }

        try
        {
            using var request = new HttpRequestMessage(HttpMethod.Head, url);
            using var response = await httpClient.SendAsync(request, HttpCompletionOption.ResponseHeadersRead, cancellationToken);
            return response.IsSuccessStatusCode;
        }
        catch (Exception ex) when (ex is HttpRequestException or TaskCanceledException && !cancellationToken.IsCancellationRequested)
        {
            return false;
        }
    }
}

public static class UrlValidator
{
    public static bool IsValidHttpUrl(string? value) =>
        Uri.TryCreate(value, UriKind.Absolute, out var uri)
        && (uri.Scheme == Uri.UriSchemeHttp || uri.Scheme == Uri.UriSchemeHttps)
        && !string.IsNullOrWhiteSpace(uri.Host);
}
