using Bfs.Iop.MetricsV2.Abstractions.Distributions.Enums;
using Bfs.Iop.MetricsV2.Business.Distributions.Rules;
using static Bfs.Iop.MetricsV2.Business.Distributions.RdfNamespaces;

namespace Bfs.Iop.MetricsV2.Business.Distributions;

/// <summary>Distribution rule set (maximum score 7.5) as defined by the metrics v2 specification.</summary>
public static class DistributionRules
{
    public static IReadOnlyList<DistributionRule> All { get; } =
    [
        // Findability
        new PropertySetRule(MetricDimension.Findability, "Description", "dct:description", DcatApImportance.Recommended, 0.50, Dct + "description"),
        new PropertySetRule(MetricDimension.Findability, "Title", "dct:title", DcatApImportance.Optional, 0.25, Dct + "title"),
        new PropertySetRule(MetricDimension.Findability, "Date of issue", "dct:issued", DcatApImportance.Optional, 0.25, Dct + "issued"),
        new PropertySetRule(MetricDimension.Findability, "Modification date", "dct:modified", DcatApImportance.Optional, 0.25, Dct + "modified"),

        // Accessibility
        new ValidUrlRule(MetricDimension.Accessibility, "Access URL", "dcat:accessURL", DcatApImportance.Mandatory, 1.00, Dcat + "accessURL"),
        new PropertySetRule(MetricDimension.Accessibility, "Format", "dct:format", DcatApImportance.Recommended, 0.50, Dct + "format"),
        new ReachableUrlRule(MetricDimension.Accessibility, "Access URL accessibility test", "dcat:accessURL", DcatApImportance.Optional, 0.25, Dcat + "accessURL"),
        new ValidUrlRule(MetricDimension.Accessibility, "Download URL", "dcat:downloadURL", DcatApImportance.Optional, 0.25, Dcat + "downloadURL"),
        new ReachableUrlRule(MetricDimension.Accessibility, "Download URL accessibility test", "dcat:downloadURL", DcatApImportance.Optional, 0.25, Dcat + "downloadURL"),
        new PropertySetRule(MetricDimension.Accessibility, "Media type", "dcat:mediaType", DcatApImportance.Optional, 0.25, Dcat + "mediaType"),
        new PropertySetRule(MetricDimension.Accessibility, "File size", "dcat:byteSize", DcatApImportance.Optional, 0.25, Dcat + "byteSize"),

        // Interoperability
        new FileTypeRule(MetricDimension.Interoperability, "Format from vocabulary", 0.50, FileTypeRequirement.FromVocabulary),
        new FileTypeRule(MetricDimension.Interoperability, "Non-proprietary", 0.50, FileTypeRequirement.NonProprietary),
        new FileTypeRule(MetricDimension.Interoperability, "Machine readable", 0.50, FileTypeRequirement.MachineReadable),
        new VocabularyValueRule(MetricDimension.Interoperability, "Media type from vocabulary", "dcat:mediaType", DcatApImportance.Optional, 0.25, Dcat + "mediaType", VocabularyKind.IanaMediaType),

        // Reusability
        new PropertySetRule(MetricDimension.Reusability, "License information", "dct:license", DcatApImportance.Recommended, 0.50, Dct + "license"),
        new VocabularyValueRule(MetricDimension.Reusability, "License vocabulary", "dct:license", DcatApImportance.Recommended, 0.50, Dct + "license", VocabularyKind.DcatApChLicence),
        new PropertySetRule(MetricDimension.Reusability, "Rights", "dct:rights", DcatApImportance.Optional, 0.25, Dct + "rights"),
        new PropertySetRule(MetricDimension.Reusability, "Documentation", "foaf:page", DcatApImportance.Optional, 0.25, Foaf + "page"),
        new PropertySetRule(MetricDimension.Reusability, "Status", "adms:status", DcatApImportance.Optional, 0.25, Adms + "status"),
    ];

    public static double MaxScore { get; } = All.Sum(r => r.Weight);
}
