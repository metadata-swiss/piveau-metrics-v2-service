using AwesomeAssertions;
using AwesomeAssertions.Execution;
using Bfs.Iop.MetricsV2.Abstractions.Distributions;
using Bfs.Iop.MetricsV2.Abstractions.Distributions.Enums;
using Bfs.Iop.MetricsV2.Business.Distributions;

namespace Bfs.Iop.MetricsV2.Business.Tests.Distributions;

[TestFixture(TestOf = typeof(DistributionRules))]
internal sealed class DistributionRulesTests
{
    [Test]
    public void Given_rule_set_When_Summing_weights_Then_max_score_is_7_5()
    {
        // Act
        var result = DistributionRules.MaxScore;

        // Assert
        result.Should().Be(7.5);
    }

    [Test]
    public void Given_rule_set_When_Counting_Then_twenty_rules_exist()
    {
        // Assert
        DistributionRules.All.Should().HaveCount(20);
    }

    [TestCase(MetricDimension.Findability, 1.25)]
    [TestCase(MetricDimension.Accessibility, 2.75)]
    [TestCase(MetricDimension.Interoperability, 1.75)]
    [TestCase(MetricDimension.Reusability, 1.75)]
    public void Given_dimension_When_Summing_weights_Then_weight_matches_specification(MetricDimension dimension, double expected)
    {
        // Act
        var result = DistributionRules.All.Where(r => r.Dimension == dimension).Sum(r => r.Weight);

        // Assert
        result.Should().Be(expected);
    }

    [Test]
    public void Given_rule_set_When_Checking_importance_Then_weights_are_consistent()
    {
        // Assert
        using var _ = new AssertionScope();
        DistributionRules.All.Where(r => r.Importance == DcatApImportance.Recommended)
            .Should().OnlyContain(r => r.Weight == 0.5);
        DistributionRules.All.Where(r => r.Importance == DcatApImportance.Optional)
            .Should().OnlyContain(r => r.Weight == 0.25);
    }
}
