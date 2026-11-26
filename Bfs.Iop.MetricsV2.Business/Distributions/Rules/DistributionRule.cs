using Bfs.Iop.MetricsV2.Abstractions.Distributions.Enums;

namespace Bfs.Iop.MetricsV2.Business.Distributions.Rules;

public abstract class DistributionRule(
    MetricDimension dimension,
    string indicator,
    string property,
    DcatApImportance importance,
    double weight)
{
    public MetricDimension Dimension { get; } = dimension;

    public string Indicator { get; } = indicator;

    public string Property { get; } = property;

    public DcatApImportance Importance { get; } = importance;

    public double Weight { get; } = weight;

    public abstract Task<DistributionRuleOutcome> EvaluateAsync(
        DistributionContext context,
        DistributionRuleServices services,
        CancellationToken cancellationToken);
}
