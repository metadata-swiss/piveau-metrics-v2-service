using VDS.RDF;

namespace Bfs.Iop.MetricsV2.Business.Catalogs;

/// <summary>Loads the RDF graph of a catalogue by its id.</summary>
public interface ICatalogGraphSource
{
    Task<IGraph> LoadAsync(Guid catalogId, CancellationToken cancellationToken);
}

/// <summary>Dummy source returning an empty graph until the real catalogue source is defined.</summary>
public sealed class EmptyCatalogGraphSource : ICatalogGraphSource
{
    public Task<IGraph> LoadAsync(Guid catalogId, CancellationToken cancellationToken) =>
        Task.FromResult<IGraph>(new Graph());
}
