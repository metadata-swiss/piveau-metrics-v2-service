namespace Bfs.Iop.MetricsV2.Abstractions.Distributions;

public sealed record DistributionScoreReport(
    int DistributionCount,
    double AverageScore,
    double MaxScore,
    IReadOnlyList<DistributionScore> Distributions);
