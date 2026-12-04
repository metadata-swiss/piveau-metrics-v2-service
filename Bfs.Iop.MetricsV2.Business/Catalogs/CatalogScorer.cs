using Bfs.Iop.MetricsV2.Abstractions.Catalogs;

namespace Bfs.Iop.MetricsV2.Business.Catalogs;

/// <summary>Dummy catalog scorer. Data source and scoring rules are not yet defined.</summary>
public sealed class CatalogScorer : ICatalogScorer
{
    public Task<CatalogScoreReport> ScoreAsync(Guid catalogId, CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        return Task.FromResult(new CatalogScoreReport(catalogId, 0, 0));
    }
}
