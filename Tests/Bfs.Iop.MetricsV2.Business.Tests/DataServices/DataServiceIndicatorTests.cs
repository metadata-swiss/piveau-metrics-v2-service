using Bfs.Iop.MetricsV2.Abstractions.DataServices;
using Bfs.Iop.MetricsV2.Business.DataServices;
using Bfs.Iop.MetricsV2.Business.Tests.Helpers;

namespace Bfs.Iop.MetricsV2.Business.Tests.DataServices;

[TestFixture(TestOf = typeof(DataServiceScorer))]
internal sealed class DataServiceIndicatorTests
{
    [TestCase("Title", "<dct:title>API</dct:title>", 1.00)]
    [TestCase("Keyword usage", "<dcat:keyword>Data</dcat:keyword>", 0.50)]
    [TestCase("Categories", "<dcat:theme rdf:resource='urn:theme'/>", 0.50)]
    [TestCase("Endpoint URL", "<dcat:endpointURL rdf:resource='https://example.org/api'/>", 1.00)]
    [TestCase("Endpoint URL accessibility test", "<dcat:endpointURL rdf:resource='https://example.org/api'/>", 0.25)]
    [TestCase("Landing page accessibility test", "<dcat:landingPage rdf:resource='https://example.org/'/>", 0.25)]
    [TestCase("Format", "<dct:format>CSV</dct:format>", 0.25)]
    [TestCase("Landing page", "<dcat:landingPage rdf:resource='https://example.org/'/>", 0.25)]
    [TestCase("Format from vocabulary", "<dct:format rdf:resource='https://publications.europa.eu/resource/authority/file-type/CSV'/>", 0.25)]
    [TestCase("Conforms To", "<dct:conformsTo rdf:resource='urn:standard'/>", 0.50)]
    [TestCase("Endpoint description", "<dcat:endpointDescription rdf:resource='urn:spec'/>", 0.50)]
    [TestCase("Serves dataset", "<dcat:servesDataset rdf:resource='urn:dataset'/>", 0.50)]
    [TestCase("Publisher", "<dct:publisher rdf:resource='urn:org'/>", 0.50)]
    [TestCase("License information", "<dct:license rdf:resource='urn:licence'/>", 0.25)]
    [TestCase("License vocabulary", "<dct:license rdf:resource='http://dcat-ap.ch/vocabulary/licenses/terms_by'/>", 0.25)]
    [TestCase("Description", "<dct:description>Service</dct:description>", 0.25)]
    [TestCase("Access rights", "<dct:accessRights rdf:resource='urn:rights'/>", 0.25)]
    [TestCase("Documentation", "<foaf:page rdf:resource='https://example.org/docs'/>", 0.25)]
    public async Task ValidProperty_AwardsFullWeight(string indicator, string property, double weight)
    {
        var service = await ScoreService(property, new FakeAccessibilityChecker(true));
        var result = service.Results.Single(r => r.Indicator == indicator);
        Assert.That(result.Passed, Is.True);
        Assert.That(result.Score, Is.EqualTo(weight));
        Assert.That(result.Detail, Is.Null);
    }

    [Test]
    public async Task EmptyService_FailsAllIndicators()
    {
        var checker = new FakeAccessibilityChecker(true);
        var service = await ScoreService("", checker);
        Assert.That(service.Results, Has.Count.EqualTo(18));
        Assert.That(service.Results.Sum(r => r.Weight), Is.EqualTo(7.5));
        Assert.That(service.MaxScore, Is.EqualTo(7.5));
        Assert.That(service.Score, Is.Zero);
        Assert.That(service.Results.All(r => !r.Passed && r.Score == 0 && !string.IsNullOrEmpty(r.Detail)), Is.True);
        Assert.That(checker.CheckedUrls, Is.Empty);
    }

    [Test]
    public async Task InvalidUrlsAndUnknownFormat_DoNotPassValidationOrTriggerRequests()
    {
        var checker = new FakeAccessibilityChecker(true);
        var service = await ScoreService("""
            <dcat:endpointURL>not a URL</dcat:endpointURL>
            <dcat:landingPage rdf:resource="urn:landing"/>
            <dct:format rdf:resource="https://publications.europa.eu/resource/authority/file-type/UNKNOWN"/>
            """, checker);
        var passed = service.Results.Where(r => r.Passed).Select(r => r.Indicator);
        Assert.That(passed, Is.EquivalentTo(new[] { "Format", "Landing page" }));
        Assert.That(checker.CheckedUrls, Is.Empty);
    }

    [Test]
    public async Task UnreachableEndpoint_PassesOnlyUrlValidation()
    {
        var checker = new FakeAccessibilityChecker(false);
        var service = await ScoreService("<dcat:endpointURL rdf:resource='https://example.org/api'/>", checker);
        Assert.That(service.Results.Single(r => r.Passed).Indicator, Is.EqualTo("Endpoint URL"));
        Assert.That(checker.CheckedUrls, Is.EqualTo(new[] { "https://example.org/api" }));
    }

    [Test]
    public async Task TypedAndLinkedServices_AreScoredOnceEach()
    {
        using var stream = RdfHelper.ToStream(Document("""
            <dcat:Catalog>
              <dcat:service rdf:resource="urn:embedded"/>
              <dcat:service rdf:resource="urn:standalone"/>
            </dcat:Catalog>
            <dcat:Distribution><dcat:accessService rdf:resource="urn:embedded"/></dcat:Distribution>
            <dcat:DataService rdf:about="urn:embedded"><dct:title>API</dct:title></dcat:DataService>
            <rdf:Description rdf:about="urn:standalone"><dcat:keyword>test</dcat:keyword></rdf:Description>
            """));
        var scorer = new DataServiceScorer(new FakeAccessibilityChecker(false), TestVocabulary.Create());
        var report = await scorer.ScoreAsync(stream, CancellationToken.None);
        Assert.That(report.DataServiceCount, Is.EqualTo(2));
        Assert.That(report.AverageScore, Is.EqualTo(0.75));
    }

    private static async Task<DataServiceScore> ScoreService(string properties, FakeAccessibilityChecker checker)
    {
        using var stream = RdfHelper.ToStream(Document($"<dcat:DataService>{properties}</dcat:DataService>"));
        var scorer = new DataServiceScorer(checker, TestVocabulary.Create());
        return (await scorer.ScoreAsync(stream, CancellationToken.None)).DataServices.Single();
    }

    private static string Document(string content) => $"""
        <rdf:RDF xmlns:rdf="http://www.w3.org/1999/02/22-rdf-syntax-ns#"
                 xmlns:dcat="http://www.w3.org/ns/dcat#" xmlns:dct="http://purl.org/dc/terms/"
                 xmlns:foaf="http://xmlns.com/foaf/0.1/">
          {content}
        </rdf:RDF>
        """;
}
