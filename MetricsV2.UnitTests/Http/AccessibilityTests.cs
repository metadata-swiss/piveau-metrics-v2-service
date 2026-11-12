using System.Net;
using MetricsV2.Core.Configuration;
using MetricsV2.Core.Models;
using MetricsV2.Infrastructure.Http;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;

namespace MetricsV2.UnitTests.Http;

public class UrlSafetyValidatorTests
{
    private static UrlSafetyValidator Validator(FakeDnsResolver? dns = null, params string[] blocked) =>
        new(dns ?? new FakeDnsResolver(), new OutboundDestinationPolicy(blocked), [80, 443]);

    [Theory]
    [InlineData("http://localhost/x")]
    [InlineData("http://127.0.0.1/")]
    [InlineData("http://0x7f.1/")]
    [InlineData("http://[::1]/")]
    [InlineData("http://10.1.2.3/")]
    [InlineData("http://172.16.0.1/")]
    [InlineData("http://192.168.1.1/")]
    [InlineData("http://169.254.169.254/latest/meta-data")]
    [InlineData("http://100.64.0.1/")]
    [InlineData("http://[fe80::1]/")]
    [InlineData("http://[fd00::1]/")]
    [InlineData("http://[::ffff:10.0.0.1]/")]
    [InlineData("http://0.0.0.0/")]
    [InlineData("http://intranet/")]
    [InlineData("http://service.internal/")]
    [InlineData("ftp://data.example.org/")]
    [InlineData("file:///etc/passwd")]
    [InlineData("http://user:pass@data.example.org/")]
    [InlineData("http://data.example.org:8080/")]
    public async Task Prohibited_destinations_are_blocked(string url)
    {
        var result = await Validator().ValidateAsync(new Uri(url), CancellationToken.None);
        Assert.False(result.Allowed);
    }

    [Fact]
    public async Task Public_host_is_allowed()
    {
        Assert.True((await Validator().ValidateAsync(new Uri("https://data.example.org/x"), CancellationToken.None)).Allowed);
    }

    [Fact]
    public async Task Host_resolving_to_private_address_is_blocked()
    {
        var dns = new FakeDnsResolver(new() { ["evil.example.org"] = [IPAddress.Parse("10.0.0.5")] });
        var result = await Validator(dns).ValidateAsync(new Uri("https://evil.example.org/"), CancellationToken.None);
        Assert.False(result.Allowed);
        Assert.False(result.DnsFailed);
    }

    [Fact]
    public async Task Host_with_mixed_public_and_private_addresses_is_blocked()
    {
        var dns = new FakeDnsResolver(new() { ["mixed.example.org"] = [FakeDnsResolver.PublicIp, IPAddress.Loopback] });
        Assert.False((await Validator(dns).ValidateAsync(new Uri("https://mixed.example.org/"), CancellationToken.None)).Allowed);
    }

    [Fact]
    public async Task Configured_blocked_hosts_include_subdomains()
    {
        Assert.False((await Validator(null, "corp.example.org").ValidateAsync(new Uri("https://a.corp.example.org/"), CancellationToken.None)).Allowed);
    }

    [Fact]
    public async Task Dns_failure_is_reported()
    {
        var result = await Validator().ValidateAsync(new Uri("https://nxdomain.example.org/"), CancellationToken.None);
        Assert.True(result.DnsFailed);
    }
}

public class HttpAccessibilityCheckerTests
{
    private static HttpAccessibilityChecker Checker(HttpMessageHandler handler, double timeoutSeconds = 5, FakeDnsResolver? dns = null)
    {
        var options = Options.Create(new AccessibilityOptions { Enabled = true, TimeoutSeconds = timeoutSeconds, MaxRedirects = 3 });
        return new HttpAccessibilityChecker(new FakeHttpClientFactory(handler),
            new UrlSafetyValidator(dns ?? new FakeDnsResolver(), new OutboundDestinationPolicy(), [80, 443]),
            options, NullLogger<HttpAccessibilityChecker>.Instance);
    }

    [Theory]
    [InlineData(HttpStatusCode.OK, AccessibilityStatus.Accessible)]
    [InlineData(HttpStatusCode.NoContent, AccessibilityStatus.Accessible)]
    [InlineData(HttpStatusCode.NotFound, AccessibilityStatus.Inaccessible)]
    [InlineData(HttpStatusCode.Gone, AccessibilityStatus.Inaccessible)]
    [InlineData(HttpStatusCode.InternalServerError, AccessibilityStatus.Inaccessible)]
    [InlineData(HttpStatusCode.MethodNotAllowed, AccessibilityStatus.Unknown)]
    [InlineData(HttpStatusCode.NotImplemented, AccessibilityStatus.Unknown)]
    [InlineData(HttpStatusCode.Forbidden, AccessibilityStatus.Unknown)]
    [InlineData(HttpStatusCode.TooManyRequests, AccessibilityStatus.Unknown)]
    public async Task Classifies_http_status_codes(HttpStatusCode code, AccessibilityStatus expected)
    {
        var handler = FakeHttpHandler.Status(code);
        var result = await Checker(handler).CheckAsync("https://data.example.org/a", CancellationToken.None);

        Assert.Equal(expected, result.Status);
        Assert.Equal((int)code, result.HttpStatusCode);
        Assert.Equal(HttpMethod.Head, Assert.Single(handler.Requests).Method);
    }

    [Fact]
    public async Task Timeout_is_reported_as_unknown_not_failure()
    {
        var handler = new FakeHttpHandler(async (_, ct) =>
        {
            await Task.Delay(TimeSpan.FromSeconds(30), ct);
            return new HttpResponseMessage(HttpStatusCode.OK);
        });
        var result = await Checker(handler, timeoutSeconds: 0.2).CheckAsync("https://slow.example.org/", CancellationToken.None);

        Assert.Equal(AccessibilityStatus.Unknown, result.Status);
        Assert.Contains("timed out", result.Diagnostic);
    }

    [Fact]
    public async Task Caller_cancellation_propagates()
    {
        var handler = new FakeHttpHandler(async (_, ct) =>
        {
            await Task.Delay(TimeSpan.FromSeconds(30), ct);
            return new HttpResponseMessage(HttpStatusCode.OK);
        });
        using var cts = new CancellationTokenSource(TimeSpan.FromMilliseconds(100));
        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => Checker(handler).CheckAsync("https://slow.example.org/", cts.Token));
    }

    [Fact]
    public async Task Connection_failure_is_inaccessible()
    {
        var handler = new FakeHttpHandler((_, _) => throw new HttpRequestException(HttpRequestError.ConnectionError, "refused"));
        var result = await Checker(handler).CheckAsync("https://down.example.org/", CancellationToken.None);
        Assert.Equal(AccessibilityStatus.Inaccessible, result.Status);
    }

    [Fact]
    public async Task Dns_failure_is_inaccessible_without_request()
    {
        var handler = FakeHttpHandler.Status(HttpStatusCode.OK);
        var result = await Checker(handler).CheckAsync("https://nxdomain.example.org/", CancellationToken.None);
        Assert.Equal(AccessibilityStatus.Inaccessible, result.Status);
        Assert.Empty(handler.Requests);
    }

    [Fact]
    public async Task Ssrf_target_is_not_requested_and_reported_unknown()
    {
        var handler = FakeHttpHandler.Status(HttpStatusCode.OK);
        var result = await Checker(handler).CheckAsync("http://169.254.169.254/latest/meta-data", CancellationToken.None);
        Assert.Equal(AccessibilityStatus.Unknown, result.Status);
        Assert.Contains("blocked", result.Diagnostic);
        Assert.Empty(handler.Requests);
    }

    [Fact]
    public async Task Redirect_to_public_host_is_followed()
    {
        var handler = new FakeHttpHandler((req, _) => Task.FromResult(req.RequestUri!.Host == "a.example.org"
            ? new HttpResponseMessage(HttpStatusCode.Found) { Headers = { Location = new Uri("https://b.example.org/final") } }
            : new HttpResponseMessage(HttpStatusCode.OK)));
        var result = await Checker(handler).CheckAsync("https://a.example.org/start", CancellationToken.None);

        Assert.Equal(AccessibilityStatus.Accessible, result.Status);
        Assert.Equal(2, handler.Requests.Count);
    }

    [Fact]
    public async Task Redirect_to_internal_destination_is_blocked()
    {
        var handler = new FakeHttpHandler((_, _) => Task.FromResult(
            new HttpResponseMessage(HttpStatusCode.MovedPermanently) { Headers = { Location = new Uri("http://127.0.0.1/admin") } }));
        var result = await Checker(handler).CheckAsync("https://a.example.org/", CancellationToken.None);

        Assert.Equal(AccessibilityStatus.Unknown, result.Status);
        Assert.Contains("blocked", result.Diagnostic);
        Assert.Single(handler.Requests);
    }

    [Fact]
    public async Task Redirect_loop_is_bounded()
    {
        var handler = new FakeHttpHandler((_, _) => Task.FromResult(
            new HttpResponseMessage(HttpStatusCode.Found) { Headers = { Location = new Uri("https://loop.example.org/") } }));
        var result = await Checker(handler).CheckAsync("https://loop.example.org/", CancellationToken.None);

        Assert.Equal(AccessibilityStatus.Unknown, result.Status);
        Assert.Equal(4, handler.Requests.Count);
    }

    [Fact]
    public async Task Non_absolute_url_is_not_verified()
    {
        var result = await Checker(FakeHttpHandler.Status(HttpStatusCode.OK)).CheckAsync("not a url", CancellationToken.None);
        Assert.Equal(AccessibilityStatus.Unknown, result.Status);
    }
}
