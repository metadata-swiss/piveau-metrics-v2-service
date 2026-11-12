using MetricsV2.Core.Models;

namespace MetricsV2.Core.Configuration;

/// <summary>Options that can report their own validation errors (used for startup validation).</summary>
public interface IValidatableOptions
{
    IEnumerable<string> Validate();
}

/// <summary>CSV input options. Default column names describe the DEMO schema (not official BFS).</summary>
public sealed class CsvOptions : IValidatableOptions
{
    public const string SectionName = "Csv";

    /// <summary>Field delimiter, or "auto" to detect it from the header line (supports , ; | and tab).</summary>
    public string Delimiter { get; set; } = ",";

    public bool AutoDetectDelimiter => string.Equals(Delimiter, "auto", StringComparison.OrdinalIgnoreCase);

    /// <summary>Domain field name -> CSV header name.</summary>
    public Dictionary<string, string> ColumnMapping { get; set; } = new(StringComparer.OrdinalIgnoreCase)
    {
        [DatasetFields.DatasetId] = "dataset_id",
        [DatasetFields.Title] = "title",
        [DatasetFields.Description] = "description",
        [DatasetFields.Publisher] = "publisher",
        [DatasetFields.Issued] = "issued",
        [DatasetFields.Modified] = "modified",
        [DatasetFields.AccessUrl] = "access_url"
    };

    /// <summary>Domain field name -> alternative CSV header names, tried when the primary mapped column is absent.</summary>
    public Dictionary<string, List<string>> ColumnAliases { get; set; } = new(StringComparer.OrdinalIgnoreCase);

    /// <summary>Fields that must be present (column) and non-empty (value) for a row to be accepted.</summary>
    public List<string> RequiredFields { get; set; } = [];
    public IReadOnlyList<string> EffectiveRequiredFields => RequiredFields.Count > 0 ? RequiredFields : [DatasetFields.DatasetId];

    public int MaxRecords { get; set; } = 10_000;
    public int MaxFieldLength { get; set; } = 10_000;

    public IEnumerable<string> Validate()
    {
        if (string.IsNullOrEmpty(Delimiter)) yield return "Csv:Delimiter must not be empty.";
        if (MaxRecords <= 0) yield return "Csv:MaxRecords must be positive.";
        if (MaxFieldLength <= 0) yield return "Csv:MaxFieldLength must be positive.";
        foreach (var key in ColumnMapping.Keys.Where(k => DatasetFields.Normalize(k) is null))
            yield return $"Csv:ColumnMapping contains unknown field '{key}'.";
        foreach (var kv in ColumnMapping.Where(kv => string.IsNullOrWhiteSpace(kv.Value)))
            yield return $"Csv:ColumnMapping:{kv.Key} must not be empty.";
        foreach (var key in ColumnAliases.Keys.Where(k => DatasetFields.Normalize(k) is null))
            yield return $"Csv:ColumnAliases contains unknown field '{key}'.";
        foreach (var f in EffectiveRequiredFields)
        {
            if (DatasetFields.Normalize(f) is null) yield return $"Csv:RequiredFields contains unknown field '{f}'.";
            else if (!ColumnMapping.Keys.Any(k => DatasetFields.Normalize(k) == DatasetFields.Normalize(f)))
                yield return $"Csv:RequiredFields '{f}' has no column mapping.";
        }
    }
}

public sealed class UploadOptions : IValidatableOptions
{
    public const string SectionName = "Upload";

    public long MaxFileSizeBytes { get; set; } = 5 * 1024 * 1024;
    public List<string> AllowedExtensions { get; set; } = [];
    public IReadOnlyList<string> EffectiveAllowedExtensions => AllowedExtensions.Count > 0 ? AllowedExtensions : [".csv"];

    public IEnumerable<string> Validate()
    {
        if (MaxFileSizeBytes <= 0) yield return "Upload:MaxFileSizeBytes must be positive.";
    }
}

public sealed class RdfMappingOptions
{
    public string BaseUri { get; set; } = "https://metrics.example.org/demo/record/";
    public string ClassUri { get; set; } = "http://www.w3.org/ns/dcat#Dataset";

    /// <summary>Domain field name -> RDF predicate URI (demo mapping onto DCAT / Dublin Core).</summary>
    public Dictionary<string, string> Properties { get; set; } = new(StringComparer.OrdinalIgnoreCase)
    {
        [DatasetFields.DatasetId] = "http://purl.org/dc/terms/identifier",
        [DatasetFields.Title] = "http://purl.org/dc/terms/title",
        [DatasetFields.Description] = "http://purl.org/dc/terms/description",
        [DatasetFields.Publisher] = "http://purl.org/dc/terms/publisher",
        [DatasetFields.Issued] = "http://purl.org/dc/terms/issued",
        [DatasetFields.Modified] = "http://purl.org/dc/terms/modified",
        [DatasetFields.AccessUrl] = "http://www.w3.org/ns/dcat#accessURL"
    };
}

public sealed class RdfRulesOptions : IValidatableOptions
{
    public const string SectionName = "RdfRules";

    /// <summary>Directory with SHACL shapes (.ttl/.rdf/.nt). Relative paths are resolved against the app base directory.</summary>
    public string RulesDirectory { get; set; } = "rules";

    /// <summary>Fallback version used when the rule files do not declare owl:versionInfo.</summary>
    public string RuleSetVersion { get; set; } = "demo-1.0";

    /// <summary>When true the application refuses to start if the rule set cannot be loaded.</summary>
    public bool Required { get; set; } = true;

    public RdfMappingOptions Mapping { get; set; } = new();

    public IEnumerable<string> Validate()
    {
        if (string.IsNullOrWhiteSpace(RulesDirectory)) yield return "RdfRules:RulesDirectory must be set.";
        if (string.IsNullOrWhiteSpace(RuleSetVersion)) yield return "RdfRules:RuleSetVersion must be set.";
        if (!Uri.TryCreate(Mapping.BaseUri, UriKind.Absolute, out _)) yield return "RdfRules:Mapping:BaseUri must be an absolute URI.";
        if (!Uri.TryCreate(Mapping.ClassUri, UriKind.Absolute, out _)) yield return "RdfRules:Mapping:ClassUri must be an absolute URI.";
        foreach (var kv in Mapping.Properties)
        {
            if (DatasetFields.Normalize(kv.Key) is null) yield return $"RdfRules:Mapping:Properties contains unknown field '{kv.Key}'.";
            if (!Uri.TryCreate(kv.Value, UriKind.Absolute, out _)) yield return $"RdfRules:Mapping:Properties:{kv.Key} must be an absolute URI.";
        }
    }
}

public sealed class AccessibilityOptions : IValidatableOptions
{
    public const string SectionName = "Accessibility";

    /// <summary>Outbound checks are disabled unless explicitly enabled.</summary>
    public bool Enabled { get; set; }
    public double TimeoutSeconds { get; set; } = 10;
    public int MaxConcurrentChecks { get; set; } = 4;
    public int MaxRedirects { get; set; } = 3;
    public List<int> AllowedPorts { get; set; } = [];
    public IReadOnlyList<int> EffectiveAllowedPorts => AllowedPorts.Count > 0 ? AllowedPorts : [80, 443];
    /// <summary>Additional blocked host names (exact match or sub-domain match).</summary>
    public List<string> BlockedHosts { get; set; } = [];
    public string UserAgent { get; set; } = "MetricsV2-AccessibilityCheck/1.0";

    public IEnumerable<string> Validate()
    {
        if (TimeoutSeconds is <= 0 or > 300) yield return "Accessibility:TimeoutSeconds must be in (0, 300].";
        if (MaxConcurrentChecks is <= 0 or > 64) yield return "Accessibility:MaxConcurrentChecks must be in [1, 64].";
        if (MaxRedirects is < 0 or > 10) yield return "Accessibility:MaxRedirects must be in [0, 10].";
        if (EffectiveAllowedPorts.Any(p => p is <= 0 or > 65535)) yield return "Accessibility:AllowedPorts contains an invalid port.";
    }
}

public sealed class ScoreWeights
{
    public double Completeness { get; set; } = 0.3;
    public double Validation { get; set; } = 0.5;
    public double Accessibility { get; set; } = 0.2;
}

/// <summary>DEMONSTRATION scoring model configuration. Not an official BFS metric.</summary>
public sealed class ScoringOptions : IValidatableOptions
{
    public const string SectionName = "Scoring";

    public string Version { get; set; } = "demo-1.0";
    public ScoreWeights Weights { get; set; } = new();
    public List<string> CompletenessFields { get; set; } = [];
    public IReadOnlyList<string> EffectiveCompletenessFields => CompletenessFields.Count > 0 ? CompletenessFields : DatasetFields.All;

    /// <summary>
    /// Value used for the accessibility dimension when the status is Unknown.
    /// null (default) = the dimension is excluded and the remaining weights are renormalized.
    /// </summary>
    public double? UnknownAccessibilityScore { get; set; }

    public IEnumerable<string> Validate()
    {
        if (string.IsNullOrWhiteSpace(Version)) yield return "Scoring:Version must be set.";
        if (Weights.Completeness < 0 || Weights.Validation < 0 || Weights.Accessibility < 0)
            yield return "Scoring:Weights must not be negative.";
        if (Weights.Completeness + Weights.Validation + Weights.Accessibility <= 0)
            yield return "Scoring:Weights must sum to a positive value.";
        if (UnknownAccessibilityScore is < 0 or > 1) yield return "Scoring:UnknownAccessibilityScore must be within [0, 1].";
        foreach (var f in EffectiveCompletenessFields.Where(f => DatasetFields.Normalize(f) is null))
            yield return $"Scoring:CompletenessFields contains unknown field '{f}'.";
    }
}
