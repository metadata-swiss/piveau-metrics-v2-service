using Bfs.Iop.MetricsV2.Abstractions.Distributions.Enums;
using Bfs.Iop.MetricsV2.Business.DataServices.Rules;
using static Bfs.Iop.MetricsV2.Business.Distributions.RdfNamespaces;

namespace Bfs.Iop.MetricsV2.Business.DataServices;

/// <summary>Data service rule set (maximum score 7.5) as defined by the metrics v2 specification.</summary>
public static class DataServiceRules
{
    public static IReadOnlyList<DataServiceRule> All { get; } =
    [
        // Findability
        new DataServicePropertySetRule(MetricDimension.Findability, "Title", "dct:title", DcatApImportance.Mandatory, 1.00, Dct + "title"),
        new DataServicePropertySetRule(MetricDimension.Findability, "Keyword usage", "dcat:keyword", DcatApImportance.Recommended, 0.50, Dcat + "keyword"),
        new DataServicePropertySetRule(MetricDimension.Findability, "Categories", "dcat:theme", DcatApImportance.Recommended, 0.50, Dcat + "theme"),

        // Accessibility
        new DataServiceValidUrlRule(MetricDimension.Accessibility, "Endpoint URL", "dcat:endpointURL", DcatApImportance.Mandatory, 1.00, Dcat + "endpointURL"),
        new DataServiceReachableUrlRule(MetricDimension.Accessibility, "Endpoint URL accessibility test", "dcat:endpointURL", DcatApImportance.Mandatory, 0.25, Dcat + "endpointURL"),
        new DataServiceReachableUrlRule(MetricDimension.Accessibility, "Landing page accessibility test", "dcat:landingPage", DcatApImportance.Optional, 0.25, Dcat + "landingPage"),
        new DataServicePropertySetRule(MetricDimension.Accessibility, "Format", "dct:format", DcatApImportance.Optional, 0.25, Dct + "format"),
        new DataServicePropertySetRule(MetricDimension.Accessibility, "Landing page", "dcat:landingPage", DcatApImportance.Optional, 0.25, Dcat + "landingPage"),

        // Interoperability
        new DataServiceFileTypeVocabularyRule(MetricDimension.Interoperability, "Format from vocabulary", DcatApImportance.Optional, 0.25),
        new DataServicePropertySetRule(MetricDimension.Interoperability, "Conforms To", "dct:conformsTo", DcatApImportance.Recommended, 0.50, Dct + "conformsTo"),
        new DataServicePropertySetRule(MetricDimension.Interoperability, "Endpoint description", "dcat:endpointDescription", DcatApImportance.Recommended, 0.50, Dcat + "endpointDescription"),
        new DataServicePropertySetRule(MetricDimension.Interoperability, "Serves dataset", "dcat:servesDataset", DcatApImportance.Recommended, 0.50, Dcat + "servesDataset"),

        // Reusability
        new DataServicePropertySetRule(MetricDimension.Reusability, "Publisher", "dct:publisher", DcatApImportance.Recommended, 0.50, Dct + "publisher"),
        new DataServicePropertySetRule(MetricDimension.Reusability, "License information", "dct:license", DcatApImportance.Optional, 0.25, Dct + "license"),
        new DataServiceLicenceVocabularyRule(MetricDimension.Reusability, "License vocabulary", DcatApImportance.Optional, 0.25),
        new DataServicePropertySetRule(MetricDimension.Reusability, "Description", "dct:description", DcatApImportance.Optional, 0.25, Dct + "description"),
        new DataServicePropertySetRule(MetricDimension.Reusability, "Access rights", "dct:accessRights", DcatApImportance.Optional, 0.25, Dct + "accessRights"),
        new DataServicePropertySetRule(MetricDimension.Reusability, "Documentation", "foaf:page", DcatApImportance.Optional, 0.25, Foaf + "page"),
    ];

    public static double MaxScore { get; } = All.Sum(r => r.Weight);
}
