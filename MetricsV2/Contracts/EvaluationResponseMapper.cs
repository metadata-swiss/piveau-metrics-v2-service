using MetricsV2.Core.Configuration;
using MetricsV2.Core.Models;
using MetricsV2.Core.Pipeline;

namespace MetricsV2.Contracts;

public static class EvaluationResponseMapper
{
    public static EvaluationResponse Map(PipelineContext ctx, ScoringOptions scoring)
    {
        var score = ctx.Score ?? new DatasetScore(0, [], scoring.Version, "Not scored.");
        var entities = score.Entities.Select(e =>
        {
            var findings = ctx.ValidationResults.GetValueOrDefault(e.RowNumber)?.Findings ?? [];
            var access = ctx.AccessibilityResults.GetValueOrDefault(e.RowNumber)
                         ?? new AccessibilityResult(null, AccessibilityStatus.Unknown, null, "Not verified.");
            return new EntityResultDto
            {
                RowNumber = e.RowNumber,
                DatasetId = e.DatasetId,
                Score = e.Score,
                ScoreExplanation = e.Explanation,
                FailedRuleIds = e.FailedRuleIds,
                Dimensions = e.Dimensions.Select(d => new ScoreDimensionDto(d.Name, d.Value, d.Weight, d.Value.HasValue && d.Weight > 0, d.Explanation)).ToList(),
                Validations = findings.Select(f => new ValidationFindingDto(f.RuleId, f.Property, f.Passed, f.Severity, f.Message)).ToList(),
                Accessibility = new AccessibilityDto(Camel(access.Status.ToString()), access.HttpStatusCode, access.Diagnostic)
            };
        }).ToList();

        return new EvaluationResponse
        {
            EvaluationId = ctx.EvaluationId,
            CorrelationId = ctx.CorrelationId,
            Status = Camel(ctx.Status.ToString()),
            FileName = ctx.SourceName,
            RuleSetVersion = ctx.RuleSetVersion ?? "unknown",
            ScoringVersion = score.ScoringVersion,
            RecordsProcessed = ctx.Records.Count,
            RecordsRejected = ctx.RecordErrors.Count,
            OverallScore = score.OverallScore,
            ScoreExplanation = score.Explanation,
            ScoringWeights = new ScoringWeightsDto(scoring.Weights.Completeness, scoring.Weights.Validation, scoring.Weights.Accessibility, scoring.UnknownAccessibilityScore),
            Entities = entities,
            RejectedRecords = MapErrors(ctx.RecordErrors),
            Warnings = ctx.Warnings.Select(w => $"{w.Source}: {w.Message}").ToList(),
            PipelineExecution = MapSteps(ctx),
            StartedAt = ctx.StartedAt,
            CompletedAt = ctx.CompletedAt
        };
    }

    public static IReadOnlyList<PipelineStepDto> MapSteps(PipelineContext ctx) =>
        ctx.StepExecutions.Select(s => new PipelineStepDto(s.Step, Camel(s.Status.ToString()), s.DurationMs, s.Error)).ToList();

    public static IReadOnlyList<RecordErrorDto> MapErrors(IEnumerable<RecordError> errors) =>
        errors.Select(e => new RecordErrorDto(e.RowNumber, e.Code, e.Message)).ToList();

    private static string Camel(string s) => string.IsNullOrEmpty(s) ? s : char.ToLowerInvariant(s[0]) + s[1..];
}
