using Bfs.Iop.MetricsV2.Abstractions.Distributions.Enums;
using Bfs.Iop.MetricsV2.Business.Extensions;

namespace Bfs.Iop.MetricsV2.Business.Distributions.Rules;

public sealed class ReachableUrlRule(
    MetricDimension dimension,
    string indicator,
    string property,
    DcatApImportance importance,
    double weight,
    string predicate) : DistributionRule(dimension, indicator, property, importance, weight)
{
    public override async Task<DistributionRuleOutcome> EvaluateAsync(
        DistributionContext context,
        DistributionRuleServices services,
        CancellationToken cancellationToken)
    {
        var urls = context.GetValues(predicate).Where(v => v.IsValidHttpUrl()).ToList();
        if (urls.Count == 0)
        {
            return DistributionRuleOutcome.Fail($"{Property} has no valid URL.");
        }

        foreach (var url in urls)
        {
            if (await services.AccessibilityChecker.IsAccessibleAsync(url, cancellationToken))
            {
                return DistributionRuleOutcome.Pass();
            }
        }

        return DistributionRuleOutcome.Fail($"No {Property} returned HTTP 2xx on HEAD.");
    }
}
