namespace Bfs.Iop.MetricsV2.Abstractions.DataServices;

public interface IDataServiceScorer
{
    /// <summary>Scores all dcat:DataService resources contained in an RDF/XML document.</summary>
    Task<DataServiceScoreReport> ScoreAsync(Stream rdfXml, CancellationToken cancellationToken);
}
