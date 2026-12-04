using Bfs.Iop.MetricsV2.Abstractions.Datasets;
using Bfs.Iop.MetricsV2.Abstractions.Distributions.Enums;
using static Bfs.Iop.MetricsV2.Business.Distributions.RdfNamespaces;

namespace Bfs.Iop.MetricsV2.Business.Datasets;

public delegate Task<(bool Passed, string? Detail)> DatasetRuleCheck(
    DatasetContext context,
    DatasetRuleServices services,
    CancellationToken cancellationToken);

public sealed record DatasetRuleServices(IDatasetVocabularies Vocabularies);

public sealed record DatasetRule(
    MetricDimension Dimension,
    string Indicator,
    string Property,
    DcatApImportance Importance,
    double Weight,
    DatasetRuleCheck Check);

/// <summary>Dataset rule set (maximum score 7.5) as defined by the metrics v2 specification.</summary>
public static class DatasetRules
{
    public static IReadOnlyList<DatasetRule> All { get; } =
    [
        // Findability
        Set(MetricDimension.Findability, "Title", "dct:title", DcatApImportance.Mandatory, 1.00, Dct + "title"),
        Set(MetricDimension.Findability, "Description", "dct:description", DcatApImportance.Mandatory, 1.00, Dct + "description"),
        Set(MetricDimension.Findability, "Keyword usage", "dcat:keyword", DcatApImportance.Recommended, 0.50, Dcat + "keyword"),
        Set(MetricDimension.Findability, "Categories", "dcat:theme", DcatApImportance.Recommended, 0.50, Dcat + "theme"),
        Set(MetricDimension.Findability, "Geo search", "dct:spatial", DcatApImportance.Recommended, 0.50, Dct + "spatial"),
        Set(MetricDimension.Findability, "Temporal coverage", "dct:temporal", DcatApImportance.Recommended, 0.50, Dct + "temporal"),
        Set(MetricDimension.Findability, "Modification date", "dct:modified", DcatApImportance.Optional, 0.25, Dct + "modified"),
        Set(MetricDimension.Findability, "Date of issue", "dct:issued", DcatApImportance.Optional, 0.25, Dct + "issued"),
        Set(MetricDimension.Findability, "Related resource", "dct:relation", DcatApImportance.Optional, 0.25, Dct + "relation"),
        Set(MetricDimension.Findability, "Applicable legislation", "dcatap:applicableLegislation", DcatApImportance.Optional, 0.25, Dcatap + "applicableLegislation"),

        // Accessibility
        Set(MetricDimension.Accessibility, "Identifier", "dct:identifier", DcatApImportance.Optional, 0.25, Dct + "identifier"),
        Set(MetricDimension.Accessibility, "Landing page", "dcat:landingPage", DcatApImportance.Optional, 0.25, Dcat + "landingPage"),
        Set(MetricDimension.Accessibility, "Identifier", "adms:identifier", DcatApImportance.Optional, 0.25, Adms + "identifier"),

        // Reusability
        Set(MetricDimension.Reusability, "Publisher", "dct:publisher", DcatApImportance.Recommended, 0.50, Dct + "publisher"),
        Set(MetricDimension.Reusability, "Contact point", "dcat:contactPoint", DcatApImportance.Recommended, 0.50, Dcat + "contactPoint"),
        new(MetricDimension.Reusability, "Access rights vocabulary", "dct:accessRights", DcatApImportance.Optional, 0.25,
            (ctx, s, _) => Task.FromResult(AnyValue(ctx.GetValues(Dct + "accessRights"), s.Vocabularies.IsAccessRightFromVocabulary, "EU access-right vocabulary entry"))),
        Set(MetricDimension.Reusability, "Access rights", "dct:accessRights", DcatApImportance.Optional, 0.25, Dct + "accessRights"),
        Set(MetricDimension.Reusability, "Provenance", "dct:provenance", DcatApImportance.Optional, 0.25, Dct + "provenance"),
    ];

    public static double MaxScore { get; } = All.Sum(r => r.Weight);

    private static DatasetRule Set(MetricDimension d, string indicator, string property, DcatApImportance importance, double weight, string predicate) =>
        new(d, indicator, property, importance, weight, (ctx, _, _) =>
        {
            var passed = ctx.HasProperty(predicate);
            return Task.FromResult((passed, passed ? null : $"{property} is not set."));
        });

    private static (bool, string?) AnyValue(IReadOnlyList<string> values, Func<string, bool> predicate, string expectation) =>
        values.Count == 0
            ? (false, "Property is not set.")
            : values.Any(predicate) ? (true, null) : (false, $"No value is a {expectation}.");
}
