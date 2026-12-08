namespace Bfs.Iop.MetricsV2.Abstractions.Distributions;

public sealed record DistributionScore(
string DistributionUri,
double Score,
double MaxScore,
IReadOnlyList<DistributionRuleResult> Results);
