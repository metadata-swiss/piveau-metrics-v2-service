using Bfs.Iop.MetricsV2.Abstractions.Distributions;
using static Bfs.Iop.MetricsV2.Business.Distributions.RdfNamespaces;

namespace Bfs.Iop.MetricsV2.Business.Distributions;

public delegate Task<(bool Passed, string? Detail)> DistributionRuleCheck(
    DistributionContext context,
    DistributionRuleServices services,
    CancellationToken cancellationToken);

public sealed record DistributionRuleServices(
    IUrlAccessibilityChecker AccessibilityChecker,
    IDistributionVocabularies Vocabularies);

public sealed record DistributionRule(
    MetricDimension Dimension,
    string Indicator,
    string Property,
    DcatApImportance Importance,
    double Weight,
    DistributionRuleCheck Check);

/// <summary>Distribution rule set (maximum score 7.5) as defined by the metrics v2 specification.</summary>
public static class DistributionRules
{
    public static IReadOnlyList<DistributionRule> All { get; } =
    [
        // Findability
        Set(MetricDimension.Findability, "Description", "dct:description", DcatApImportance.Recommended, 0.50, Dct + "description"),
        Set(MetricDimension.Findability, "Title", "dct:title", DcatApImportance.Optional, 0.25, Dct + "title"),
        Set(MetricDimension.Findability, "Date of issue", "dct:issued", DcatApImportance.Optional, 0.25, Dct + "issued"),
        Set(MetricDimension.Findability, "Modification date", "dct:modified", DcatApImportance.Optional, 0.25, Dct + "modified"),

        // Accessibility
        ValidUrl(MetricDimension.Accessibility, "Access URL", "dcat:accessURL", DcatApImportance.Mandatory, 1.00, Dcat + "accessURL"),
        Set(MetricDimension.Accessibility, "Format", "dct:format", DcatApImportance.Recommended, 0.50, Dct + "format"),
        Reachable(MetricDimension.Accessibility, "Access URL accessibility test", "dcat:accessURL", DcatApImportance.Mandatory, 0.25, Dcat + "accessURL"),
        ValidUrl(MetricDimension.Accessibility, "Download URL", "dcat:downloadURL", DcatApImportance.Optional, 0.25, Dcat + "downloadURL"),
        Reachable(MetricDimension.Accessibility, "Download URL accessibility test", "dcat:downloadURL", DcatApImportance.Optional, 0.25, Dcat + "downloadURL"),
        Set(MetricDimension.Accessibility, "Media type", "dcat:mediaType", DcatApImportance.Optional, 0.25, Dcat + "mediaType"),
        Set(MetricDimension.Accessibility, "File size", "dcat:byteSize", DcatApImportance.Optional, 0.25, Dcat + "byteSize"),

        // Interoperability
        FileType(MetricDimension.Interoperability, "Format from vocabulary", 0.50, _ => true),
        FileType(MetricDimension.Interoperability, "Non-proprietary", 0.50, e => e.NonProprietary),
        FileType(MetricDimension.Interoperability, "Machine readable", 0.50, e => e.MachineReadable),
        new(MetricDimension.Interoperability, "Media type from vocabulary", "dcat:mediaType", DcatApImportance.Optional, 0.25,
            (ctx, s, _) => Task.FromResult(AnyValue(ctx.GetValues(Dcat + "mediaType"), s.Vocabularies.IsIanaMediaType, "IANA media type"))),

        // Reusability
        Set(MetricDimension.Reusability, "License information", "dct:license", DcatApImportance.Recommended, 0.50, Dct + "license"),
        new(MetricDimension.Reusability, "License vocabulary", "dct:license", DcatApImportance.Recommended, 0.50,
            (ctx, s, _) => Task.FromResult(AnyValue(ctx.GetValues(Dct + "license"), s.Vocabularies.IsLicenceFromVocabulary, "EU licence vocabulary"))),
        Set(MetricDimension.Reusability, "Rights", "dct:rights", DcatApImportance.Optional, 0.25, Dct + "rights"),
        Set(MetricDimension.Reusability, "Documentation", "foaf:page", DcatApImportance.Optional, 0.25, Foaf + "page"),
        Set(MetricDimension.Reusability, "Status", "adms:status", DcatApImportance.Optional, 0.25, Adms + "status"),
    ];

    public static double MaxScore { get; } = All.Sum(r => r.Weight);

    private static DistributionRule Set(MetricDimension d, string indicator, string property, DcatApImportance importance, double weight, string predicate) =>
        new(d, indicator, property, importance, weight, (ctx, _, _) =>
        {
            var passed = ctx.HasProperty(predicate);
            return Task.FromResult((passed, passed ? null : $"{property} is not set."));
        });

    private static DistributionRule ValidUrl(MetricDimension d, string indicator, string property, DcatApImportance importance, double weight, string predicate) =>
        new(d, indicator, property, importance, weight, (ctx, _, _) =>
        {
            var values = ctx.GetValues(predicate);
            if (values.Count == 0)
            {
                return Task.FromResult<(bool, string?)>((false, $"{property} is not set."));
            }

            return Task.FromResult(AnyValue(values, UrlValidator.IsValidHttpUrl, "valid URL"));
        });

    private static DistributionRule Reachable(MetricDimension d, string indicator, string property, DcatApImportance importance, double weight, string predicate) =>
        new(d, indicator, property, importance, weight, async (ctx, s, ct) =>
        {
            var urls = ctx.GetValues(predicate).Where(UrlValidator.IsValidHttpUrl).ToList();
            if (urls.Count == 0)
            {
                return (false, $"{property} has no valid URL.");
            }

            foreach (var url in urls)
            {
                if (await s.AccessibilityChecker.IsAccessibleAsync(url, ct))
                {
                    return (true, null);
                }
            }

            return (false, $"No {property} returned HTTP 2xx on HEAD.");
        });

    private static DistributionRule FileType(MetricDimension d, string indicator, double weight, Func<FileTypeEntry, bool> predicate) =>
        new(d, indicator, "dct:format", DcatApImportance.Recommended, weight, (ctx, s, _) =>
        {
            var entries = ctx.GetValues(Dct + "format")
                .Select(s.Vocabularies.TryFindFileType)
                .OfType<FileTypeEntry>()
                .ToList();

            if (entries.Count == 0)
            {
                return Task.FromResult<(bool, string?)>((false, "dct:format is not from the EU file-type vocabulary."));
            }

            var passed = entries.Any(predicate);
            return Task.FromResult<(bool, string?)>((passed, passed ? null : $"Format does not satisfy '{indicator}'."));
        });

    private static (bool, string?) AnyValue(IReadOnlyList<string> values, Func<string, bool> predicate, string expectation) =>
        values.Count == 0
            ? (false, "Property is not set.")
            : values.Any(predicate) ? (true, null) : (false, $"No value is a {expectation}.");
}
