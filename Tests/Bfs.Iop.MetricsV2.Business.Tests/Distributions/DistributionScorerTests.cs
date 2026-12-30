using AwesomeAssertions;
using AwesomeAssertions.Execution;
using Bfs.Iop.MetricsV2.Abstractions.Distributions;
using Bfs.Iop.MetricsV2.Business.Distributions;
using Bfs.Iop.MetricsV2.Business.Tests.Helpers;
using VDS.RDF.Parsing;

namespace Bfs.Iop.MetricsV2.Business.Tests.Distributions;

[TestFixture(TestOf = typeof(DistributionScorer))]
internal sealed class DistributionScorerTests
{
    [TestCase("http://dcat-ap.ch/vocabulary/licenses/terms_by", 0.50)]
    [TestCase("http://publications.europa.eu/resource/authority/licence/CC_BY_4_0", 0.0)]
    public async Task HttpsCsv_LicencePresenceAndVocabularyAreScoredSeparately(string iri, double vocabularyScore)
    {
        using var stream = RdfHelper.ToStream($"""
            <rdf:RDF xmlns:rdf="http://www.w3.org/1999/02/22-rdf-syntax-ns#"
                     xmlns:dcat="http://www.w3.org/ns/dcat#" xmlns:dct="http://purl.org/dc/terms/">
              <dcat:Distribution>
                <dct:format rdf:resource="https://publications.europa.eu/resource/authority/file-type/CSV"/>
                <dct:license rdf:resource="{iri}"/>
              </dcat:Distribution>
            </rdf:RDF>
            """);
        var report = await CreateSubject(accessible: false).ScoreAsync(stream, CancellationToken.None);
        var results = report.Distributions.Single().Results.ToDictionary(r => r.Indicator);
        foreach (var indicator in new[] { "Format from vocabulary", "Non-proprietary", "Machine readable", "License information" })
        {
            Assert.That(results[indicator].Score, Is.EqualTo(0.5), indicator);
        }
        Assert.That(results["License vocabulary"].Score, Is.EqualTo(vocabularyScore));
    }

    [Test]
    public async Task Given_full_distribution_and_reachable_urls_When_Scoring_Then_max_score_is_reached()
    {
        // Arrange
        var subject = CreateSubject(accessible: true);
        await using var stream = RdfHelper.ToStream(RdfHelper.FullDistributionRdf);

        // Act
        var result = await subject.ScoreAsync(stream, CancellationToken.None);

        // Assert
        using var _ = new AssertionScope();
        result.DistributionCount.Should().Be(1);
        result.MaxScore.Should().Be(7.5);
        result.AverageScore.Should().Be(7.5);
        result.Distributions.Single().DistributionUri.Should().Be("https://example.org/distribution/1");
        result.Distributions.Single().Results.Should().HaveCount(20).And.OnlyContain(r => r.Passed);
    }

    [Test]
    public async Task Given_full_distribution_and_unreachable_urls_When_Scoring_Then_accessibility_tests_fail()
    {
        // Arrange
        var subject = CreateSubject(accessible: false);
        await using var stream = RdfHelper.ToStream(RdfHelper.FullDistributionRdf);

        // Act
        var result = await subject.ScoreAsync(stream, CancellationToken.None);

        // Assert
        using var _ = new AssertionScope();
        var distribution = result.Distributions.Single();
        distribution.Score.Should().Be(7.0);
        distribution.Results.Where(r => !r.Passed).Select(r => r.Indicator).Should().BeEquivalentTo(
            "Access URL accessibility test", "Download URL accessibility test");
    }

    [Test]
    public async Task Given_empty_distribution_When_Scoring_Then_score_is_zero()
    {
        // Arrange
        var checker = new FakeAccessibilityChecker(true);
        var subject = new DistributionScorer(checker, TestVocabulary.Create());
        await using var stream = RdfHelper.ToStream(RdfHelper.EmptyDistributionRdf);

        // Act
        var result = await subject.ScoreAsync(stream, CancellationToken.None);

        // Assert
        using var _ = new AssertionScope();
        result.Distributions.Single().Score.Should().Be(0);
        result.Distributions.Single().Results.Should().OnlyContain(r => !r.Passed && r.Score == 0);
        checker.CheckedUrls.Should().BeEmpty();
    }

    [Test]
    public async Task Given_dataset_with_linked_distributions_When_Scoring_Then_all_distributions_are_found()
    {
        // Arrange
        var subject = CreateSubject(accessible: true);
        await using var stream = RdfHelper.ToStream(RdfHelper.DatasetWithTwoDistributionsRdf);

        // Act
        var result = await subject.ScoreAsync(stream, CancellationToken.None);

        // Assert
        using var _ = new AssertionScope();
        result.DistributionCount.Should().Be(2);
        result.Distributions.Select(d => d.DistributionUri).Should().BeEquivalentTo(
            "https://example.org/distribution/a", "https://example.org/distribution/b");
        result.Distributions.Single(d => d.DistributionUri.EndsWith("/a")).Score.Should().Be(1.25);
        result.Distributions.Single(d => d.DistributionUri.EndsWith("/b")).Score.Should().Be(0.25);
        result.AverageScore.Should().Be(0.75);
    }

    [Test]
    public async Task Given_document_without_distributions_When_Scoring_Then_report_is_empty()
    {
        // Arrange
        var subject = CreateSubject(accessible: true);
        await using var stream = RdfHelper.ToStream("""<rdf:RDF xmlns:rdf="http://www.w3.org/1999/02/22-rdf-syntax-ns#"/>""");

        // Act
        var result = await subject.ScoreAsync(stream, CancellationToken.None);

        // Assert
        using var _ = new AssertionScope();
        result.DistributionCount.Should().Be(0);
        result.AverageScore.Should().Be(0);
        result.Distributions.Should().BeEmpty();
    }

    [Test]
    public async Task Given_invalid_rdf_When_Scoring_Then_RdfParseException_is_thrown()
    {
        // Arrange
        var subject = CreateSubject(accessible: true);
        await using var stream = RdfHelper.ToStream("this is not rdf");

        // Act
        var act = () => subject.ScoreAsync(stream, CancellationToken.None);

        // Assert
        await act.Should().ThrowAsync<RdfParseException>();
    }

    private static DistributionScorer CreateSubject(bool accessible) =>
        new(new FakeAccessibilityChecker(accessible), TestVocabulary.Create());
}
