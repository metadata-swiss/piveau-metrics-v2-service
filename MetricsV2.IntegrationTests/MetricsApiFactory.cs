using System.Net;
using MetricsV2.Infrastructure.Http;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.DependencyInjection;

namespace MetricsV2.IntegrationTests;

/// <summary>
/// Hosts the real API in-memory. Outbound HTTP and DNS are replaced with deterministic fakes so that
/// tests never touch the network: hosts starting with "missing" return 404, everything else 200.
/// </summary>
public sealed class MetricsApiFactory : WebApplicationFactory<Program>
{
    public int OutboundRequestCount;

    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
        builder.UseEnvironment("Testing");
        builder.ConfigureTestServices(services =>
        {
            services.AddSingleton<IDnsResolver>(new StaticDnsResolver());
            services.AddHttpClient(HttpAccessibilityChecker.HttpClientName)
                .ConfigurePrimaryHttpMessageHandler(() => new StubHandler(this));
        });
    }

    private sealed class StaticDnsResolver : IDnsResolver
    {
        public Task<IPAddress[]> ResolveAsync(string host, CancellationToken cancellationToken) =>
            Task.FromResult(new[] { IPAddress.Parse("93.184.215.14") });
    }

    private sealed class StubHandler(MetricsApiFactory owner) : HttpMessageHandler
    {
        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
        {
            Interlocked.Increment(ref owner.OutboundRequestCount);
            var code = request.RequestUri!.Host.StartsWith("missing", StringComparison.Ordinal) ? HttpStatusCode.NotFound : HttpStatusCode.OK;
            return Task.FromResult(new HttpResponseMessage(code));
        }
    }
}
