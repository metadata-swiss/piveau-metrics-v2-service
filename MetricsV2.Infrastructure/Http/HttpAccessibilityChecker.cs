using System.Net;
using System.Net.Sockets;
using MetricsV2.Core.Configuration;
using MetricsV2.Core.Interfaces;
using MetricsV2.Core.Models;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace MetricsV2.Infrastructure.Http;

/// <summary>
/// Checks URL accessibility with HTTP HEAD. Redirects are followed manually so every hop is re-validated
/// against the outbound destination policy. Never throws for network problems; returns a classified result.
/// </summary>
public sealed class HttpAccessibilityChecker(
    IHttpClientFactory httpClientFactory,
    UrlSafetyValidator safetyValidator,
    IOptions<AccessibilityOptions> options,
    ILogger<HttpAccessibilityChecker> logger) : IAccessibilityChecker
{
    public const string HttpClientName = "MetricsV2.Accessibility";

    public async Task<AccessibilityResult> CheckAsync(string url, CancellationToken cancellationToken)
    {
        var opts = options.Value;
        if (!Uri.TryCreate(url?.Trim(), UriKind.Absolute, out var current))
            return new AccessibilityResult(url, AccessibilityStatus.Unknown, null, "Not verified: the value is not an absolute URI.");

        var client = httpClientFactory.CreateClient(HttpClientName);
        for (var hop = 0; hop <= opts.MaxRedirects; hop++)
        {
            var safety = await safetyValidator.ValidateAsync(current, cancellationToken).ConfigureAwait(false);
            if (safety.DnsFailed)
                return new AccessibilityResult(url, AccessibilityStatus.Inaccessible, null, safety.Reason);
            if (!safety.Allowed)
                return new AccessibilityResult(url, AccessibilityStatus.Unknown, null, "Not verified: blocked by outbound request policy. " + safety.Reason);

            using var timeout = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
            timeout.CancelAfter(TimeSpan.FromSeconds(opts.TimeoutSeconds));
            HttpResponseMessage response;
            try
            {
                using var request = new HttpRequestMessage(HttpMethod.Head, current);
                request.Headers.UserAgent.ParseAdd(opts.UserAgent);
                response = await client.SendAsync(request, HttpCompletionOption.ResponseHeadersRead, timeout.Token).ConfigureAwait(false);
            }
            catch (OperationCanceledException) when (!cancellationToken.IsCancellationRequested)
            {
                return new AccessibilityResult(url, AccessibilityStatus.Unknown, null, $"Not verified: request timed out after {opts.TimeoutSeconds:0.##} s.");
            }
            catch (HttpRequestException ex)
            {
                return ClassifyException(url, ex);
            }

            using (response)
            {
                var code = (int)response.StatusCode;
                if (code is 301 or 302 or 303 or 307 or 308 && response.Headers.Location is { } location)
                {
                    current = location.IsAbsoluteUri ? location : new Uri(current, location);
                    continue;
                }

                var (status, diagnostic) = Classify(response.StatusCode);
                logger.LogDebug("Accessibility check returned {StatusCode} classified as {Status}", code, status);
                return new AccessibilityResult(url, status, code, diagnostic);
            }
        }

        return new AccessibilityResult(url, AccessibilityStatus.Unknown, null, $"Not verified: more than {opts.MaxRedirects} redirects.");
    }

    public static (AccessibilityStatus Status, string Diagnostic) Classify(HttpStatusCode statusCode)
    {
        var c = (int)statusCode;
        return c switch
        {
            >= 200 and < 300 => (AccessibilityStatus.Accessible, $"HEAD returned {c}."),
            405 or 501 => (AccessibilityStatus.Unknown, $"Not verified: server does not support HEAD ({c})."),
            401 or 403 => (AccessibilityStatus.Unknown, $"Not verified: resource requires authorization ({c})."),
            429 => (AccessibilityStatus.Unknown, "Not verified: rate limited (429)."),
            404 or 410 => (AccessibilityStatus.Inaccessible, $"Resource not found ({c})."),
            >= 500 => (AccessibilityStatus.Inaccessible, $"Server error ({c})."),
            >= 300 and < 400 => (AccessibilityStatus.Unknown, $"Not verified: redirect ({c}) without usable Location header."),
            _ => (AccessibilityStatus.Inaccessible, $"Client error ({c}).")
        };
    }

    private static AccessibilityResult ClassifyException(string url, HttpRequestException ex)
    {
        for (Exception? e = ex; e is not null; e = e.InnerException)
        {
            if (e is OutboundRequestBlockedException blocked)
                return new AccessibilityResult(url, AccessibilityStatus.Unknown, null, "Not verified: blocked by outbound request policy. " + blocked.Message);
            if (e is SocketException { SocketErrorCode: SocketError.HostNotFound or SocketError.NoData })
                return new AccessibilityResult(url, AccessibilityStatus.Inaccessible, null, "DNS resolution failed.");
        }

        return ex.HttpRequestError switch
        {
            HttpRequestError.NameResolutionError => new AccessibilityResult(url, AccessibilityStatus.Inaccessible, null, "DNS resolution failed."),
            HttpRequestError.ConnectionError => new AccessibilityResult(url, AccessibilityStatus.Inaccessible, null, "Connection failed."),
            HttpRequestError.SecureConnectionError => new AccessibilityResult(url, AccessibilityStatus.Inaccessible, null, "TLS handshake failed."),
            _ => new AccessibilityResult(url, AccessibilityStatus.Inaccessible, null, $"Request failed ({ex.HttpRequestError}).")
        };
    }

    /// <summary>
    /// Primary handler that re-checks resolved addresses at connect time (prevents DNS rebinding)
    /// and never follows redirects automatically.
    /// </summary>
    public static SocketsHttpHandler CreateSecureHandler(OutboundDestinationPolicy policy) => new()
    {
        AllowAutoRedirect = false,
        UseCookies = false,
        UseProxy = false,
        ConnectTimeout = TimeSpan.FromSeconds(10),
        ConnectCallback = async (ctx, ct) =>
        {
            var addresses = await Dns.GetHostAddressesAsync(ctx.DnsEndPoint.Host, ct).ConfigureAwait(false);
            if (addresses.Length == 0 || addresses.Any(a => !policy.IsAddressAllowed(a)))
                throw new OutboundRequestBlockedException("Destination resolves to a prohibited address range.");

            var socket = new Socket(SocketType.Stream, ProtocolType.Tcp) { NoDelay = true };
            try
            {
                await socket.ConnectAsync(addresses, ctx.DnsEndPoint.Port, ct).ConfigureAwait(false);
                return new NetworkStream(socket, ownsSocket: true);
            }
            catch
            {
                socket.Dispose();
                throw;
            }
        }
    };
}
