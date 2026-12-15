using Bfs.Iop.MetricsV2.Abstractions.Distributions.Enums;
using Bfs.Iop.MetricsV2.Business.Distributions.Rules;
using static Bfs.Iop.MetricsV2.Business.Distributions.RdfNamespaces;

namespace Bfs.Iop.MetricsV2.Business.DataServices.Rules;

public sealed class DataServiceFileTypeVocabularyRule(
    MetricDimension dimension,
    string indicator,
    DcatApImportance importance,
    double weight) : DataServiceRule(dimension, indicator, "dct:format", importance, weight)
{
    public override async Task<DistributionRuleOutcome> EvaluateAsync(
        DataServiceContext context,
        DataServiceRuleServices services,
        CancellationToken cancellationToken)
    {
        var formats = context.GetValues(Dct + "format");
        if (formats.Count == 0)
        {
            return DistributionRuleOutcome.Fail("dct:format is not set.");
        }

        foreach (var format in formats)
        {
            if (await services.Vocabularies.TryFindFileTypeAsync(format, cancellationToken) is not null)
            {
                return DistributionRuleOutcome.Pass();
            }
        }

        return DistributionRuleOutcome.Fail("dct:format is not from the EU file-type vocabulary.");
    }
}
