using MetricsV2.Core.Configuration;
using MetricsV2.Core.Models;
using Microsoft.Extensions.Options;
using VDS.RDF;

namespace MetricsV2.Infrastructure.Rdf;

public sealed record RdfMappingResult(IGraph Graph, IReadOnlyDictionary<int, INode> SubjectsByRow);

/// <summary>
/// Explicit, configurable CSV-record-to-RDF mapping. Each record becomes one subject typed with the configured class;
/// each non-empty mapped field becomes a literal on the configured predicate.
/// </summary>
public sealed class CsvToRdfMapper(IOptions<RdfRulesOptions> options)
{
    private const string RdfType = "http://www.w3.org/1999/02/22-rdf-syntax-ns#type";

    public RdfMappingResult Map(IReadOnlyList<DatasetRecord> records)
    {
        var mapping = options.Value.Mapping;
        var graph = new Graph();
        var baseUri = new Uri(mapping.BaseUri);
        var type = graph.CreateUriNode(new Uri(RdfType));
        var cls = graph.CreateUriNode(new Uri(mapping.ClassUri));
        var predicates = mapping.Properties
            .Select(kv => (Field: DatasetFields.Normalize(kv.Key)!, Predicate: graph.CreateUriNode(new Uri(kv.Value))))
            .OrderBy(p => p.Field, StringComparer.Ordinal)
            .ToList();

        var subjects = new Dictionary<int, INode>();
        foreach (var record in records)
        {
            var subject = graph.CreateUriNode(new Uri(baseUri, $"row/{record.RowNumber}"));
            subjects[record.RowNumber] = subject;
            graph.Assert(new Triple(subject, type, cls));
            foreach (var (field, predicate) in predicates)
            {
                var value = record.GetValue(field)?.Trim();
                if (!string.IsNullOrEmpty(value))
                    graph.Assert(new Triple(subject, predicate, graph.CreateLiteralNode(value)));
            }
        }

        return new RdfMappingResult(graph, subjects);
    }
}
