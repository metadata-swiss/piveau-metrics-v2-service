using Bfs.Iop.MetricsV2.Abstractions.Distributions.Enums;

namespace Bfs.Iop.MetricsV2.Abstractions.Distributions;

public sealed record DistributionRuleResult(
    MetricDimension Dimension,
    string Indicator,
    string Property,
    DcatApImportance Importance,
    double Weight,
    bool Passed,
    double Score,
    string? Detail);