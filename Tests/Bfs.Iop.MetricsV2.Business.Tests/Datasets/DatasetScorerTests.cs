using AwesomeAssertions;
using AwesomeAssertions.Execution;
using Bfs.Iop.MetricsV2.Abstractions.Datasets;
using Bfs.Iop.MetricsV2.Abstractions.Distributions.Enums;
using Bfs.Iop.MetricsV2.Business.Datasets;
using Bfs.Iop.MetricsV2.Business.Tests.Helpers;
using VDS.RDF.Parsing;

namespace Bfs.Iop.MetricsV2.Business.Tests.Datasets;

[TestFixture(TestOf = typeof(DatasetScorer))]
internal sealed class DatasetScorerTests
{
    private const string AccessRight = DefaultDatasetVocabularies.AccessRightBase;

    private static readonly string[] Indicators = DatasetRules.All.Select(r => r.Property + "|" + r.Indicator).ToArray();

    [Test]
    public void Given_rule_set_When_Summing_weights_Then_max_score_is_7_5()
    {
        // Assert
        using var _ = new AssertionScope();
        DatasetRules.MaxScore.Should().Be(7.5);
        DatasetRules.All.Should().HaveCount(18);
    }

    [TestCase(MetricDimension.Findability, 5.00)]
    [TestCase(MetricDimension.Accessibility, 0.75)]
    [TestCase(MetricDimension.Interoperability, 0.00)]
    [TestCase(MetricDimension.Reusability, 1.75)]
    public void Given_dimension_When_Summing_weights_Then_weight_matches_specification(MetricDimension dimension, double expected)
    {
        // Act
        var result = DatasetRules.All.Where(r => r.Dimension == dimension).Sum(r => r.Weight);

        // Assert
        result.Should().Be(expected);
    }

    [Test]
    public async Task Given_full_dataset_When_Scoring_Then_max_score_is_reached()
    {
        // Act
        var result = await ScoreReportAsync(FullDatasetProperties);

        // Assert
        using var _ = new AssertionScope();
        result.DatasetCount.Should().Be(1);
        result.MaxScore.Should().Be(7.5);
        result.AverageScore.Should().Be(7.5);
        result.Datasets.Single().DatasetUri.Should().Be("https://example.org/dataset/1");
        result.Datasets.Single().Results.Should().HaveCount(18).And.OnlyContain(r => r.Passed);
    }

    [Test]
    public async Task Given_document_without_datasets_When_Scoring_Then_report_is_empty()
    {
        // Arrange
        var subject = new DatasetScorer(new DefaultDatasetVocabularies());
        await using var stream = RdfHelper.ToStream("""<rdf:RDF xmlns:rdf="http://www.w3.org/1999/02/22-rdf-syntax-ns#"/>""");

        // Act
        var result = await subject.ScoreAsync(stream, CancellationToken.None);

        // Assert
        using var _ = new AssertionScope();
        result.DatasetCount.Should().Be(0);
        result.AverageScore.Should().Be(0);
        result.Datasets.Should().BeEmpty();
    }

    [Test]
    public async Task Given_invalid_rdf_When_Scoring_Then_RdfParseException_is_thrown()
    {
        // Arrange
        var subject = new DatasetScorer(new DefaultDatasetVocabularies());
        await using var stream = RdfHelper.ToStream("this is not rdf");

        // Act
        var act = () => subject.ScoreAsync(stream, CancellationToken.None);

        // Assert
        await act.Should().ThrowAsync<RdfParseException>();
    }

    // Findability
    [TestCase("dct:title", "Title", "<dct:title>A title</dct:title>", 1.00)]
    [TestCase("dct:description", "Description", "<dct:description>A description</dct:description>", 1.00)]
    [TestCase("dcat:keyword", "Keyword usage", "<dcat:keyword>statistics</dcat:keyword>", 0.50)]
    [TestCase("dcat:theme", "Categories", "<dcat:theme rdf:resource=\"http://publications.europa.eu/resource/authority/data-theme/ECON\"/>", 0.50)]
    [TestCase("dct:spatial", "Geo search", "<dct:spatial rdf:resource=\"http://publications.europa.eu/resource/authority/country/CHE\"/>", 0.50)]
    [TestCase("dct:temporal", "Temporal coverage", "<dct:temporal rdf:resource=\"https://example.org/period/2024\"/>", 0.50)]
    [TestCase("dct:modified", "Modification date", "<dct:modified>2024-02-01</dct:modified>", 0.25)]
    [TestCase("dct:issued", "Date of issue", "<dct:issued>2024-01-01</dct:issued>", 0.25)]
    [TestCase("dct:relation", "Related resource", "<dct:relation rdf:resource=\"https://example.org/related\"/>", 0.25)]
    [TestCase("dcatap:applicableLegislation", "Applicable legislation", "<dcatap:applicableLegislation rdf:resource=\"http://data.europa.eu/eli/reg_impl/2023/138/oj\"/>", 0.25)]
    // Accessibility
    [TestCase("dct:identifier", "Identifier", "<dct:identifier>ds-1</dct:identifier>", 0.25)]
    [TestCase("dcat:landingPage", "Landing page", "<dcat:landingPage rdf:resource=\"https://example.org/landing\"/>", 0.25)]
    [TestCase("adms:identifier", "Identifier", "<adms:identifier rdf:resource=\"https://example.org/id/1\"/>", 0.25)]
    // Reusability
    [TestCase("dct:publisher", "Publisher", "<dct:publisher rdf:resource=\"https://example.org/org\"/>", 0.50)]
    [TestCase("dcat:contactPoint", "Contact point", "<dcat:contactPoint rdf:resource=\"https://example.org/contact\"/>", 0.50)]
    [TestCase("dct:accessRights", "Access rights vocabulary", $"<dct:accessRights rdf:resource=\"{AccessRight}PUBLIC\"/>", 0.25)]
    [TestCase("dct:accessRights", "Access rights vocabulary", "<dct:accessRights rdf:resource=\"https://publications.europa.eu/resource/authority/access-right/PUBLIC\"/>", 0.25)]
    [TestCase("dct:accessRights", "Access rights", "<dct:accessRights>open</dct:accessRights>", 0.25)]
    [TestCase("dct:provenance", "Provenance", "<dct:provenance rdf:resource=\"https://example.org/provenance\"/>", 0.25)]
    public async Task Given_valid_property_When_Scoring_Then_indicator_passes_with_weight(string property, string indicator, string properties, double expectedWeight)
    {
        // Act
        var result = await ScoreAsync(properties);

        // Assert
        using var _ = new AssertionScope();
        var rule = Find(result, property, indicator);
        rule.Passed.Should().BeTrue();
        rule.Score.Should().Be(expectedWeight);
        rule.Detail.Should().BeNull();
    }

    [TestCaseSource(nameof(Indicators))]
    public async Task Given_missing_property_When_Scoring_Then_indicator_fails(string key)
    {
        // Arrange
        var parts = key.Split('|');

        // Act
        var result = await ScoreAsync(string.Empty);

        // Assert
        using var _ = new AssertionScope();
        var rule = Find(result, parts[0], parts[1]);
        rule.Passed.Should().BeFalse();
        rule.Score.Should().Be(0);
        rule.Detail.Should().NotBeNullOrWhiteSpace();
    }

    [TestCase("<dct:accessRights>open</dct:accessRights>")]
    [TestCase("<dct:accessRights rdf:resource=\"https://example.org/access/PUBLIC\"/>")]
    [TestCase($"<dct:accessRights rdf:resource=\"{AccessRight}UNKNOWN\"/>")]
    public async Task Given_access_rights_not_from_vocabulary_When_Scoring_Then_vocabulary_indicator_fails(string properties)
    {
        // Act
        var result = await ScoreAsync(properties);

        // Assert
        using var _ = new AssertionScope();
        Find(result, "dct:accessRights", "Access rights vocabulary").Passed.Should().BeFalse();
        Find(result, "dct:accessRights", "Access rights").Passed.Should().BeTrue();
    }

    [Test]
    public async Task Given_empty_literal_When_Scoring_Then_property_is_not_set()
    {
        // Act
        var result = await ScoreAsync("<dct:title>   </dct:title>");

        // Assert
        Find(result, "dct:title", "Title").Passed.Should().BeFalse();
    }

    private const string FullDatasetProperties = $"""
        <dct:title>Dataset 1</dct:title>
        <dct:description>Full dataset</dct:description>
        <dcat:keyword>statistics</dcat:keyword>
        <dcat:theme rdf:resource="http://publications.europa.eu/resource/authority/data-theme/ECON"/>
        <dct:spatial rdf:resource="http://publications.europa.eu/resource/authority/country/CHE"/>
        <dct:temporal rdf:resource="https://example.org/period/2024"/>
        <dct:modified>2024-02-01</dct:modified>
        <dct:issued>2024-01-01</dct:issued>
        <dct:relation rdf:resource="https://example.org/related"/>
        <dcatap:applicableLegislation rdf:resource="http://data.europa.eu/eli/reg_impl/2023/138/oj"/>
        <dct:identifier>ds-1</dct:identifier>
        <dcat:landingPage rdf:resource="https://example.org/landing"/>
        <adms:identifier rdf:resource="https://example.org/id/1"/>
        <dct:publisher rdf:resource="https://example.org/org"/>
        <dcat:contactPoint rdf:resource="https://example.org/contact"/>
        <dct:accessRights rdf:resource="{AccessRight}PUBLIC"/>
        <dct:provenance rdf:resource="https://example.org/provenance"/>
        """;

    private static DatasetRuleResult Find(DatasetScore score, string property, string indicator) =>
        score.Results.Single(r => r.Property == property && r.Indicator == indicator);

    private static async Task<DatasetScore> ScoreAsync(string properties) =>
        (await ScoreReportAsync(properties)).Datasets.Single();

    private static async Task<DatasetScoreReport> ScoreReportAsync(string properties)
    {
        var subject = new DatasetScorer(new DefaultDatasetVocabularies());
        var rdf = $"""
            <?xml version="1.0" encoding="utf-8"?>
            <rdf:RDF xmlns:rdf="http://www.w3.org/1999/02/22-rdf-syntax-ns#"
                     xmlns:dcat="http://www.w3.org/ns/dcat#"
                     xmlns:dct="http://purl.org/dc/terms/"
                     xmlns:adms="http://www.w3.org/ns/adms#"
                     xmlns:dcatap="http://data.europa.eu/r5r/">
              <dcat:Dataset rdf:about="https://example.org/dataset/1">
                {properties}
              </dcat:Dataset>
            </rdf:RDF>
            """;
        await using var stream = RdfHelper.ToStream(rdf);
        return await subject.ScoreAsync(stream, CancellationToken.None);
    }
}
