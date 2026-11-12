namespace MetricsV2.Contracts;

public sealed record EvaluationResponse
{
    public required Guid EvaluationId { get; init; }
    public required string CorrelationId { get; init; }
    /// <summary>completed | completedWithErrors</summary>
    public required string Status { get; init; }
    public string? FileName { get; init; }
    public required string RuleSetVersion { get; init; }
    public required string ScoringVersion { get; init; }
    public required int RecordsProcessed { get; init; }
    public required int RecordsRejected { get; init; }
    public required double OverallScore { get; init; }
    public required string ScoreExplanation { get; init; }
    public required ScoringWeightsDto ScoringWeights { get; init; }
    public required IReadOnlyList<EntityResultDto> Entities { get; init; }
    public required IReadOnlyList<RecordErrorDto> RejectedRecords { get; init; }
    public required IReadOnlyList<string> Warnings { get; init; }
    public required IReadOnlyList<PipelineStepDto> PipelineExecution { get; init; }
    public DateTimeOffset? StartedAt { get; init; }
    public DateTimeOffset? CompletedAt { get; init; }
}

public sealed record ScoringWeightsDto(double Completeness, double Validation, double Accessibility, double? UnknownAccessibilityScore);

public sealed record EntityResultDto
{
    public required int RowNumber { get; init; }
    public string? DatasetId { get; init; }
    public required double Score { get; init; }
    public required string ScoreExplanation { get; init; }
    public required IReadOnlyList<string> FailedRuleIds { get; init; }
    public required IReadOnlyList<ScoreDimensionDto> Dimensions { get; init; }
    public required IReadOnlyList<ValidationFindingDto> Validations { get; init; }
    public required AccessibilityDto Accessibility { get; init; }
}

public sealed record ScoreDimensionDto(string Name, double? Value, double Weight, bool Included, string Explanation);

public sealed record ValidationFindingDto(string RuleId, string Property, bool Passed, string Severity, string Message);

/// <summary>status: accessible | inaccessible | unknown</summary>
public sealed record AccessibilityDto(string Status, int? HttpStatusCode, string Diagnostic);

public sealed record RecordErrorDto(int? RowNumber, string Code, string Message);

/// <summary>status: completed | failed | skipped | cancelled</summary>
public sealed record PipelineStepDto(string Step, string Status, long DurationMs, string? Error);

public sealed record HealthResponse(string Status, DateTimeOffset Timestamp, bool RuleSetLoaded);

public sealed record RuleSetResponse(
    string RuleSetVersion,
    bool IsValid,
    string Format,
    IReadOnlyList<string> SourceFiles,
    int RuleCount,
    IReadOnlyList<RuleDto> Rules,
    IReadOnlyList<string> Errors,
    IReadOnlyList<string> Warnings,
    DateTimeOffset LoadedAt);

public sealed record RuleDto(string RuleId, string Property, string Path, string Description);
