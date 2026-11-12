namespace MetricsV2.Core.Models;

/// <summary>A record-level input problem (e.g. malformed CSV row).</summary>
public sealed record RecordError(int? RowNumber, string Code, string Message);

/// <summary>Result of a single rule evaluated against a single record property.</summary>
public sealed record ValidationFinding(string RuleId, string Property, bool Passed, string Message, string Severity);

public sealed record RecordValidationResult(int RowNumber, string? DatasetId, IReadOnlyList<ValidationFinding> Findings)
{
    public bool Conforms => Findings.All(f => f.Passed);
}

public enum AccessibilityStatus
{
    Unknown,
    Accessible,
    Inaccessible
}

public sealed record AccessibilityResult(string? Url, AccessibilityStatus Status, int? HttpStatusCode, string Diagnostic);

/// <summary>A scoring dimension. <see cref="Value"/> is null when the dimension was excluded.</summary>
public sealed record ScoreDimension(string Name, double? Value, double Weight, string Explanation);

public sealed record EntityScore(
    int RowNumber,
    string? DatasetId,
    double Score,
    IReadOnlyList<ScoreDimension> Dimensions,
    IReadOnlyList<string> FailedRuleIds,
    string Explanation);

public sealed record DatasetScore(
    double OverallScore,
    IReadOnlyList<EntityScore> Entities,
    string ScoringVersion,
    string Explanation);

public enum StepStatus
{
    Completed,
    Failed,
    Skipped,
    Cancelled
}

public sealed record StepExecution(string Step, StepStatus Status, long DurationMs, string? Error);

public enum PipelineStatus
{
    Pending,
    Running,
    Completed,
    CompletedWithErrors,
    Failed,
    Cancelled
}

public sealed record PipelineMessage(string Source, string Message, int? RowNumber = null);

public sealed record RuleDescriptor(string RuleId, string Property, string Path, string Description);

public sealed record RuleSetInfo(
    string Version,
    bool IsValid,
    string Format,
    IReadOnlyList<string> SourceFiles,
    IReadOnlyList<RuleDescriptor> Rules,
    IReadOnlyList<string> Errors,
    IReadOnlyList<string> Warnings,
    DateTimeOffset LoadedAt);

public sealed record CsvReadResult(IReadOnlyList<DatasetRecord> Records, IReadOnlyList<RecordError> Errors);
