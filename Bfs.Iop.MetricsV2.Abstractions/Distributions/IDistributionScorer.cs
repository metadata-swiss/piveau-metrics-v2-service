namespace Bfs.Iop.MetricsV2.Abstractions.Distributions;

public interface IDistributionScorer
{
    /// <summary>Scores all dcat:Distribution resources contained in an RDF/XML document.</summary>
    Task<DistributionScoreReport> ScoreAsync(Stream rdfXml, CancellationToken cancellationToken);
}
