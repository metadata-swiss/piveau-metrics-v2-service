#:project ../Bfs.Iop.MetricsV2.Business/Bfs.Iop.MetricsV2.Business.csproj

using System.Text.Json;
using Bfs.Iop.MetricsV2.Business.Catalogs;
using Bfs.Iop.MetricsV2.Business.Distributions;
using VDS.RDF;
using VDS.RDF.Parsing;
using static Bfs.Iop.MetricsV2.Business.Distributions.RdfNamespaces;

// Run from the repository root. Pass RDF/XML files to inspect saved exports offline.
using var client = new HttpClient { BaseAddress = new Uri("https://core.i14y.c.bfs.admin.ch/api/") };
var vocabulary = new DefaultDistributionVocabulary(client);
var source = new I14yCatalogGraphSource(client);
if (args.Length > 0)
{
    foreach (var path in args)
    {
        using var graph = new Graph();
        new RdfXmlParser().Load(graph, path);
        Inspect(path, graph);
    }
    return;
}

var run = Directory.EnumerateDirectories("Tests/TestResults", "Live-*")
    .OrderDescending().FirstOrDefault(dir => File.Exists(Path.Combine(dir, "catalogs.csv")))
    ?? throw new InvalidOperationException("Run Tests/Invoke-I14yLive.ps1 first.");
Console.WriteLine($"Catalog IDs from {run}. Reading fresh exports.");
foreach (var path in Directory.EnumerateFiles(run, "*.json").Order())
{
    using var report = JsonDocument.Parse(File.ReadAllText(path));
    var root = report.RootElement;
    if (root.GetProperty("distributionCount").GetInt32() == 0) continue;
    var id = Guid.Parse(new Uri(root.GetProperty("catalogUri").GetString()!).Segments.Last().TrimEnd('/'));
    var name = Path.GetFileNameWithoutExtension(path);
    try
    {
        using var graph = await source.LoadAsync(id, CancellationToken.None);
        Inspect(name, graph);
    }
    catch (Exception ex) when (ex is CatalogSourceException or CatalogNotFoundException or TimeoutException)
    {
        Console.Error.WriteLine($"{name}: {ex.GetBaseException().Message}");
        Environment.ExitCode = 1;
    }
}

void Inspect(string name, IGraph graph)
{
    const string licence = Dct + "license";
    IUriNode Node(string uri) => graph.CreateUriNode(new Uri(uri));
    var deprecated = graph.GetTriplesWithPredicateObject(Node(Adms + "status"), Node("http://purl.org/adms/status/Deprecated"))
        .Select(t => t.Subject).ToHashSet();
    var rows = graph.GetTriplesWithPredicateObject(Node(Rdf + "type"), Node(Dcat + "Distribution"))
        .Select(t => t.Subject)
        .Concat(graph.GetTriplesWithPredicate(Node(Dcat + "distribution")).Select(t => t.Object))
        .Where(n => n is IUriNode or IBlankNode).Except(deprecated)
        .Select(n => new DistributionContext(graph, n))
        .Select(c => new { Present = c.HasProperty(licence), Values = c.GetValues(licence).Distinct().ToArray() })
        .ToList();
    Console.WriteLine($"{name}: {rows.Count} distributions, {rows.Count(r => r.Present)} with licence, " +
        $"{rows.Count(r => r.Values.Any(vocabulary.IsLicenceFromVocabulary))} DCAT-AP CH matches, " +
        $"{rows.Count(r => r.Present && r.Values.Length == 0)} with no readable value");
    foreach (var group in rows.SelectMany(r => r.Values).GroupBy(v => v).OrderByDescending(g => g.Count()))
    {
        var kind = vocabulary.IsLicenceFromVocabulary(group.Key) ? "DCAT-AP CH" : "unmatched";
        Console.WriteLine($"  {group.Count(),5} {kind,-9} {JsonEncodedText.Encode(group.Key)}");
    }
}
