using Bfs.Iop.MetricsV2.Abstractions.Distributions.Enums;

namespace Bfs.Iop.MetricsV2.Abstractions.Catalogs;

/// <summary>Share of evaluated entities that pass a single metric.</summary>
public sealed record MetricCoverage(
    MetricDimension Dimension,
    string Indicator,
    string Property,
    int PassedCount,
    int EvaluatedCount,
    double Percentage);

public sealed record CatalogCoverage(
    IReadOnlyList<MetricCoverage> Datasets,
    IReadOnlyList<MetricCoverage> Distributions,
    IReadOnlyList<MetricCoverage> DataServices);

/// <summary>
/// Catalogue score is the average of all dataset scores and all standalone data service scores (scale 0 to MaxScore).
/// </summary>
public sealed record CatalogScoreReport(
    string? CatalogUri,
    double Score,
    double MaxScore,
    int DatasetCount,
    int StandaloneDataServiceCount,
    int DistributionCount,
    int DataServiceCount,
    CatalogCoverage Coverage);
