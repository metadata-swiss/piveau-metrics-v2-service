namespace Bfs.Iop.MetricsV2.Abstractions.Catalogs;

public sealed record CatalogScoreReport(
    Guid CatalogId,
    double Score,
    double MaxScore);
