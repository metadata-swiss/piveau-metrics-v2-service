namespace Bfs.Iop.MetricsV2.Abstractions.Catalogs;

public interface ICatalogScorer
{
    /// <summary>Scores the dcat:Catalog identified by the given catalog id.</summary>
    Task<CatalogScoreReport> ScoreAsync(Guid catalogId, CancellationToken cancellationToken);
}
