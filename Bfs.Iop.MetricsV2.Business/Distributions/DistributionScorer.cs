using Bfs.Iop.MetricsV2.Abstractions.Distributions;
using Bfs.Iop.MetricsV2.Business.Distributions.Rules;
using VDS.RDF;
using VDS.RDF.Parsing;

namespace Bfs.Iop.MetricsV2.Business.Distributions;

public interface IDistributionGraphScorer
{
    Task<DistributionScoreReport> ScoreAsync(IGraph graph, CancellationToken cancellationToken);
}

public sealed class DistributionScorer(
    IUrlAccessibilityChecker accessibilityChecker,
    IDistributionVocabulary vocabularies) : IDistributionScorer, IDistributionGraphScorer
{
    public Task<DistributionScoreReport> ScoreAsync(Stream rdfXml, CancellationToken cancellationToken)
    {
        var graph = new Graph();
        using (var reader = new StreamReader(rdfXml, leaveOpen: true))
        {
            new RdfXmlParser().Load(graph, reader);
        }

        return ScoreAsync(graph, cancellationToken);
    }

    internal static HashSet<INode> DeprecatedDistributions(IGraph graph)
    {
        var status = graph.CreateUriNode(new Uri(RdfNamespaces.Adms + "status"));
        var deprecated = graph.CreateUriNode(new Uri("http://purl.org/adms/status/Deprecated"));
        return graph.GetTriplesWithPredicateObject(status, deprecated).Select(t => t.Subject).ToHashSet();
    }

    public async Task<DistributionScoreReport> ScoreAsync(IGraph graph, CancellationToken cancellationToken)
    {
        var services = new DistributionRuleServices(accessibilityChecker, vocabularies);
        var rdfType = graph.CreateUriNode(new Uri(RdfNamespaces.Rdf + "type"));
        var distributionType = graph.CreateUriNode(new Uri(RdfNamespaces.Dcat + "Distribution"));
        var hasDistribution = graph.CreateUriNode(new Uri(RdfNamespaces.Dcat + "distribution"));

        var deprecated = DeprecatedDistributions(graph);
        var distributions = graph.GetTriplesWithPredicateObject(rdfType, distributionType).Select(t => t.Subject)
            .Concat(graph.GetTriplesWithPredicate(hasDistribution).Select(t => t.Object))
            .Where(n => n is IUriNode or IBlankNode)
            .Where(n => !deprecated.Contains(n))
            .Distinct()
            .ToList();

        var scores = new List<DistributionScore>(distributions.Count);
        foreach (var node in distributions)
        {
            var context = new DistributionContext(graph, node);
            var results = new List<DistributionRuleResult>(DistributionRules.All.Count);
            foreach (var rule in DistributionRules.All)
            {
                var outcome = await rule.EvaluateAsync(context, services, cancellationToken);
                results.Add(new DistributionRuleResult(rule.Dimension, rule.Indicator, rule.Property, rule.Importance,
                    rule.Weight, outcome.Passed, outcome.Passed ? rule.Weight : 0, outcome.Detail));
            }

            scores.Add(new DistributionScore(context.Uri, results.Sum(r => r.Score), DistributionRules.MaxScore, results));
        }

        var average = scores.Count == 0 ? 0 : Math.Round(scores.Average(s => s.Score), 4);
        return new DistributionScoreReport(scores.Count, average, DistributionRules.MaxScore, scores);
    }
}
