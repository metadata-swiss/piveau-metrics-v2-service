using System.Net;
using Bfs.Iop.MetricsV2.Business.Catalogs;
using Bfs.Iop.MetricsV2.Business.DataServices;
using Bfs.Iop.MetricsV2.Business.Datasets;
using Bfs.Iop.MetricsV2.Business.Distributions;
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
        var scorer = CreateScorer(client, checker);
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

    [TestCase("")]
    [TestCase("<dcat:Catalog rdf:about='urn:a'/><dcat:Catalog rdf:about='urn:b'/>")]
    public void InvalidCatalogCount_IsRejectedBeforeUrlChecks(string catalogs)
    {
        var rdf = Document(catalogs + """
            <dcat:Distribution><dcat:accessURL rdf:resource="https://example.org/file"/></dcat:Distribution>
            """);
        using var client = new HttpClient(new ExportHandler(HttpStatusCode.OK, rdf))
            { BaseAddress = new Uri("https://example.org/api/") };
        var checker = new FakeAccessibilityChecker(true);
        var scorer = CreateScorer(client, checker);
        using var stream = RdfHelper.ToStream(rdf);

        Assert.ThrowsAsync<InvalidCatalogException>(() => scorer.ScoreAsync(stream, CancellationToken.None));
        Assert.ThrowsAsync<CatalogSourceException>(() => scorer.ScoreAsync(Guid.NewGuid(), CancellationToken.None));
        Assert.That(checker.CheckedUrls, Is.Empty);
    }

    [Test]
    public async Task DeprecatedDistribution_DoesNotHideStandaloneService()
    {
        using var stream = RdfHelper.ToStream(Document("""
            <dcat:Catalog><dcat:service rdf:resource="urn:service"/></dcat:Catalog>
            <dcat:DataService rdf:about="urn:service"><dct:title>Service</dct:title></dcat:DataService>
            <dcat:Distribution>
              <adms:status rdf:resource="http://purl.org/adms/status/Deprecated"/>
              <dcat:accessService rdf:resource="urn:service"/>
            </dcat:Distribution>
            """));
        using var client = new HttpClient();
        var report = await CreateScorer(client, new FakeAccessibilityChecker(false))
            .ScoreAsync(stream, CancellationToken.None);

        Assert.That(report.Score, Is.EqualTo(1));
        Assert.That(report.DistributionCount, Is.Zero);
        Assert.That(report.DataServiceCount, Is.EqualTo(1));
        Assert.That(report.StandaloneDataServiceCount, Is.EqualTo(1));
        Assert.That(report.Coverage.DataServices.All(m => m.EvaluatedCount == 1), Is.True);
    }

    [Test]
    public async Task ActiveAndDeprecatedLinks_CountSharedServiceOnceAsEmbedded()
    {
        using var stream = RdfHelper.ToStream(Document("""
            <dcat:Catalog>
              <dcat:dataset rdf:resource="urn:data"/>
              <dcat:service rdf:resource="urn:service"/>
            </dcat:Catalog>
            <dcat:Dataset rdf:about="urn:data">
              <dcat:distribution rdf:resource="urn:old"/>
              <dcat:distribution rdf:resource="urn:active"/>
            </dcat:Dataset>
            <dcat:Distribution rdf:about="urn:old">
              <adms:status rdf:resource="http://purl.org/adms/status/Deprecated"/>
              <dcat:accessService rdf:resource="urn:service"/>
            </dcat:Distribution>
            <dcat:Distribution rdf:about="urn:active">
              <dcat:accessService rdf:resource="urn:service"/>
            </dcat:Distribution>
            <dcat:DataService rdf:about="urn:service"><dct:title>API</dct:title></dcat:DataService>
            """));
        using var client = new HttpClient();
        var report = await CreateScorer(client, new FakeAccessibilityChecker(false))
            .ScoreAsync(stream, CancellationToken.None);

        Assert.That(report.DatasetCount, Is.EqualTo(1));
        Assert.That(report.DistributionCount, Is.EqualTo(1));
        Assert.That(report.DataServiceCount, Is.EqualTo(1));
        Assert.That(report.StandaloneDataServiceCount, Is.Zero);
        Assert.That(report.Score, Is.EqualTo(0.3333));
    }

    [Test]
    public async Task EmptyCatalog_ReturnsZeroAndEmptyCoverageCounts()
    {
        using var stream = RdfHelper.ToStream(Document("<dcat:Catalog/>"));
        using var client = new HttpClient();
        var report = await CreateScorer(client, new FakeAccessibilityChecker(false))
            .ScoreAsync(stream, CancellationToken.None);

        Assert.That(report.Score, Is.Zero);
        var metrics = report.Coverage.Datasets.Concat(report.Coverage.Distributions).Concat(report.Coverage.DataServices);
        Assert.That(metrics.All(m => m.EvaluatedCount == 0 && m.PassedCount == 0 && m.Percentage == 0), Is.True);
    }

    private static string Document(string content) => $"""
        <rdf:RDF xmlns:rdf="http://www.w3.org/1999/02/22-rdf-syntax-ns#"
                 xmlns:dcat="http://www.w3.org/ns/dcat#" xmlns:dct="http://purl.org/dc/terms/"
                 xmlns:adms="http://www.w3.org/ns/adms#">
          {content}
        </rdf:RDF>
        """;

    private static CatalogScorer CreateScorer(HttpClient client, FakeAccessibilityChecker checker)
    {
        var vocabulary = TestVocabulary.Create();
        return new CatalogScorer(new I14yCatalogGraphSource(client),
            new DatasetScorer(new DefaultDatasetVocabularies()),
            new DistributionScorer(checker, vocabulary),
            new DataServiceScorer(checker, vocabulary));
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
