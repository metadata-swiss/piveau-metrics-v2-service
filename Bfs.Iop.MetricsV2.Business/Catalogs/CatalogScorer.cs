using Bfs.Iop.MetricsV2.Abstractions.Catalogs;
using Bfs.Iop.MetricsV2.Abstractions.Datasets;
using Bfs.Iop.MetricsV2.Abstractions.Distributions;
using Bfs.Iop.MetricsV2.Business.DataServices;
using Bfs.Iop.MetricsV2.Business.Datasets;
using Bfs.Iop.MetricsV2.Business.Distributions;
using VDS.RDF;
using VDS.RDF.Parsing;

namespace Bfs.Iop.MetricsV2.Business.Catalogs;

/// <summary>
/// Catalogue score = average(dataset scores + standalone data service scores).
/// Embedded data services (referenced via dcat:accessService) are only part of the dataset and not counted again.
/// </summary>
public sealed class CatalogScorer(
	ICatalogGraphSource graphSource,
	IUrlAccessibilityChecker accessibilityChecker,
	IDistributionVocabulary distributionVocabularies,
	IDatasetVocabularies datasetVocabularies) : ICatalogScorer
{
	public async Task<CatalogScoreReport> ScoreAsync(Guid catalogId, CancellationToken cancellationToken)
	{
		var graph = await graphSource.LoadAsync(catalogId, cancellationToken);
		return await ScoreAsync(graph, cancellationToken);
	}

	public Task<CatalogScoreReport> ScoreAsync(Stream rdfXml, CancellationToken cancellationToken)
	{
		var graph = new Graph();
		using (var reader = new StreamReader(rdfXml, leaveOpen: true))
		{
			new RdfXmlParser().Load(graph, reader);
		}

		return ScoreAsync(graph, cancellationToken);
	}

	public async Task<CatalogScoreReport> ScoreAsync(IGraph graph, CancellationToken cancellationToken)
	{
		var datasetReport = await new DatasetScorer(datasetVocabularies).ScoreAsync(graph, cancellationToken);
		var distributionReport = await new DistributionScorer(accessibilityChecker, distributionVocabularies).ScoreAsync(graph, cancellationToken);
		var catalog = FindCatalog(graph);
		var standalone = FindStandaloneDataServices(graph, catalog);
		var standaloneUris = standalone.Select(ToUri).ToHashSet(StringComparer.Ordinal);
		var deprecated = DistributionScorer.DeprecatedDistributions(graph);
		var distribution = graph.CreateUriNode(new Uri(RdfNamespaces.Dcat + "distribution"));
		var accessService = graph.CreateUriNode(new Uri(RdfNamespaces.Dcat + "accessService"));
		var links = graph.GetTriplesWithPredicate(distribution)
			.Where(t => t.Object is IUriNode or IBlankNode)
			.ToLookup(t => ToUri(t.Subject), t => ToUri(t.Object));
		var embedded = graph.GetTriplesWithPredicate(accessService)
			.Where(t => !deprecated.Contains(t.Subject) && t.Object is IUriNode or IBlankNode)
			.ToLookup(t => ToUri(t.Subject), t => t.Object);

		var serviceNodes = standalone.Concat(embedded.SelectMany(group => group)).Distinct().ToList();
		var dataServiceReport = await new DataServiceScorer(accessibilityChecker, distributionVocabularies)
			.ScoreAsync(graph, serviceNodes, cancellationToken);
		var serviceScores = dataServiceReport.DataServices.ToDictionary(s => s.DataServiceUri, s => s.Score);
		var distributionScores = distributionReport.Distributions.ToDictionary(d => d.DistributionUri, d => d.Score);

		var scores = standaloneUris.Select(uri => serviceScores[uri]).ToList();
		var includedDatasets = new List<DatasetScore>();
		foreach (var dataset in datasetReport.Datasets)
		{
			var active = links[dataset.DatasetUri].Where(distributionScores.ContainsKey).Distinct().ToList();
			if (active.Count == 0 && links.Contains(dataset.DatasetUri))
			{
				continue; // All linked distributions are deprecated.
			}

			includedDatasets.Add(dataset);
			var groups = new List<double> { dataset.Score };
			if (active.Count > 0)
			{
				groups.Add(active.Average(uri => distributionScores[uri]));
				var services = active.SelectMany(uri => embedded[uri]).Distinct().ToList();
				if (services.Count > 0)
				{
					groups.Add(services.Average(node => serviceScores[ToUri(node)]));
				}
			}

			scores.Add(groups.Average());
		}

		var score = scores.Count == 0 ? 0 : Math.Round(scores.Average(), 4);

		var coverage = new CatalogCoverage(
			MetricCoverageCalculator.Calculate(
				DatasetRules.All.Select(r => new MetricDescriptor(r.Dimension, r.Indicator, r.Property)).ToList(),
				includedDatasets.Select(d => (IReadOnlyList<bool>)d.Results.Select(r => r.Passed).ToList()).ToList()),
			MetricCoverageCalculator.Calculate(
				DistributionRules.All.Select(r => new MetricDescriptor(r.Dimension, r.Indicator, r.Property)).ToList(),
				distributionReport.Distributions.Select(d => (IReadOnlyList<bool>)d.Results.Select(r => r.Passed).ToList()).ToList()),
			MetricCoverageCalculator.Calculate(
				DataServiceRules.All.Select(r => new MetricDescriptor(r.Dimension, r.Indicator, r.Property)).ToList(),
				dataServiceReport.DataServices.Select(d => (IReadOnlyList<bool>)d.Results.Select(r => r.Passed).ToList()).ToList()));

		return new CatalogScoreReport(
			catalog is null ? null : ToUri(catalog),
			score,
			DatasetRules.MaxScore,
			includedDatasets.Count,
			standaloneUris.Count,
			distributionReport.DistributionCount,
			dataServiceReport.DataServiceCount,
			coverage);
	}

	private static INode? FindCatalog(IGraph graph)
	{
		var rdfType = graph.CreateUriNode(new Uri(RdfNamespaces.Rdf + "type"));
		var catalogType = graph.CreateUriNode(new Uri(RdfNamespaces.Dcat + "Catalog"));
		return graph.GetTriplesWithPredicateObject(rdfType, catalogType).Select(t => t.Subject).FirstOrDefault();
	}

	/// <summary>Data services linked from the catalogue via dcat:service and not referenced by any dcat:accessService.</summary>
	private static IReadOnlyList<INode> FindStandaloneDataServices(IGraph graph, INode? catalog)
	{
		if (catalog is null)
		{
			return [];
		}

		var service = graph.CreateUriNode(new Uri(RdfNamespaces.Dcat + "service"));
		var accessService = graph.CreateUriNode(new Uri(RdfNamespaces.Dcat + "accessService"));
		var embedded = graph.GetTriplesWithPredicate(accessService).Select(t => t.Object).ToHashSet();

		return graph.GetTriplesWithSubjectPredicate(catalog, service)
			.Select(t => t.Object)
			.Where(n => n is IUriNode or IBlankNode)
			.Where(n => !embedded.Contains(n))
			.Distinct()
			.ToList();
	}

	private static string ToUri(INode node) => node switch
	{
		IUriNode u => u.Uri.AbsoluteUri,
		IBlankNode b => "_:" + b.InternalID,
		_ => node.ToString()
	};
}
