using Bfs.Iop.MetricsV2.Abstractions.Distributions.Enums;

namespace Bfs.Iop.MetricsV2.Business.Distributions.Rules;

public sealed class PropertySetRule(
    MetricDimension dimension,
    string indicator,
    string property,
    DcatApImportance importance,
    double weight,
    string predicate) : DistributionRule(dimension, indicator, property, importance, weight)
{
    public override Task<DistributionRuleOutcome> EvaluateAsync(
        DistributionContext context,
        DistributionRuleServices services,
        CancellationToken cancellationToken)
    {
        var outcome = context.HasProperty(predicate)
            ? DistributionRuleOutcome.Pass()
            : DistributionRuleOutcome.Fail($"{Property} is not set.");
        return Task.FromResult(outcome);
    }
}
