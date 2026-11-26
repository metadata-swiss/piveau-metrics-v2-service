using Bfs.Iop.MetricsV2.Abstractions.Distributions;
using Bfs.Iop.MetricsV2.Abstractions.Distributions.Enums;
using static Bfs.Iop.MetricsV2.Business.Distributions.RdfNamespaces;

namespace Bfs.Iop.MetricsV2.Business.Distributions.Rules;

public enum FileTypeRequirement
{
    FromVocabulary,
    NonProprietary,
    MachineReadable,
}

public sealed class FileTypeRule(
    MetricDimension dimension,
    string indicator,
    double weight,
    FileTypeRequirement requirement) : DistributionRule(dimension, indicator, "dct:format", DcatApImportance.Recommended, weight)
{
    public override Task<DistributionRuleOutcome> EvaluateAsync(
        DistributionContext context,
        DistributionRuleServices services,
        CancellationToken cancellationToken)
    {
        var entries = context.GetValues(Dct + "format")
            .Select(services.Vocabularies.TryFindFileType)
            .OfType<FileTypeEntry>()
            .ToList();

        if (entries.Count == 0)
        {
            return Task.FromResult(DistributionRuleOutcome.Fail("dct:format is not from the EU file-type vocabulary."));
        }

        var outcome = entries.Any(Satisfies)
            ? DistributionRuleOutcome.Pass()
            : DistributionRuleOutcome.Fail($"Format does not satisfy '{Indicator}'.");
        return Task.FromResult(outcome);
    }

    private bool Satisfies(FileTypeEntry entry) => requirement switch
    {
        FileTypeRequirement.FromVocabulary => true,
        FileTypeRequirement.NonProprietary => entry.NonProprietary,
        FileTypeRequirement.MachineReadable => entry.MachineReadable,
        _ => throw new ArgumentOutOfRangeException(nameof(requirement), requirement, null),
    };
}
