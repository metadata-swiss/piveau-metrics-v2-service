using Bfs.Iop.MetricsV2.Abstractions.Distributions.Enums;
using Bfs.Iop.MetricsV2.Business.Distributions.Rules;
using Bfs.Iop.MetricsV2.Business.Extensions;

namespace Bfs.Iop.MetricsV2.Business.DataServices.Rules;

public sealed class DataServiceValidUrlRule(
    MetricDimension dimension,
    string indicator,
    string property,
    DcatApImportance importance,
    double weight,
    string predicate) : DataServiceRule(dimension, indicator, property, importance, weight)
{
    public override Task<DistributionRuleOutcome> EvaluateAsync(
        DataServiceContext context,
        DataServiceRuleServices services,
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
