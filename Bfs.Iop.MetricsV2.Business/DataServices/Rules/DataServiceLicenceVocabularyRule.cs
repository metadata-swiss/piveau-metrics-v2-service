using Bfs.Iop.MetricsV2.Abstractions.Distributions.Enums;
using static Bfs.Iop.MetricsV2.Business.Distributions.RdfNamespaces;

namespace Bfs.Iop.MetricsV2.Business.DataServices.Rules;

public sealed class DataServiceLicenceVocabularyRule(
    MetricDimension dimension,
    string indicator,
    DcatApImportance importance,
    double weight) : DataServiceRule(dimension, indicator, "dct:license", importance, weight)
{
    public override Task<DataServiceRuleOutcome> EvaluateAsync(
        DataServiceContext context,
        DataServiceRuleServices services,
        CancellationToken cancellationToken)
    {
        var values = context.GetValues(Dct + "license");
        if (values.Count == 0)
        {
            return Task.FromResult(DataServiceRuleOutcome.Fail("Property is not set."));
        }

        var outcome = values.Any(services.Vocabularies.IsLicenceFromVocabulary)
            ? DataServiceRuleOutcome.Pass()
            : DataServiceRuleOutcome.Fail("No value is from the DCAT-AP CH licence vocabulary.");
        return Task.FromResult(outcome);
    }
}
