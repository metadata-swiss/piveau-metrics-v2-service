using Bfs.Iop.MetricsV2.Abstractions.Datasets;
using Bfs.Iop.MetricsV2.Business.Distributions;
using VDS.RDF;
using VDS.RDF.Parsing;

namespace Bfs.Iop.MetricsV2.Business.Datasets;

public interface IDatasetGraphScorer
{
    Task<DatasetScoreReport> ScoreAsync(IGraph graph, CancellationToken cancellationToken);
}

public sealed class DatasetScorer(IDatasetVocabularies vocabularies) : IDatasetScorer, IDatasetGraphScorer
{
    public Task<DatasetScoreReport> ScoreAsync(Stream rdfXml, CancellationToken cancellationToken)
    {
        var graph = new Graph();
        using (var reader = new StreamReader(rdfXml, leaveOpen: true))
        {
            new RdfXmlParser().Load(graph, reader);
        }

        return ScoreAsync(graph, cancellationToken);
    }

    public async Task<DatasetScoreReport> ScoreAsync(IGraph graph, CancellationToken cancellationToken)
    {
        var services = new DatasetRuleServices(vocabularies);
        var rdfType = graph.CreateUriNode(new Uri(RdfNamespaces.Rdf + "type"));
        var datasetType = graph.CreateUriNode(new Uri(RdfNamespaces.Dcat + "Dataset"));

        var datasets = graph.GetTriplesWithPredicateObject(rdfType, datasetType)
            .Select(t => t.Subject)
            .Where(n => n is IUriNode or IBlankNode)
            .Distinct()
            .ToList();

        var scores = new List<DatasetScore>(datasets.Count);
        foreach (var node in datasets)
        {
            var context = new DatasetContext(graph, node);
            var results = new List<DatasetRuleResult>(DatasetRules.All.Count);
            foreach (var rule in DatasetRules.All)
            {
                var (passed, detail) = await rule.Check(context, services, cancellationToken);
                results.Add(new DatasetRuleResult(rule.Dimension, rule.Indicator, rule.Property, rule.Importance,
                    rule.Weight, passed, passed ? rule.Weight : 0, detail));
            }

            scores.Add(new DatasetScore(context.Uri, results.Sum(r => r.Score), DatasetRules.MaxScore, results));
        }

        var average = scores.Count == 0 ? 0 : Math.Round(scores.Average(s => s.Score), 4);
        return new DatasetScoreReport(scores.Count, average, DatasetRules.MaxScore, scores);
    }
}
