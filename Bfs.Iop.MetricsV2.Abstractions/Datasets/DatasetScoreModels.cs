using Bfs.Iop.MetricsV2.Abstractions.Distributions.Enums;

namespace Bfs.Iop.MetricsV2.Abstractions.Datasets;

public sealed record DatasetRuleResult(
    MetricDimension Dimension,
    string Indicator,
    string Property,
    DcatApImportance Importance,
    double Weight,
    bool Passed,
    double Score,
    string? Detail);

public sealed record DatasetScore(
    string DatasetUri,
    double Score,
    double MaxScore,
    IReadOnlyList<DatasetRuleResult> Results);

public sealed record DatasetScoreReport(
    int DatasetCount,
    double AverageScore,
    double MaxScore,
    IReadOnlyList<DatasetScore> Datasets);
