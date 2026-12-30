using System.Net;
using System.Text;
using Bfs.Iop.MetricsV2.Business.Distributions;

namespace Bfs.Iop.MetricsV2.Business.Tests.Helpers;

/// <summary>Creates a vocabulary whose HttpClient returns fake i14y / data.europa.eu responses.</summary>
internal static class TestVocabulary
{
    private const string I14yResponse = """
        [ { "value": "CSV", "annotations": [{ "type": "EXT_RESOURCE", "uri": "https://publications.europa.eu/resource/authority/file-type/CSV" }] },
          { "value": "XLS" }, { "value": "PDF" }, { "value": "JPEG" } ]
        """;

    private const string I14yMediaTypeResponse = """
        [ { "value": "text/csv" }, { "value": "application/json" }, { "value": "application/pdf" } ]
        """;

    private const string SparqlResponse = """
        { "results": { "bindings": [
            { "code": { "value": "CSV" }, "machineReadable": { "value": "true" }, "nonProprietary": { "value": "true" } },
            { "code": { "value": "XLS" }, "machineReadable": { "value": "1" } },
            { "code": { "value": "PDF" }, "nonProprietary": { "value": "true" } },
            { "code": { "value": "JPEG" } }
        ] } }
        """;

    public static DefaultDistributionVocabulary Create() => new(new HttpClient(new FakeHandler()));

    private sealed class FakeHandler : HttpMessageHandler
    {
        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
        {
            var url = request.RequestUri!.AbsoluteUri;
            var body = url.StartsWith(DefaultDistributionVocabulary.EuSparqlUrl, StringComparison.Ordinal) ? SparqlResponse
                : url.StartsWith(DefaultDistributionVocabulary.I14yMediaTypesUrl, StringComparison.Ordinal) ? I14yMediaTypeResponse
                : I14yResponse;

            return Task.FromResult(new HttpResponseMessage(HttpStatusCode.OK)
            {
                Content = new StringContent(body, Encoding.UTF8, "application/json"),
            });
        }
    }
}
