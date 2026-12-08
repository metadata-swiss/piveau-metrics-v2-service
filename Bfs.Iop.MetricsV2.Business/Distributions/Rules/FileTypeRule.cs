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
    public override async Task<DistributionRuleOutcome> EvaluateAsync(
        DistributionContext context,
        DistributionRuleServices services,
        CancellationToken cancellationToken)
    {
        var entries = new List<FileTypeEntry>();
        foreach (var format in context.GetValues(Dct + "format"))
        {
            if (await services.Vocabularies.TryFindFileTypeAsync(format, cancellationToken) is { } entry)
            {
                entries.Add(entry);
            }
        }

        if (entries.Count == 0)
        {
            return DistributionRuleOutcome.Fail("dct:format is not from the EU file-type vocabulary.");
        }

        return entries.Any(Satisfies)
            ? DistributionRuleOutcome.Pass()
            : DistributionRuleOutcome.Fail($"Format does not satisfy '{Indicator}'.");
    }

    private bool Satisfies(FileTypeEntry entry) => requirement switch
    {
        FileTypeRequirement.FromVocabulary => true,
        FileTypeRequirement.NonProprietary => entry.NonProprietary,
        FileTypeRequirement.MachineReadable => entry.MachineReadable,
        _ => throw new ArgumentOutOfRangeException(nameof(requirement), requirement, null),
    };
}
