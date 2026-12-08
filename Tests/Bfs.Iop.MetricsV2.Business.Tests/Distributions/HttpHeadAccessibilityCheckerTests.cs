using System.Net;
using AwesomeAssertions;
using Bfs.Iop.MetricsV2.Business.Distributions;
using Bfs.Iop.MetricsV2.Business.Extensions;

namespace Bfs.Iop.MetricsV2.Business.Tests.Distributions;

[TestFixture(TestOf = typeof(HttpHeadAccessibilityChecker))]
internal sealed class HttpHeadAccessibilityCheckerTests
{
    [TestCase(HttpStatusCode.OK, true)]
    [TestCase(HttpStatusCode.NoContent, true)]
    [TestCase(HttpStatusCode.NotFound, false)]
    [TestCase(HttpStatusCode.InternalServerError, false)]
    public async Task Given_http_status_When_Checking_Then_only_2xx_is_accessible(HttpStatusCode status, bool expected)
    {
        // Arrange
        using var handler = new StubHandler(_ => new HttpResponseMessage(status));
        using var client = new HttpClient(handler);
        var subject = new HttpHeadAccessibilityChecker(client);

        // Act
        var result = await subject.IsAccessibleAsync("https://example.org/data", CancellationToken.None);

        // Assert
        result.Should().Be(expected);
        handler.LastMethod.Should().Be(HttpMethod.Head);
    }

    [Test]
    public async Task Given_network_error_When_Checking_Then_not_accessible()
    {
        // Arrange
        using var handler = new StubHandler(_ => throw new HttpRequestException("boom"));
        using var client = new HttpClient(handler);
        var subject = new HttpHeadAccessibilityChecker(client);

        // Act
        var result = await subject.IsAccessibleAsync("https://example.org/data", CancellationToken.None);

        // Assert
        result.Should().BeFalse();
    }

    [TestCase("not a url")]
    [TestCase("ftp://example.org/file")]
    [TestCase("")]
    public async Task Given_invalid_url_When_Checking_Then_no_request_is_sent(string url)
    {
        // Arrange
        using var handler = new StubHandler(_ => new HttpResponseMessage(HttpStatusCode.OK));
        using var client = new HttpClient(handler);
        var subject = new HttpHeadAccessibilityChecker(client);

        // Act
        var result = await subject.IsAccessibleAsync(url, CancellationToken.None);

        // Assert
        result.Should().BeFalse();
        handler.LastMethod.Should().BeNull();
    }

    [TestCase("https://example.org", true)]
    [TestCase("http://example.org/path?x=1", true)]
    [TestCase("ftp://example.org", false)]
    [TestCase("example.org", false)]
    [TestCase(null, false)]
    public void Given_value_When_IsValidHttpUrl_Then_result_is_expected(string? value, bool expected)
    {
        // Act
        var result = value.IsValidHttpUrl();

        // Assert
        result.Should().Be(expected);
    }

    private sealed class StubHandler(Func<HttpRequestMessage, HttpResponseMessage> responder) : HttpMessageHandler
    {
        public HttpMethod? LastMethod { get; private set; }

        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
        {
            LastMethod = request.Method;
            return Task.FromResult(responder(request));
        }
    }
}
