using Bfs.Iop.MetricsV2.Abstractions.Distributions.Enums;
using Bfs.Iop.MetricsV2.Business.Extensions;

namespace Bfs.Iop.MetricsV2.Business.DataServices.Rules;

public sealed class DataServiceReachableUrlRule(
    MetricDimension dimension,
    string indicator,
    string property,
    DcatApImportance importance,
    double weight,
    string predicate) : DataServiceRule(dimension, indicator, property, importance, weight)
{
    public override async Task<DataServiceRuleOutcome> EvaluateAsync(
        DataServiceContext context,
        DataServiceRuleServices services,
        CancellationToken cancellationToken)
    {
        var urls = context.GetValues(predicate).Where(v => v.IsValidHttpUrl()).ToList();
        if (urls.Count == 0)
        {
            return DataServiceRuleOutcome.Fail($"{Property} has no valid URL.");
        }

        foreach (var url in urls)
        {
            if (await services.AccessibilityChecker.IsAccessibleAsync(url, cancellationToken))
            {
                return DataServiceRuleOutcome.Pass();
            }
        }

        return DataServiceRuleOutcome.Fail($"No {Property} returned HTTP 2xx on HEAD.");
    }
}
