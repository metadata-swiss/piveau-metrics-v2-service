using Bfs.Iop.MetricsV2.Abstractions.Distributions;
using VDS.RDF;
using VDS.RDF.Parsing;

namespace Bfs.Iop.MetricsV2.Business.Distributions;

public sealed class DistributionScorer(
    IUrlAccessibilityChecker accessibilityChecker,
    IDistributionVocabularies vocabularies) : IDistributionScorer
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

    public async Task<DistributionScoreReport> ScoreAsync(IGraph graph, CancellationToken cancellationToken)
    {
        var services = new DistributionRuleServices(accessibilityChecker, vocabularies);
        var rdfType = graph.CreateUriNode(new Uri(RdfNamespaces.Rdf + "type"));
        var distributionType = graph.CreateUriNode(new Uri(RdfNamespaces.Dcat + "Distribution"));
        var hasDistribution = graph.CreateUriNode(new Uri(RdfNamespaces.Dcat + "distribution"));

        var distributions = graph.GetTriplesWithPredicateObject(rdfType, distributionType).Select(t => t.Subject)
            .Concat(graph.GetTriplesWithPredicate(hasDistribution).Select(t => t.Object))
            .Where(n => n is IUriNode or IBlankNode)
            .Distinct()
            .ToList();

        var scores = new List<DistributionScore>(distributions.Count);
        foreach (var node in distributions)
        {
            var context = new DistributionContext(graph, node);
            var results = new List<DistributionRuleResult>(DistributionRules.All.Count);
            foreach (var rule in DistributionRules.All)
            {
                var (passed, detail) = await rule.Check(context, services, cancellationToken);
                results.Add(new DistributionRuleResult(rule.Dimension, rule.Indicator, rule.Property, rule.Importance,
                    rule.Weight, passed, passed ? rule.Weight : 0, detail));
            }

            scores.Add(new DistributionScore(context.Uri, results.Sum(r => r.Score), DistributionRules.MaxScore, results));
        }

        var average = scores.Count == 0 ? 0 : Math.Round(scores.Average(s => s.Score), 4);
        return new DistributionScoreReport(scores.Count, average, DistributionRules.MaxScore, scores);
    }
}
