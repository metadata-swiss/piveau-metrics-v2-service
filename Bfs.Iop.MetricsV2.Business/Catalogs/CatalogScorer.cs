using Bfs.Iop.MetricsV2.Abstractions.Catalogs;
using Bfs.Iop.MetricsV2.Abstractions.DataServices;
using Bfs.Iop.MetricsV2.Abstractions.Datasets;
using Bfs.Iop.MetricsV2.Abstractions.Distributions;
using Bfs.Iop.MetricsV2.Business.DataServices;
using Bfs.Iop.MetricsV2.Business.Datasets;
using Bfs.Iop.MetricsV2.Business.Distributions;
using VDS.RDF;
using VDS.RDF.Parsing;

namespace Bfs.Iop.MetricsV2.Business.Catalogs;

public sealed class InvalidCatalogException() : Exception("Expected exactly one dcat:Catalog.");

/// <summary>Each eligible dataset and each standalone service contributes once to the catalog mean.</summary>
public sealed class CatalogScorer(
    ICatalogGraphSource graphSource,
    IDatasetGraphScorer datasetScorer,
    IDistributionGraphScorer distributionScorer,
    IDataServiceGraphScorer dataServiceScorer) : ICatalogScorer
{
    public async Task<CatalogScoreReport> ScoreAsync(Guid catalogId, CancellationToken cancellationToken)
    {
        using var graph = await graphSource.LoadAsync(catalogId, cancellationToken);
        try
        {
            return await ScoreAsync(graph, cancellationToken);
        }
        catch (InvalidCatalogException ex)
        {
            throw new CatalogSourceException(ex.Message, ex);
        }
    }

    public async Task<CatalogScoreReport> ScoreAsync(Stream rdfXml, CancellationToken cancellationToken)
    {
        using var graph = new Graph();
        using (var reader = new StreamReader(rdfXml, leaveOpen: true))
        {
            new RdfXmlParser().Load(graph, reader);
        }

        return await ScoreAsync(graph, cancellationToken);
    }

    public async Task<CatalogScoreReport> ScoreAsync(IGraph graph, CancellationToken cancellationToken)
    {
        var catalog = RequireSingleCatalog(graph);
        var datasetReport = await datasetScorer.ScoreAsync(graph, cancellationToken);
        var distributionReport = await distributionScorer.ScoreAsync(graph, cancellationToken);
        var distributionScores = distributionReport.Distributions.ToDictionary(d => d.DistributionUri, d => d.Score);
        var datasets = BuildDatasetGroups(graph, datasetReport.Datasets, distributionScores);
        var active = datasets.SelectMany(d => d.Distributions).ToHashSet(StringComparer.Ordinal);
        var embedded = FindEmbeddedServices(graph, active);
        var embeddedNodes = embedded.SelectMany(group => group).ToHashSet();
        var standalone = FindStandaloneServices(graph, catalog, embeddedNodes);
        var nodes = standalone.Concat(embeddedNodes).ToList();
        var serviceReport = await dataServiceScorer.ScoreAsync(graph, nodes, cancellationToken);
        var serviceScores = serviceReport.DataServices.ToDictionary(s => s.DataServiceUri, s => s.Score);

        var datasetScores = datasets.Select(d => CalculateDatasetScore(d.Dataset.Score, d.Distributions,
            distributionScores, embedded, serviceScores));
        var scores = datasetScores.Concat(standalone.Select(n => serviceScores[ToUri(n)]));
        return new CatalogScoreReport(
            ToUri(catalog),
            Math.Round(scores.DefaultIfEmpty().Average(), 4),
            DatasetRules.MaxScore,
            datasets.Count,
            standalone.Count,
            distributionReport.DistributionCount,
            serviceReport.DataServiceCount,
            CalculateCoverage(datasets.Select(d => d.Dataset).ToList(), distributionReport, serviceReport));
    }

    private static INode RequireSingleCatalog(IGraph graph)
    {
        var type = graph.CreateUriNode(new Uri(RdfNamespaces.Rdf + "type"));
        var catalog = graph.CreateUriNode(new Uri(RdfNamespaces.Dcat + "Catalog"));
        var nodes = graph.GetTriplesWithPredicateObject(type, catalog).Take(2).ToList();
        return nodes.Count == 1 ? nodes[0].Subject : throw new InvalidCatalogException();
    }

    private sealed record DatasetGroup(DatasetScore Dataset, IReadOnlyList<string> Distributions);

    private static List<DatasetGroup> BuildDatasetGroups(IGraph graph, IReadOnlyList<DatasetScore> datasets,
        IReadOnlyDictionary<string, double> distributionScores)
    {
        var distribution = graph.CreateUriNode(new Uri(RdfNamespaces.Dcat + "distribution"));
        var links = graph.GetTriplesWithPredicate(distribution)
            .Where(t => t.Object is IUriNode or IBlankNode)
            .ToLookup(t => ToUri(t.Subject), t => ToUri(t.Object));

        var groups = new List<DatasetGroup>();
        foreach (var dataset in datasets)
        {
            var active = links[dataset.DatasetUri].Where(distributionScores.ContainsKey).Distinct().ToList();
            // Keep metadata-only datasets, but skip those with only deprecated distributions.
            if (active.Count > 0 || !links.Contains(dataset.DatasetUri))
            {
                groups.Add(new DatasetGroup(dataset, active));
            }
        }

        return groups;
    }

    private static ILookup<string, INode> FindEmbeddedServices(IGraph graph, IReadOnlySet<string> active)
    {
        var accessService = graph.CreateUriNode(new Uri(RdfNamespaces.Dcat + "accessService"));
        return graph.GetTriplesWithPredicate(accessService)
            .Where(t => t.Object is IUriNode or IBlankNode)
            .Where(t => active.Contains(ToUri(t.Subject)))
            .ToLookup(t => ToUri(t.Subject), t => t.Object);
    }

    private static List<INode> FindStandaloneServices(IGraph graph, INode catalog, IReadOnlySet<INode> embedded)
    {
        var service = graph.CreateUriNode(new Uri(RdfNamespaces.Dcat + "service"));
        return graph.GetTriplesWithSubjectPredicate(catalog, service)
            .Select(t => t.Object)
            .Where(n => n is IUriNode or IBlankNode)
            .Where(n => !embedded.Contains(n))
            .Distinct()
            .ToList();
    }

    private static double CalculateDatasetScore(double metadataScore, IReadOnlyList<string> active,
        IReadOnlyDictionary<string, double> distributionScores, ILookup<string, INode> embedded,
        IReadOnlyDictionary<string, double> serviceScores)
    {
        if (active.Count == 0)
        {
            return metadataScore;
        }

        var groups = new List<double> { metadataScore, active.Average(uri => distributionScores[uri]) };
        var services = active.SelectMany(uri => embedded[uri]).Distinct().ToList();
        if (services.Count > 0)
        {
            groups.Add(services.Average(node => serviceScores[ToUri(node)]));
        }

        return groups.Average();
    }

    private static CatalogCoverage CalculateCoverage(IReadOnlyList<DatasetScore> datasets,
        DistributionScoreReport distributionReport, DataServiceScoreReport dataServiceReport) =>
        new CatalogCoverage(
            MetricCoverageCalculator.Calculate(
                DatasetRules.All.Select(r => new MetricDescriptor(r.Dimension, r.Indicator, r.Property)).ToList(),
                datasets.Select(d => (IReadOnlyList<bool>)d.Results.Select(r => r.Passed).ToList()).ToList()),
            MetricCoverageCalculator.Calculate(
                DistributionRules.All.Select(r => new MetricDescriptor(r.Dimension, r.Indicator, r.Property)).ToList(),
                distributionReport.Distributions.Select(d => (IReadOnlyList<bool>)d.Results.Select(r => r.Passed).ToList()).ToList()),
            MetricCoverageCalculator.Calculate(
                DataServiceRules.All.Select(r => new MetricDescriptor(r.Dimension, r.Indicator, r.Property)).ToList(),
                dataServiceReport.DataServices.Select(d => (IReadOnlyList<bool>)d.Results.Select(r => r.Passed).ToList()).ToList()));

    private static string ToUri(INode node) => node switch
    {
        IUriNode u => u.Uri.AbsoluteUri,
        IBlankNode b => "_:" + b.InternalID,
        _ => node.ToString()
    };
}
