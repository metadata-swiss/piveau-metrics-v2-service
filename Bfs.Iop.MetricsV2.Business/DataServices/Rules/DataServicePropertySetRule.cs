using Bfs.Iop.MetricsV2.Abstractions.Distributions.Enums;

namespace Bfs.Iop.MetricsV2.Business.DataServices.Rules;

public sealed class DataServicePropertySetRule(
    MetricDimension dimension,
    string indicator,
    string property,
    DcatApImportance importance,
    double weight,
    string predicate) : DataServiceRule(dimension, indicator, property, importance, weight)
{
    public override Task<DataServiceRuleOutcome> EvaluateAsync(
        DataServiceContext context,
        DataServiceRuleServices services,
        CancellationToken cancellationToken)
    {
        var outcome = context.HasProperty(predicate)
            ? DataServiceRuleOutcome.Pass()
            : DataServiceRuleOutcome.Fail($"{Property} is not set.");
        return Task.FromResult(outcome);
    }
}
