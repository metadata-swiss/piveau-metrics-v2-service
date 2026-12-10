using VDS.RDF;

namespace Bfs.Iop.MetricsV2.Business.Distributions;

public static class RdfNamespaces
{
    public const string Dct = "http://purl.org/dc/terms/";
    public const string Dcat = "http://www.w3.org/ns/dcat#";
    public const string Foaf = "http://xmlns.com/foaf/0.1/";
    public const string Adms = "http://www.w3.org/ns/adms#";
    public const string Dcatap = "http://data.europa.eu/r5r/";
    public const string Rdf = "http://www.w3.org/1999/02/22-rdf-syntax-ns#";
    public const string Rdfs = "http://www.w3.org/2000/01/rdf-schema#";
}

/// <summary>Gives rules read access to the property values of a single dcat:Distribution.</summary>
public sealed class DistributionContext
{
    private readonly IGraph _graph;

    public DistributionContext(IGraph graph, INode distribution)
    {
        _graph = graph;
        Distribution = distribution;
    }

    public INode Distribution { get; }

    public string Uri => Distribution switch
    {
        IUriNode u => u.Uri.AbsoluteUri,
        IBlankNode b => "_:" + b.InternalID,
        _ => Distribution.ToString()
    };

    public IReadOnlyList<INode> GetObjects(string predicateUri)
    {
        var predicate = _graph.CreateUriNode(new Uri(predicateUri));
        return _graph.GetTriplesWithSubjectPredicate(Distribution, predicate).Select(t => t.Object).ToList();
    }

    public bool HasProperty(string predicateUri) => GetObjects(predicateUri).Any(IsNonEmpty);

    /// <summary>Returns URI values, literal values and, for blank/typed nodes, nested rdf:value / rdf:about-like identifiers.</summary>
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
                default:
                    throw new NotSupportedException($"Node type '{node.GetType()}' is not supported.");
            }
        }
        return values;
    }

    private static bool IsNonEmpty(INode node) =>
        node is not ILiteralNode literal || !string.IsNullOrWhiteSpace(literal.Value);
}
