using Bfs.Iop.MetricsV2.Abstractions.Distributions;
using Bfs.Iop.MetricsV2.Business.Extensions;

namespace Bfs.Iop.MetricsV2.Business.Distributions;

public sealed class HttpHeadAccessibilityChecker(HttpClient httpClient) : IUrlAccessibilityChecker
{
    public async Task<bool> IsAccessibleAsync(string url, CancellationToken cancellationToken)
    {
        if (!url.IsValidHttpUrl())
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

