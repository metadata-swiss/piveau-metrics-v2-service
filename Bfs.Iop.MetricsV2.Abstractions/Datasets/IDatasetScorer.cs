namespace Bfs.Iop.MetricsV2.Abstractions.Datasets;

public interface IDatasetScorer
{
    /// <summary>Scores all dcat:Dataset resources contained in an RDF/XML document.</summary>
    Task<DatasetScoreReport> ScoreAsync(Stream rdfXml, CancellationToken cancellationToken);
}
