using Bfs.Iop.MetricsV2.Abstractions.Distributions.Enums;

namespace Bfs.Iop.MetricsV2.Abstractions.DataServices;

public sealed record DataServiceRuleResult(
    MetricDimension Dimension,
    string Indicator,
    string Property,
    DcatApImportance Importance,
    double Weight,
    bool Passed,
    double Score,
    string? Detail);

public sealed record DataServiceScore(
    string DataServiceUri,
    double Score,
    double MaxScore,
    IReadOnlyList<DataServiceRuleResult> Results);

public sealed record DataServiceScoreReport(
    int DataServiceCount,
    double AverageScore,
    double MaxScore,
    IReadOnlyList<DataServiceScore> DataServices);
