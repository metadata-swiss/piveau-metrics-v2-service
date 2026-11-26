using Bfs.Iop.MetricsV2.Abstractions.Distributions;
using Bfs.Iop.MetricsV2.Abstractions.Distributions.Enums;

namespace Bfs.Iop.MetricsV2.Business.Distributions.Rules;

public enum VocabularyKind
{
    IanaMediaType,
    EuLicence,
}

public sealed class VocabularyValueRule(
    MetricDimension dimension,
    string indicator,
    string property,
    DcatApImportance importance,
    double weight,
    string predicate,
    VocabularyKind vocabulary) : DistributionRule(dimension, indicator, property, importance, weight)
{
    public override Task<DistributionRuleOutcome> EvaluateAsync(
        DistributionContext context,
        DistributionRuleServices services,
        CancellationToken cancellationToken)
    {
        var values = context.GetValues(predicate);
        if (values.Count == 0)
        {
            return Task.FromResult(DistributionRuleOutcome.Fail("Property is not set."));
        }

        var outcome = values.Any(v => IsFromVocabulary(services.Vocabularies, v))
            ? DistributionRuleOutcome.Pass()
            : DistributionRuleOutcome.Fail($"No value is a {Expectation}.");
        return Task.FromResult(outcome);
    }

    private string Expectation => vocabulary switch
    {
        VocabularyKind.IanaMediaType => "IANA media type",
        VocabularyKind.EuLicence => "EU licence vocabulary",
        _ => throw new ArgumentOutOfRangeException(nameof(vocabulary), vocabulary, null),
    };

    private bool IsFromVocabulary(IDistributionVocabulary vocabularies, string value) => vocabulary switch
    {
        VocabularyKind.IanaMediaType => vocabularies.IsIanaMediaType(value),
        VocabularyKind.EuLicence => vocabularies.IsLicenceFromVocabulary(value),
        _ => throw new ArgumentOutOfRangeException(nameof(vocabulary), vocabulary, null),
    };
}
