namespace Bfs.Iop.MetricsV2.Abstractions.Distributions;

public interface IUrlAccessibilityChecker
{
    /// <summary>Returns true when the URL answers a HEAD request with an HTTP 2xx status.</summary>
    Task<bool> IsAccessibleAsync(string url, CancellationToken cancellationToken);
}
