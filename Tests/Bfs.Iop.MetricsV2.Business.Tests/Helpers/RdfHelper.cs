using System.Text;
using Bfs.Iop.MetricsV2.Abstractions.Distributions;

namespace Bfs.Iop.MetricsV2.Business.Tests.Helpers;

internal static class RdfHelper
{
    public const string FullDistributionRdf = """
        <?xml version="1.0" encoding="utf-8"?>
        <rdf:RDF xmlns:rdf="http://www.w3.org/1999/02/22-rdf-syntax-ns#"
                 xmlns:dcat="http://www.w3.org/ns/dcat#"
                 xmlns:dct="http://purl.org/dc/terms/"
                 xmlns:foaf="http://xmlns.com/foaf/0.1/"
                 xmlns:adms="http://www.w3.org/ns/adms#">
          <dcat:Distribution rdf:about="https://example.org/distribution/1">
            <dct:description>Full distribution</dct:description>
            <dct:title>Distribution 1</dct:title>
            <dct:issued>2024-01-01</dct:issued>
            <dct:modified>2024-02-01</dct:modified>
            <dcat:accessURL rdf:resource="https://example.org/access"/>
            <dcat:downloadURL rdf:resource="https://example.org/data.csv"/>
            <dct:format rdf:resource="http://publications.europa.eu/resource/authority/file-type/CSV"/>
            <dcat:mediaType rdf:resource="http://www.iana.org/assignments/media-types/text/csv"/>
            <dcat:byteSize>1024</dcat:byteSize>
            <dct:license rdf:resource="http://publications.europa.eu/resource/authority/licence/CC_BY_4_0"/>
            <dct:rights rdf:resource="https://example.org/rights"/>
            <foaf:page rdf:resource="https://example.org/docs"/>
            <adms:status rdf:resource="http://publications.europa.eu/resource/authority/distribution-status/COMPLETED"/>
          </dcat:Distribution>
        </rdf:RDF>
        """;

    public const string EmptyDistributionRdf = """
        <?xml version="1.0" encoding="utf-8"?>
        <rdf:RDF xmlns:rdf="http://www.w3.org/1999/02/22-rdf-syntax-ns#"
                 xmlns:dcat="http://www.w3.org/ns/dcat#">
          <dcat:Distribution rdf:about="https://example.org/distribution/empty"/>
        </rdf:RDF>
        """;

    public const string DatasetWithTwoDistributionsRdf = """
        <?xml version="1.0" encoding="utf-8"?>
        <rdf:RDF xmlns:rdf="http://www.w3.org/1999/02/22-rdf-syntax-ns#"
                 xmlns:dcat="http://www.w3.org/ns/dcat#"
                 xmlns:dct="http://purl.org/dc/terms/">
          <dcat:Dataset rdf:about="https://example.org/dataset/1">
            <dcat:distribution>
              <dcat:Distribution rdf:about="https://example.org/distribution/a">
                <dcat:accessURL rdf:resource="https://example.org/a"/>
              </dcat:Distribution>
            </dcat:distribution>
            <dcat:distribution rdf:resource="https://example.org/distribution/b"/>
          </dcat:Dataset>
          <rdf:Description rdf:about="https://example.org/distribution/b">
            <dct:title>B</dct:title>
          </rdf:Description>
        </rdf:RDF>
        """;

    public static Stream ToStream(string content) => new MemoryStream(Encoding.UTF8.GetBytes(content));
}

internal sealed class FakeAccessibilityChecker(bool result) : IUrlAccessibilityChecker
{
    public List<string> CheckedUrls { get; } = [];

    public Task<bool> IsAccessibleAsync(string url, CancellationToken cancellationToken)
    {
        CheckedUrls.Add(url);
        return Task.FromResult(result);
    }
}
