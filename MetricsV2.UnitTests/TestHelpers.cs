using System.Net;
using System.Text;
using MetricsV2.Core.Configuration;
using MetricsV2.Core.Models;
using MetricsV2.Infrastructure.Http;
using MetricsV2.Infrastructure.Rdf;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;

namespace MetricsV2.UnitTests;

internal static class TestHelpers
{
    public static string RulesDirectory => Path.Combine(AppContext.BaseDirectory, "rules");
    public static string FixtureDirectory(string name) => Path.Combine(AppContext.BaseDirectory, "Fixtures", name);

    public static Stream Csv(string content) => new MemoryStream(new UTF8Encoding(false).GetBytes(content));

    public static DatasetRecord Record(int row = 2, string? id = "ds-1", string? title = "Title", string? description = "Desc",
        string? publisher = "Publisher", string? issued = "2024-01-01", string? modified = null, string? url = "https://data.example.org/a.csv") =>
        new()
        {
            RowNumber = row, DatasetId = id, Title = title, Description = description, Publisher = publisher,
            Issued = issued, Modified = modified, AccessUrl = url
        };

    public static ShaclRuleSetProvider DemoRuleSetProvider(string? directory = null) =>
        new(new ShaclRuleSetLoader(NullLogger<ShaclRuleSetLoader>.Instance),
            Options.Create(new RdfRulesOptions { RulesDirectory = directory ?? RulesDirectory }));

    public static ShaclRecordValidator DemoValidator() =>
        new(DemoRuleSetProvider(), new CsvToRdfMapper(Options.Create(new RdfRulesOptions())));
}

/// <summary>Fake HTTP handler: responds per URL via a delegate; never touches the network.</summary>
internal sealed class FakeHttpHandler(Func<HttpRequestMessage, CancellationToken, Task<HttpResponseMessage>> responder) : HttpMessageHandler
{
    public List<HttpRequestMessage> Requests { get; } = [];

    public static FakeHttpHandler Status(HttpStatusCode code) => new((_, _) => Task.FromResult(new HttpResponseMessage(code)));

    protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
    {
        lock (Requests) Requests.Add(request);
        return responder(request, cancellationToken);
    }
}

internal sealed class FakeHttpClientFactory(HttpMessageHandler handler) : IHttpClientFactory
{
    public HttpClient CreateClient(string name) => new(handler, disposeHandler: false) { Timeout = Timeout.InfiniteTimeSpan };
}

internal sealed class FakeDnsResolver(Dictionary<string, IPAddress[]>? map = null) : IDnsResolver
{
    public static readonly IPAddress PublicIp = IPAddress.Parse("93.184.215.14");

    public Task<IPAddress[]> ResolveAsync(string host, CancellationToken cancellationToken)
    {
        if (map is not null && map.TryGetValue(host, out var a)) return Task.FromResult(a);
        if (host.StartsWith("nxdomain", StringComparison.Ordinal))
            throw new System.Net.Sockets.SocketException((int)System.Net.Sockets.SocketError.HostNotFound);
        return Task.FromResult(new[] { PublicIp });
    }
}
