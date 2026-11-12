using System.Diagnostics;
using MetricsV2.Core.Interfaces;
using MetricsV2.Core.Models;
using Microsoft.Extensions.Logging;

namespace MetricsV2.Core.Pipeline;

/// <summary>
/// Executes the registered steps sequentially in registration order.
/// A failing step stops the pipeline; remaining steps are reported as skipped.
/// Cancellation is propagated to the caller after the context has been updated.
/// </summary>
public sealed class PipelineOrchestrator(IEnumerable<IPipelineStep> steps, ILogger<PipelineOrchestrator> logger) : IPipelineOrchestrator
{
    private readonly IReadOnlyList<IPipelineStep> _steps = steps.ToList();

    public IReadOnlyList<string> StepNames => _steps.Select(s => s.Name).ToList();

    public async Task<PipelineContext> ExecuteAsync(PipelineContext context, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(context);
        using var scope = logger.BeginScope("CorrelationId:{CorrelationId} EvaluationId:{EvaluationId}", context.CorrelationId, context.EvaluationId);

        context.StartedAt = DateTimeOffset.UtcNow;
        context.Status = PipelineStatus.Running;
        logger.LogInformation("Pipeline started with {StepCount} steps", _steps.Count);

        var stopped = false;
        foreach (var step in _steps)
        {
            if (stopped)
            {
                context.StepExecutions.Add(new StepExecution(step.Name, StepStatus.Skipped, 0, "Skipped because a previous step did not complete."));
                continue;
            }

            var sw = Stopwatch.StartNew();
            try
            {
                cancellationToken.ThrowIfCancellationRequested();
                await step.ExecuteAsync(context, cancellationToken).ConfigureAwait(false);
                sw.Stop();
                context.StepExecutions.Add(new StepExecution(step.Name, StepStatus.Completed, sw.ElapsedMilliseconds, null));
                logger.LogInformation("Pipeline step {Step} completed in {DurationMs} ms", step.Name, sw.ElapsedMilliseconds);
            }
            catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
            {
                sw.Stop();
                context.StepExecutions.Add(new StepExecution(step.Name, StepStatus.Cancelled, sw.ElapsedMilliseconds, "Cancelled"));
                context.Status = PipelineStatus.Cancelled;
                context.FailedStep = step.Name;
                context.CompletedAt = DateTimeOffset.UtcNow;
                logger.LogWarning("Pipeline step {Step} was cancelled after {DurationMs} ms", step.Name, sw.ElapsedMilliseconds);
                throw;
            }
            catch (Exception ex)
            {
                sw.Stop();
                context.StepExecutions.Add(new StepExecution(step.Name, StepStatus.Failed, sw.ElapsedMilliseconds, ex.Message));
                context.Errors.Add(new PipelineMessage(step.Name, ex.Message));
                context.FailedStep = step.Name;
                context.FailureException = ex;
                stopped = true;
                logger.LogError(ex, "Pipeline step {Step} failed after {DurationMs} ms", step.Name, sw.ElapsedMilliseconds);
            }
        }

        context.CompletedAt = DateTimeOffset.UtcNow;
        context.Status = stopped
            ? PipelineStatus.Failed
            : context.RecordErrors.Count > 0 || context.Errors.Count > 0
                ? PipelineStatus.CompletedWithErrors
                : PipelineStatus.Completed;

        logger.LogInformation("Pipeline finished with status {Status}", context.Status);
        return context;
    }
}
