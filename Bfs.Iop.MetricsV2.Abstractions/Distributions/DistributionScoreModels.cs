namespace Bfs.Iop.MetricsV2.Abstractions.Distributions;

public enum MetricDimension
{
    Findability,
    Accessibility,
    Interoperability,
    Reusability
}

public enum DcatApImportance
{
    Mandatory,
    Recommended,
    Optional
}

public sealed record DistributionRuleResult(
    MetricDimension Dimension,
    string Indicator,
    string Property,
    DcatApImportance Importance,
    double Weight,
    bool Passed,
    double Score,
    string? Detail);

public sealed record DistributionScore(
    string DistributionUri,
    double Score,
    double MaxScore,
    IReadOnlyList<DistributionRuleResult> Results);

public sealed record DistributionScoreReport(
    int DistributionCount,
    double AverageScore,
    double MaxScore,
    IReadOnlyList<DistributionScore> Distributions);
