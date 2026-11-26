using Bfs.Iop.MetricsV2.Abstractions.Distributions.Enums;
using Bfs.Iop.MetricsV2.Business.Extensions;

namespace Bfs.Iop.MetricsV2.Business.Distributions.Rules;

public sealed class ValidUrlRule(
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
        var values = context.GetValues(predicate);
        if (values.Count == 0)
        {
            return Task.FromResult(DistributionRuleOutcome.Fail($"{Property} is not set."));
        }

        var outcome = values.Any(v => v.IsValidHttpUrl())
            ? DistributionRuleOutcome.Pass()
            : DistributionRuleOutcome.Fail("No value is a valid URL.");
        return Task.FromResult(outcome);
    }
}
