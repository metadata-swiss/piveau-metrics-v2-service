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
		var dataServiceReport = await new DataServiceScorer(accessibilityChecker, distributionVocabularies).ScoreAsync(graph, cancellationToken);

		var catalog = FindCatalog(graph);
		var standaloneUris = FindStandaloneDataServices(graph, catalog).Select(ToUri).ToHashSet(StringComparer.Ordinal);
		var standaloneScores = dataServiceReport.DataServices.Where(s => standaloneUris.Contains(s.DataServiceUri)).ToList();

		var scores = datasetReport.Datasets.Select(d => d.Score)
			.Concat(standaloneScores.Select(s => s.Score))
			.ToList();
		var score = scores.Count == 0 ? 0 : Math.Round(scores.Average(), 4);

		var coverage = new CatalogCoverage(
			MetricCoverageCalculator.Calculate(
				DatasetRules.All.Select(r => new MetricDescriptor(r.Dimension, r.Indicator, r.Property)).ToList(),
				datasetReport.Datasets.Select(d => (IReadOnlyList<bool>)d.Results.Select(r => r.Passed).ToList()).ToList()),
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
			datasetReport.DatasetCount,
			standaloneScores.Count,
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
