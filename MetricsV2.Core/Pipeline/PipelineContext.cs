using MetricsV2.Core.Models;

namespace MetricsV2.Core.Pipeline;

/// <summary>
/// Mutable state shared by all pipeline steps of one evaluation.
/// Steps run sequentially, so the collections are not thread-safe by design.
/// </summary>
public sealed class PipelineContext
{
    public PipelineContext(string? correlationId = null)
    {
        EvaluationId = Guid.NewGuid();
        CorrelationId = string.IsNullOrWhiteSpace(correlationId) ? EvaluationId.ToString("N") : correlationId;
    }

    public Guid EvaluationId { get; }
    public string CorrelationId { get; }

    /// <summary>Raw CSV input. Optional: callers may pre-populate <see cref="Records"/> instead.</summary>
    public Stream? InputStream { get; init; }
    public string? SourceName { get; init; }

    public List<DatasetRecord> Records { get; } = [];
    public List<RecordError> RecordErrors { get; } = [];
    public Dictionary<int, RecordValidationResult> ValidationResults { get; } = new();
    public Dictionary<int, AccessibilityResult> AccessibilityResults { get; } = new();
    public DatasetScore? Score { get; set; }

    public List<PipelineMessage> Errors { get; } = [];
    public List<PipelineMessage> Warnings { get; } = [];

    public string? RuleSetVersion { get; set; }
    public List<StepExecution> StepExecutions { get; } = [];
    public PipelineStatus Status { get; set; } = PipelineStatus.Pending;
    public string? FailedStep { get; set; }
    public Exception? FailureException { get; set; }
    public DateTimeOffset? StartedAt { get; set; }
    public DateTimeOffset? CompletedAt { get; set; }
}
