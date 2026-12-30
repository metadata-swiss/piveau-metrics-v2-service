using Bfs.Iop.MetricsV2.Abstractions.DataServices;
using Bfs.Iop.MetricsV2.Abstractions.Distributions;
using Bfs.Iop.MetricsV2.Business.DataServices.Rules;
using Bfs.Iop.MetricsV2.Business.Distributions;
using VDS.RDF;
using VDS.RDF.Parsing;

namespace Bfs.Iop.MetricsV2.Business.DataServices;

public interface IDataServiceGraphScorer
{
    Task<DataServiceScoreReport> ScoreAsync(IGraph graph, IReadOnlyList<INode> dataServices, CancellationToken cancellationToken);
}

public sealed class DataServiceScorer(
    IUrlAccessibilityChecker accessibilityChecker,
    IDistributionVocabulary vocabularies) : IDataServiceScorer, IDataServiceGraphScorer
{
    public Task<DataServiceScoreReport> ScoreAsync(Stream rdfXml, CancellationToken cancellationToken)
    {
        var graph = new Graph();
        using (var reader = new StreamReader(rdfXml, leaveOpen: true))
        {
            new RdfXmlParser().Load(graph, reader);
        }

        return ScoreAsync(graph, cancellationToken);
    }

    public Task<DataServiceScoreReport> ScoreAsync(IGraph graph, CancellationToken cancellationToken)
    {
        var rdfType = graph.CreateUriNode(new Uri(RdfNamespaces.Rdf + "type"));
        var dataServiceType = graph.CreateUriNode(new Uri(RdfNamespaces.Dcat + "DataService"));
        var accessService = graph.CreateUriNode(new Uri(RdfNamespaces.Dcat + "accessService"));
        var service = graph.CreateUriNode(new Uri(RdfNamespaces.Dcat + "service"));

        var dataServices = graph.GetTriplesWithPredicateObject(rdfType, dataServiceType).Select(t => t.Subject)
            .Concat(graph.GetTriplesWithPredicate(accessService).Select(t => t.Object))
            .Concat(graph.GetTriplesWithPredicate(service).Select(t => t.Object))
            .Where(n => n is IUriNode or IBlankNode)
            .Distinct()
            .ToList();

        return ScoreAsync(graph, dataServices, cancellationToken);
    }

    /// <summary>Scores the given data service nodes only.</summary>
    public async Task<DataServiceScoreReport> ScoreAsync(IGraph graph, IReadOnlyList<INode> dataServices, CancellationToken cancellationToken)
    {
        var services = new DataServiceRuleServices(accessibilityChecker, vocabularies);
        var scores = new List<DataServiceScore>(dataServices.Count);
        foreach (var node in dataServices)
        {
            var context = new DataServiceContext(graph, node);
            var results = new List<DataServiceRuleResult>(DataServiceRules.All.Count);
            foreach (var rule in DataServiceRules.All)
            {
                var outcome = await rule.EvaluateAsync(context, services, cancellationToken);
                results.Add(new DataServiceRuleResult(rule.Dimension, rule.Indicator, rule.Property, rule.Importance,
                    rule.Weight, outcome.Passed, outcome.Passed ? rule.Weight : 0, outcome.Detail));
            }

            scores.Add(new DataServiceScore(context.Uri, results.Sum(r => r.Score), DataServiceRules.MaxScore, results));
        }

        var average = scores.Count == 0 ? 0 : Math.Round(scores.Average(s => s.Score), 4);
        return new DataServiceScoreReport(scores.Count, average, DataServiceRules.MaxScore, scores);
    }
}
