namespace Bfs.Iop.MetricsV2.Abstractions.Catalogs;

public interface ICatalogScorer
{
    /// <summary>Scores the dcat:Catalog identified by the given catalog id.</summary>
    Task<CatalogScoreReport> ScoreAsync(Guid catalogId, CancellationToken cancellationToken);

    /// <summary>Scores the dcat:Catalog contained in an RDF/XML document.</summary>
    Task<CatalogScoreReport> ScoreAsync(Stream rdfXml, CancellationToken cancellationToken);
}
