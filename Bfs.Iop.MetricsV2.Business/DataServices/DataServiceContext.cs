using Bfs.Iop.MetricsV2.Business.Distributions;
using VDS.RDF;

namespace Bfs.Iop.MetricsV2.Business.DataServices;

/// <summary>Gives rules read access to the property values of a single dcat:DataService.</summary>
public sealed class DataServiceContext
{
    private readonly IGraph _graph;

    public DataServiceContext(IGraph graph, INode dataService)
    {
        _graph = graph;
        DataService = dataService;
    }

    public INode DataService { get; }

    public string Uri => DataService switch
    {
        IUriNode u => u.Uri.AbsoluteUri,
        IBlankNode b => "_:" + b.InternalID,
        _ => DataService.ToString()
    };

    public IReadOnlyList<INode> GetObjects(string predicateUri)
    {
        var predicate = _graph.CreateUriNode(new Uri(predicateUri));
        return _graph.GetTriplesWithSubjectPredicate(DataService, predicate).Select(t => t.Object).ToList();
    }

    public bool HasProperty(string predicateUri) => GetObjects(predicateUri).Any(IsNonEmpty);

    /// <summary>Returns URI values, literal values and, for blank nodes, nested rdf:value / rdfs:label literals.</summary>
    public IReadOnlyList<string> GetValues(string predicateUri)
    {
        var values = new List<string>();
        foreach (var node in GetObjects(predicateUri))
        {
            switch (node)
            {
                case IUriNode u:
                    values.Add(u.Uri.AbsoluteUri);
                    break;
                case ILiteralNode l when !string.IsNullOrWhiteSpace(l.Value):
                    values.Add(l.Value.Trim());
                    break;
                case IBlankNode b:
                    foreach (var p in new[] { RdfNamespaces.Rdf + "value", RdfNamespaces.Rdfs + "label" })
                    {
                        var pred = _graph.CreateUriNode(new Uri(p));
                        values.AddRange(_graph.GetTriplesWithSubjectPredicate(b, pred)
                            .Select(t => t.Object)
                            .OfType<ILiteralNode>()
                            .Select(x => x.Value.Trim())
                            .Where(x => x.Length > 0));
                    }
                    break;
            }
        }
        return values;
    }

    private static bool IsNonEmpty(INode node) =>
        node is not ILiteralNode literal || !string.IsNullOrWhiteSpace(literal.Value);
}
