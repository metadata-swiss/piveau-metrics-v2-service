using Bfs.Iop.MetricsV2.Abstractions.Distributions;
using Bfs.Iop.MetricsV2.Abstractions.Distributions.Enums;

namespace Bfs.Iop.MetricsV2.Business.Distributions.Rules;

public enum VocabularyKind
{
    IanaMediaType,
    DcatApChLicence,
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
    public override async Task<DistributionRuleOutcome> EvaluateAsync(
        DistributionContext context,
        DistributionRuleServices services,
        CancellationToken cancellationToken)
    {
        var values = context.GetValues(predicate);
        if (values.Count == 0)
        {
            return DistributionRuleOutcome.Fail("Property is not set.");
        }

        foreach (var value in values)
        {
            if (await IsFromVocabularyAsync(services.Vocabularies, value, cancellationToken))
            {
                return DistributionRuleOutcome.Pass();
            }
        }

        return DistributionRuleOutcome.Fail($"No value is a {Expectation}.");
    }

    private string Expectation => vocabulary switch
    {
        VocabularyKind.IanaMediaType => "IANA media type",
        VocabularyKind.DcatApChLicence => "DCAT-AP CH licence IRI",
        _ => throw new ArgumentOutOfRangeException(nameof(vocabulary), vocabulary, null),
    };

    private Task<bool> IsFromVocabularyAsync(IDistributionVocabulary vocabularies, string value, CancellationToken cancellationToken) => vocabulary switch
    {
        VocabularyKind.IanaMediaType => vocabularies.IsIanaMediaTypeAsync(value, cancellationToken),
        VocabularyKind.DcatApChLicence => Task.FromResult(vocabularies.IsLicenceFromVocabulary(value)),
        _ => throw new ArgumentOutOfRangeException(nameof(vocabulary), vocabulary, null),
    };
}
