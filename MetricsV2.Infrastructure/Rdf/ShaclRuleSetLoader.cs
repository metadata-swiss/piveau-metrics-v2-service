using MetricsV2.Core.Configuration;
using MetricsV2.Core.Models;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using VDS.RDF;
using VDS.RDF.Parsing;
using ShapesGraph = VDS.RDF.Shacl.ShapesGraph;

namespace MetricsV2.Infrastructure.Rdf;

/// <summary>A named SHACL property shape, exposed as a rule.</summary>
public sealed record ShaclRule(string RuleId, string Property, string Path, INode ShapeNode, string FailureMessage, string PassMessage);

public sealed class LoadedRuleSet
{
    public required RuleSetInfo Info { get; init; }
    public ShapesGraph? Shapes { get; init; }
    public IReadOnlyList<ShaclRule> Rules { get; init; } = [];
    public object SyncRoot { get; } = new();
}

/// <summary>
/// Loads SHACL shapes from RDF files (.ttl, .shacl, .nt, .rdf). Files that only contain vocabularies
/// (classes/properties without SHACL property shapes) are reported as an invalid rule set rather than
/// being treated as validation rules.
/// </summary>
public sealed class ShaclRuleSetLoader(ILogger<ShaclRuleSetLoader> logger)
{
    public const string Sh = "http://www.w3.org/ns/shacl#";
    private const string OwlVersionInfo = "http://www.w3.org/2002/07/owl#versionInfo";
    private const string RdfType = "http://www.w3.org/1999/02/22-rdf-syntax-ns#type";
    private static readonly string[] Extensions = [".ttl", ".shacl", ".nt", ".rdf"];

    public LoadedRuleSet Load(string directory, string fallbackVersion)
    {
        var errors = new List<string>();
        var warnings = new List<string>();

        if (!Directory.Exists(directory))
            return Invalid(fallbackVersion, [], [$"Rules directory '{Path.GetFileName(directory.TrimEnd('/', '\\'))}' was not found."]);

        var files = Directory.EnumerateFiles(directory)
            .Where(f => Extensions.Contains(Path.GetExtension(f), StringComparer.OrdinalIgnoreCase))
            .OrderBy(f => f, StringComparer.Ordinal)
            .ToList();
        var names = files.Select(Path.GetFileName).ToList()!;
        if (files.Count == 0)
            return Invalid(fallbackVersion, [], ["No RDF rule files (.ttl, .shacl, .nt, .rdf) found in the rules directory."]);

        var graph = new Graph();
        foreach (var file in files)
        {
            try
            {
                var g = new Graph();
                IRdfReader parser = Path.GetExtension(file).ToLowerInvariant() switch
                {
                    ".rdf" => new RdfXmlParser(),
                    ".nt" => new NTriplesParser(),
                    _ => new TurtleParser()
                };
                parser.Load(g, file);
                graph.Merge(g);
            }
            catch (Exception ex) when (ex is RdfException or IOException or UnauthorizedAccessException)
            {
                errors.Add($"{Path.GetFileName(file)}: {ex.Message}");
            }
        }

        if (errors.Count > 0)
        {
            logger.LogError("Failed to parse RDF rule files: {Errors}", string.Join("; ", errors));
            return Invalid(fallbackVersion, names!, errors);
        }

        var rules = ExtractRules(graph);
        if (rules.Count == 0)
        {
            var hasNodeShapes = graph.GetTriplesWithPredicateObject(graph.CreateUriNode(new Uri(RdfType)), graph.CreateUriNode(new Uri(Sh + "NodeShape"))).Any();
            errors.Add(hasNodeShapes
                ? "The rule files contain SHACL node shapes but no named property shapes (sh:property with IRI) to report rules for."
                : "The rule files contain no SHACL shapes. They appear to be a vocabulary or reference data, which is not a validation rule set.");
            return Invalid(fallbackVersion, names!, errors);
        }

        ShapesGraph shapes;
        try
        {
            shapes = new ShapesGraph(graph);
        }
        catch (Exception ex)
        {
            return Invalid(fallbackVersion, names!, [$"SHACL shapes graph could not be built: {ex.Message}"]);
        }

        var declaredVersion = graph.GetTriplesWithPredicate(graph.CreateUriNode(new Uri(OwlVersionInfo)))
            .Select(t => t.Object).OfType<ILiteralNode>().Select(l => l.Value).OrderBy(v => v, StringComparer.Ordinal).FirstOrDefault();
        if (declaredVersion is null)
            warnings.Add($"Rule files declare no owl:versionInfo; configured version '{fallbackVersion}' is used.");
        else if (!string.Equals(declaredVersion, fallbackVersion, StringComparison.Ordinal))
            warnings.Add($"Rule files declare version '{declaredVersion}' which differs from configured '{fallbackVersion}'; the declared version is used.");

        var info = new RuleSetInfo(
            declaredVersion ?? fallbackVersion, true, "SHACL", names!,
            rules.Select(r => new RuleDescriptor(r.RuleId, r.Property, r.Path, r.PassMessage)).ToList(),
            [], warnings, DateTimeOffset.UtcNow);

        logger.LogInformation("Loaded SHACL rule set {Version} with {RuleCount} rules from {FileCount} files", info.Version, rules.Count, files.Count);
        return new LoadedRuleSet { Info = info, Shapes = shapes, Rules = rules };
    }

    private static List<ShaclRule> ExtractRules(IGraph graph)
    {
        var shProperty = graph.CreateUriNode(new Uri(Sh + "property"));
        var shPath = graph.CreateUriNode(new Uri(Sh + "path"));
        var shName = graph.CreateUriNode(new Uri(Sh + "name"));
        var shMessage = graph.CreateUriNode(new Uri(Sh + "message"));
        var shDescription = graph.CreateUriNode(new Uri(Sh + "description"));

        string? Literal(INode s, INode p) => graph.GetTriplesWithSubjectPredicate(s, p)
            .Select(t => t.Object).OfType<ILiteralNode>().Select(l => l.Value).FirstOrDefault();

        return graph.GetTriplesWithPredicate(shProperty)
            .Select(t => t.Object)
            .OfType<IUriNode>()
            .Distinct()
            .Select(ps =>
            {
                var path = graph.GetTriplesWithSubjectPredicate(ps, shPath).Select(t => t.Object).OfType<IUriNode>().FirstOrDefault();
                if (path is null) return null;
                var ruleId = LocalName(ps.Uri);
                var property = Literal(ps, shName) ?? LocalName(path.Uri);
                return new ShaclRule(ruleId, property, path.Uri.AbsoluteUri, ps,
                    Literal(ps, shMessage) ?? $"Constraint '{ruleId}' violated for '{property}'.",
                    Literal(ps, shDescription) ?? $"Constraint '{ruleId}' satisfied for '{property}'.");
            })
            .OfType<ShaclRule>()
            .OrderBy(r => r.RuleId, StringComparer.Ordinal)
            .ToList();
    }

    public static string LocalName(Uri uri)
    {
        var s = uri.AbsoluteUri;
        var i = Math.Max(s.LastIndexOf('#'), s.LastIndexOf('/'));
        return i >= 0 && i < s.Length - 1 ? s[(i + 1)..] : s;
    }

    private static LoadedRuleSet Invalid(string version, IReadOnlyList<string> files, IReadOnlyList<string> errors) => new()
    {
        Info = new RuleSetInfo(version, false, "SHACL", files, [], errors, [], DateTimeOffset.UtcNow)
    };
}

/// <summary>Singleton provider that loads the configured rule set once.</summary>
public sealed class ShaclRuleSetProvider(ShaclRuleSetLoader loader, IOptions<RdfRulesOptions> options) : Core.Interfaces.IRuleSetProvider
{
    private readonly Lazy<LoadedRuleSet> _ruleSet = new(() =>
    {
        var dir = options.Value.RulesDirectory;
        if (!Path.IsPathRooted(dir)) dir = Path.Combine(AppContext.BaseDirectory, dir);
        return loader.Load(dir, options.Value.RuleSetVersion);
    });

    public LoadedRuleSet GetLoadedRuleSet() => _ruleSet.Value;

    public RuleSetInfo GetRuleSet() => _ruleSet.Value.Info;
}
