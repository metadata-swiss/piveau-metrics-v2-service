using AwesomeAssertions;
using AwesomeAssertions.Execution;
using Bfs.Iop.MetricsV2.Abstractions.Distributions;
using Bfs.Iop.MetricsV2.Business.Distributions;
using Bfs.Iop.MetricsV2.Business.Tests.Helpers;

namespace Bfs.Iop.MetricsV2.Business.Tests.Distributions;

[TestFixture(TestOf = typeof(DistributionScorer))]
internal sealed class DistributionIndicatorTests
{
    private const string FileType = DefaultDistributionVocabularies.FileTypeBase;
    private const string Licence = DefaultDistributionVocabularies.LicenceBase;
    private const string Iana = "http://www.iana.org/assignments/media-types/";

    private static readonly string[] Indicators = DistributionRules.All.Select(r => r.Indicator).ToArray();

    // Findability
    [TestCase("Description", "<dct:description>A description</dct:description>", 0.50)]
    [TestCase("Title", "<dct:title>A title</dct:title>", 0.25)]
    [TestCase("Date of issue", "<dct:issued>2024-01-01</dct:issued>", 0.25)]
    [TestCase("Modification date", "<dct:modified>2024-02-01</dct:modified>", 0.25)]
    // Accessibility
    [TestCase("Access URL", "<dcat:accessURL rdf:resource=\"https://example.org/access\"/>", 1.00)]
    [TestCase("Format", "<dct:format>CSV</dct:format>", 0.50)]
    [TestCase("Access URL accessibility test", "<dcat:accessURL rdf:resource=\"https://example.org/access\"/>", 0.25)]
    [TestCase("Download URL", "<dcat:downloadURL rdf:resource=\"https://example.org/data.csv\"/>", 0.25)]
    [TestCase("Download URL accessibility test", "<dcat:downloadURL rdf:resource=\"https://example.org/data.csv\"/>", 0.25)]
    [TestCase("Media type", "<dcat:mediaType>text/csv</dcat:mediaType>", 0.25)]
    [TestCase("File size", "<dcat:byteSize>1024</dcat:byteSize>", 0.25)]
    // Interoperability
    [TestCase("Format from vocabulary", $"<dct:format rdf:resource=\"{FileType}CSV\"/>", 0.50)]
    [TestCase("Non-proprietary", $"<dct:format rdf:resource=\"{FileType}CSV\"/>", 0.50)]
    [TestCase("Machine readable", $"<dct:format rdf:resource=\"{FileType}CSV\"/>", 0.50)]
    [TestCase("Media type from vocabulary", $"<dcat:mediaType rdf:resource=\"{Iana}text/csv\"/>", 0.25)]
    // Reusability
    [TestCase("License information", "<dct:license rdf:resource=\"https://example.org/licence\"/>", 0.50)]
    [TestCase("License vocabulary", $"<dct:license rdf:resource=\"{Licence}CC_BY_4_0\"/>", 0.50)]
    [TestCase("Rights", "<dct:rights rdf:resource=\"https://example.org/rights\"/>", 0.25)]
    [TestCase("Documentation", "<foaf:page rdf:resource=\"https://example.org/docs\"/>", 0.25)]
    [TestCase("Status", "<adms:status rdf:resource=\"http://publications.europa.eu/resource/authority/distribution-status/COMPLETED\"/>", 0.25)]
    public async Task Given_valid_property_When_Scoring_Then_indicator_passes_with_weight(string indicator, string properties, double expectedWeight)
    {
        // Act
        var result = await ScoreAsync(properties, accessible: true);

        // Assert
        using var _ = new AssertionScope();
        var rule = result.Results.Single(r => r.Indicator == indicator);
        rule.Passed.Should().BeTrue();
        rule.Score.Should().Be(expectedWeight);
        rule.Detail.Should().BeNull();
    }

    [TestCaseSource(nameof(Indicators))]
    public async Task Given_missing_property_When_Scoring_Then_indicator_fails(string indicator)
    {
        // Act
        var result = await ScoreAsync(string.Empty, accessible: true);

        // Assert
        using var _ = new AssertionScope();
        var rule = result.Results.Single(r => r.Indicator == indicator);
        rule.Passed.Should().BeFalse();
        rule.Score.Should().Be(0);
        rule.Detail.Should().NotBeNullOrWhiteSpace();
    }

    [TestCase("Access URL", "<dcat:accessURL>not a url</dcat:accessURL>")]
    [TestCase("Access URL accessibility test", "<dcat:accessURL>not a url</dcat:accessURL>")]
    [TestCase("Download URL", "<dcat:downloadURL>not a url</dcat:downloadURL>")]
    [TestCase("Download URL accessibility test", "<dcat:downloadURL>not a url</dcat:downloadURL>")]
    [TestCase("Format from vocabulary", "<dct:format>CSV</dct:format>")]
    [TestCase("Format from vocabulary", $"<dct:format rdf:resource=\"{FileType}UNKNOWN_FORMAT\"/>")]
    [TestCase("Format from vocabulary", "<dct:format rdf:resource=\"https://example.org/format/CSV\"/>")]
    [TestCase("Non-proprietary", $"<dct:format rdf:resource=\"{FileType}XLS\"/>")]
    [TestCase("Non-proprietary", "<dct:format>CSV</dct:format>")]
    [TestCase("Machine readable", $"<dct:format rdf:resource=\"{FileType}PDF\"/>")]
    [TestCase("Machine readable", "<dct:format>CSV</dct:format>")]
    [TestCase("Media type from vocabulary", $"<dcat:mediaType rdf:resource=\"{Iana}application/x-unknown\"/>")]
    [TestCase("License vocabulary", "<dct:license rdf:resource=\"https://example.org/licence\"/>")]
    [TestCase("License vocabulary", $"<dct:license rdf:resource=\"{Licence}\"/>")]
    public async Task Given_invalid_property_value_When_Scoring_Then_indicator_fails(string indicator, string properties)
    {
        // Act
        var result = await ScoreAsync(properties, accessible: true);

        // Assert
        using var _ = new AssertionScope();
        var rule = result.Results.Single(r => r.Indicator == indicator);
        rule.Passed.Should().BeFalse();
        rule.Score.Should().Be(0);
        rule.Detail.Should().NotBeNullOrWhiteSpace();
    }

    [TestCase("Access URL accessibility test", "Access URL", "<dcat:accessURL rdf:resource=\"https://example.org/access\"/>")]
    [TestCase("Download URL accessibility test", "Download URL", "<dcat:downloadURL rdf:resource=\"https://example.org/data.csv\"/>")]
    public async Task Given_unreachable_url_When_Scoring_Then_accessibility_test_fails_but_url_indicator_passes(
        string accessibilityIndicator, string urlIndicator, string properties)
    {
        // Act
        var result = await ScoreAsync(properties, accessible: false);

        // Assert
        using var _ = new AssertionScope();
        result.Results.Single(r => r.Indicator == accessibilityIndicator).Passed.Should().BeFalse();
        result.Results.Single(r => r.Indicator == urlIndicator).Passed.Should().BeTrue();
    }

    [TestCase("<dcat:accessURL>not a url</dcat:accessURL>")]
    [TestCase("<dcat:downloadURL>not a url</dcat:downloadURL>")]
    public async Task Given_invalid_url_When_Scoring_Then_accessibility_is_not_checked(string properties)
    {
        // Arrange
        var checker = new FakeAccessibilityChecker(true);

        // Act
        await ScoreAsync(properties, checker);

        // Assert
        checker.CheckedUrls.Should().BeEmpty();
    }

    [Test]
    public async Task Given_reachable_second_url_When_Scoring_Then_access_url_accessibility_test_passes()
    {
        // Arrange
        var checker = new SelectiveAccessibilityChecker("https://example.org/b");
        const string properties = """
            <dcat:accessURL rdf:resource="https://example.org/a"/>
            <dcat:accessURL rdf:resource="https://example.org/b"/>
            """;

        // Act
        var result = await ScoreAsync(properties, checker);

        // Assert
        result.Results.Single(r => r.Indicator == "Access URL accessibility test").Passed.Should().BeTrue();
    }

    [TestCase("JPEG", false, false)]
    [TestCase("XLS", false, true)]
    [TestCase("PDF", true, false)]
    [TestCase("CSV", true, true)]
    public async Task Given_format_from_vocabulary_When_Scoring_Then_flags_are_evaluated(string code, bool nonProprietary, bool machineReadable)
    {
        // Act
        var result = await ScoreAsync($"<dct:format rdf:resource=\"{FileType}{code}\"/>", accessible: true);

        // Assert
        using var _ = new AssertionScope();
        result.Results.Single(r => r.Indicator == "Format from vocabulary").Passed.Should().BeTrue();
        result.Results.Single(r => r.Indicator == "Non-proprietary").Passed.Should().Be(nonProprietary);
        result.Results.Single(r => r.Indicator == "Machine readable").Passed.Should().Be(machineReadable);
    }

    private static Task<DistributionScore> ScoreAsync(string properties, bool accessible) =>
        ScoreAsync(properties, new FakeAccessibilityChecker(accessible));

    private static async Task<DistributionScore> ScoreAsync(string properties, IUrlAccessibilityChecker checker)
    {
        var subject = new DistributionScorer(checker, new DefaultDistributionVocabularies());
        var rdf = $"""
            <?xml version="1.0" encoding="utf-8"?>
            <rdf:RDF xmlns:rdf="http://www.w3.org/1999/02/22-rdf-syntax-ns#"
                     xmlns:dcat="http://www.w3.org/ns/dcat#"
                     xmlns:dct="http://purl.org/dc/terms/"
                     xmlns:foaf="http://xmlns.com/foaf/0.1/"
                     xmlns:adms="http://www.w3.org/ns/adms#">
              <dcat:Distribution rdf:about="https://example.org/distribution/1">
                {properties}
              </dcat:Distribution>
            </rdf:RDF>
            """;
        await using var stream = RdfHelper.ToStream(rdf);
        var report = await subject.ScoreAsync(stream, CancellationToken.None);
        return report.Distributions.Single();
    }

    private sealed class SelectiveAccessibilityChecker(params string[] reachable) : IUrlAccessibilityChecker
    {
        public Task<bool> IsAccessibleAsync(string url, CancellationToken cancellationToken) =>
            Task.FromResult(reachable.Contains(url));
    }
}
