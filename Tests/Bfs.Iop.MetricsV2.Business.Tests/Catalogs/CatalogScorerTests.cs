using System.Net;
using Bfs.Iop.MetricsV2.Business.Catalogs;
using Bfs.Iop.MetricsV2.Business.DataServices;
using Bfs.Iop.MetricsV2.Business.Datasets;
using Bfs.Iop.MetricsV2.Business.Tests.Helpers;

namespace Bfs.Iop.MetricsV2.Business.Tests.Catalogs;

public class CatalogScorerTests
{
    private const string Export = """
        <rdf:RDF xmlns:rdf="http://www.w3.org/1999/02/22-rdf-syntax-ns#"
                 xmlns:dcat="http://www.w3.org/ns/dcat#" xmlns:dct="http://purl.org/dc/terms/"
                 xmlns:adms="http://www.w3.org/ns/adms#">
          <dcat:Catalog rdf:about="urn:catalog">
            <dcat:dataset rdf:resource="urn:data"/>
            <dcat:dataset rdf:resource="urn:metadata"/>
            <dcat:dataset rdf:resource="urn:old"/>
            <dcat:service rdf:resource="urn:embedded"/>
            <dcat:service rdf:resource="urn:standalone"/>
          </dcat:Catalog>
          <dcat:Dataset rdf:about="urn:data">
            <dct:title>Data</dct:title><dct:description>Description</dct:description>
            <dcat:distribution rdf:nodeID="a"/>
            <dcat:distribution rdf:nodeID="b"/>
            <dcat:distribution rdf:resource="urn:deprecated"/>
          </dcat:Dataset>
          <dcat:Distribution rdf:nodeID="a">
            <dct:description>A</dct:description>
            <dcat:accessService rdf:resource="urn:embedded"/>
          </dcat:Distribution>
          <dcat:Distribution rdf:nodeID="b"/>
          <dcat:DataService rdf:about="urn:embedded"><dct:title>API</dct:title></dcat:DataService>
          <dcat:DataService rdf:about="urn:standalone"><dcat:keyword>test</dcat:keyword></dcat:DataService>
          <dcat:Dataset rdf:about="urn:metadata"><dct:title>Metadata</dct:title></dcat:Dataset>
          <dcat:Dataset rdf:about="urn:old"><dcat:distribution rdf:resource="urn:deprecated"/></dcat:Dataset>
          <dcat:Distribution rdf:about="urn:deprecated">
            <adms:status rdf:resource="http://purl.org/adms/status/Deprecated"/>
            <dcat:accessURL rdf:resource="https://example.org/obsolete"/>
          </dcat:Distribution>
        </rdf:RDF>
        """;

    [Test]
    public async Task GuidAndUpload_UseTheSameGroupAveragesAndCoverage()
    {
        var id = Guid.NewGuid();
        var handler = new ExportHandler(HttpStatusCode.OK, Export);
        using var client = new HttpClient(handler) { BaseAddress = new Uri("https://example.org/api/") };
        var checker = new FakeAccessibilityChecker(true);
        var scorer = new CatalogScorer(new I14yCatalogGraphSource(client), checker,
            TestVocabulary.Create(), new DefaultDatasetVocabularies());
        var report = await scorer.ScoreAsync(id, CancellationToken.None);
        using var stream = RdfHelper.ToStream(Export);
        var uploaded = await scorer.ScoreAsync(stream, CancellationToken.None);

        Assert.That(handler.Path, Is.EqualTo($"/api/DcatCatalogs/{id:D}/export/RDF"));
        // Dataset (2 + avg(0.5, 0) + 1) / 3, metadata 1, standalone service 0.5.
        Assert.That(report.Score, Is.EqualTo(0.8611));
        Assert.That(uploaded.Score, Is.EqualTo(report.Score));
        Assert.That(report.DatasetCount, Is.EqualTo(2));
        Assert.That(report.DistributionCount, Is.EqualTo(2));
        Assert.That(report.DataServiceCount, Is.EqualTo(2));
        Assert.That(report.StandaloneDataServiceCount, Is.EqualTo(1));
        Assert.That(report.Coverage.DataServices.Single(m => m.Property == "dct:title").Percentage, Is.EqualTo(50));
        Assert.That(report.Coverage.Distributions.Single(m => m.Property == "dct:description").Percentage, Is.EqualTo(50));
        Assert.That(checker.CheckedUrls, Is.Empty);
    }

    [Test]
    public async Task DataServices_ScoreBothServiceTypesOnce()
    {
        using var stream = RdfHelper.ToStream(Export);
        var scorer = new DataServiceScorer(new FakeAccessibilityChecker(false), TestVocabulary.Create());
        var report = await scorer.ScoreAsync(stream, CancellationToken.None);
        Assert.That(report.DataServiceCount, Is.EqualTo(2));
        Assert.That(report.AverageScore, Is.EqualTo(0.75));
    }

    [TestCase(HttpStatusCode.NotFound, typeof(CatalogNotFoundException))]
    [TestCase(HttpStatusCode.BadGateway, typeof(CatalogSourceException))]
    [TestCase(HttpStatusCode.OK, typeof(CatalogSourceException))]
    public void MissingOrInvalidExport_DoesNotReturnZero(HttpStatusCode status, Type expected)
    {
        using var client = new HttpClient(new ExportHandler(status, "<invalid"))
            { BaseAddress = new Uri("https://example.org/api/") };
        var source = new I14yCatalogGraphSource(client);
        Assert.ThrowsAsync(expected, async () => { await source.LoadAsync(Guid.NewGuid(), CancellationToken.None); });
    }

    private sealed class ExportHandler(HttpStatusCode status, string body) : HttpMessageHandler
    {
        public string? Path { get; private set; }

        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
        {
            Path = request.RequestUri!.AbsolutePath;
            return Task.FromResult(new HttpResponseMessage(status) { Content = new StringContent(body) });
        }
    }
}
