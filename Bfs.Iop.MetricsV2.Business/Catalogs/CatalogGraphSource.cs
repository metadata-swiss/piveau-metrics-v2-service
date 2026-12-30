using System.Net;
using System.Xml;
using Bfs.Iop.MetricsV2.Business.Distributions;
using VDS.RDF;
using VDS.RDF.Parsing;

namespace Bfs.Iop.MetricsV2.Business.Catalogs;

public interface ICatalogGraphSource
{
    Task<IGraph> LoadAsync(Guid catalogId, CancellationToken cancellationToken);
}

public sealed class CatalogNotFoundException(Guid id) : Exception($"Catalog {id} was not found.");

public sealed class CatalogSourceException(string message, Exception? inner = null) : Exception(message, inner);

public sealed class I14yCatalogGraphSource(HttpClient client) : ICatalogGraphSource
{
    public async Task<IGraph> LoadAsync(Guid catalogId, CancellationToken cancellationToken)
    {
        try
        {
            using var response = await client.GetAsync($"DcatCatalogs/{catalogId:D}/export/RDF", cancellationToken);
            if (response.StatusCode == HttpStatusCode.NotFound)
            {
                throw new CatalogNotFoundException(catalogId);
            }

            response.EnsureSuccessStatusCode();
            await using var stream = await response.Content.ReadAsStreamAsync(cancellationToken);
            using var reader = new StreamReader(stream);
            var graph = new Graph();
            new RdfXmlParser().Load(graph, reader);
            var type = graph.CreateUriNode(new Uri(RdfNamespaces.Rdf + "type"));
            var catalog = graph.CreateUriNode(new Uri(RdfNamespaces.Dcat + "Catalog"));
            if (!graph.GetTriplesWithPredicateObject(type, catalog).Any())
            {
                throw new CatalogSourceException("The export contains no dcat:Catalog.");
            }

            return graph;
        }
        catch (OperationCanceledException ex) when (!cancellationToken.IsCancellationRequested)
        {
            throw new TimeoutException("Catalog export timed out.", ex);
        }
        catch (Exception ex) when (ex is HttpRequestException or IOException or RdfException or XmlException)
        {
            throw new CatalogSourceException("Could not retrieve a valid RDF/XML catalog export.", ex);
        }
    }
}
