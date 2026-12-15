using Bfs.Iop.MetricsV2.Abstractions.Distributions;
using Bfs.Iop.MetricsV2.Abstractions.Distributions.Enums;
using Bfs.Iop.MetricsV2.Business.Distributions.Rules;

namespace Bfs.Iop.MetricsV2.Business.DataServices.Rules;

public sealed record DataServiceRuleServices(
    IUrlAccessibilityChecker AccessibilityChecker,
    IDistributionVocabulary Vocabularies);

public abstract class DataServiceRule(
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
        DataServiceContext context,
        DataServiceRuleServices services,
        CancellationToken cancellationToken);
}
