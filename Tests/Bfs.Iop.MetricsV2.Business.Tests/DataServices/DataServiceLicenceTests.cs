using Bfs.Iop.MetricsV2.Business.DataServices;
using Bfs.Iop.MetricsV2.Business.Tests.Helpers;

namespace Bfs.Iop.MetricsV2.Business.Tests.DataServices;

public class DataServiceLicenceTests
{
    [TestCase("http://dcat-ap.ch/vocabulary/licenses/terms_by_ask", 0.25)]
    [TestCase("https://creativecommons.org/licenses/by/4.0/", 0.25)]
    [TestCase("http://publications.europa.eu/resource/authority/licence/CC_BY_4_0", 0)]
    public async Task LicenceVocabulary_UsesDcatApChIris(string iri, double expected)
    {
        using var stream = RdfHelper.ToStream($"""
            <rdf:RDF xmlns:rdf="http://www.w3.org/1999/02/22-rdf-syntax-ns#"
                     xmlns:dcat="http://www.w3.org/ns/dcat#" xmlns:dct="http://purl.org/dc/terms/">
              <dcat:DataService>
                <dct:license rdf:resource="https://example.org/unknown"/>
                <dct:license rdf:resource="{iri}"/>
              </dcat:DataService>
            </rdf:RDF>
            """);
        var scorer = new DataServiceScorer(new FakeAccessibilityChecker(true), TestVocabulary.Create());
        var report = await scorer.ScoreAsync(stream, CancellationToken.None);
        var result = report.DataServices.Single().Results.Single(r => r.Indicator == "License vocabulary");
        Assert.That(result.Score, Is.EqualTo(expected));
    }
}
