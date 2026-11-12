using System.Collections.Concurrent;
using MetricsV2.Core.Configuration;
using MetricsV2.Core.Interfaces;
using MetricsV2.Core.Models;
using MetricsV2.Core.Validation;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace MetricsV2.Core.Pipeline.Steps;

/// <summary>Stage 1: parses the CSV input into normalized records.</summary>
public sealed class InputStep(ICsvDatasetReader reader) : IPipelineStep
{
    public string Name => "Input";

    public async Task ExecuteAsync(PipelineContext context, CancellationToken cancellationToken)
    {
        if (context.InputStream is null)
        {
            if (context.Records.Count == 0)
                throw new InputValidationException("No input stream and no pre-loaded records were provided.");
            return; // records supplied directly by the caller (e.g. a message consumer)
        }

        var result = await reader.ReadAsync(context.InputStream, cancellationToken).ConfigureAwait(false);
        context.Records.AddRange(result.Records);
        context.RecordErrors.AddRange(result.Errors);

        if (context.Records.Count == 0)
            throw new InputValidationException(
                result.Errors.Count > 0 ? "The CSV file contains no valid records." : "The CSV file contains no data rows.",
                result.Errors);
    }
}

/// <summary>Stage 2: RDF/SHACL-based property validation.</summary>
public sealed class AnnotationStep(IRuleSetProvider ruleSetProvider, IRecordValidator validator) : IPipelineStep
{
    public string Name => "Annotation";

    public async Task ExecuteAsync(PipelineContext context, CancellationToken cancellationToken)
    {
        var ruleSet = ruleSetProvider.GetRuleSet();
        if (!ruleSet.IsValid)
            throw new RuleSetUnavailableException("The validation rule set is not available: " + string.Join("; ", ruleSet.Errors));

        context.RuleSetVersion = ruleSet.Version;
        var results = await validator.ValidateAsync(context.Records, cancellationToken).ConfigureAwait(false);
        foreach (var r in results)
            context.ValidationResults[r.RowNumber] = r;
    }
}

/// <summary>Stage 3: HTTP HEAD accessibility checks for the access URLs.</summary>
public sealed class AccessibilityStep(
    IAccessibilityChecker checker,
    IOptions<AccessibilityOptions> options,
    ILogger<AccessibilityStep> logger) : IPipelineStep
{
    public string Name => "Accessibility";

    public async Task ExecuteAsync(PipelineContext context, CancellationToken cancellationToken)
    {
        var opts = options.Value;
        if (!opts.Enabled)
        {
            foreach (var r in context.Records)
                context.AccessibilityResults[r.RowNumber] = new AccessibilityResult(r.AccessUrl, AccessibilityStatus.Unknown, null,
                    "Not verified: accessibility checks are disabled by configuration.");
            context.Warnings.Add(new PipelineMessage(Name, "Accessibility checks are disabled; all URLs are reported as not verified."));
            return;
        }

        var urls = context.Records
            .Select(r => r.AccessUrl?.Trim())
            .Where(u => !string.IsNullOrEmpty(u))
            .Distinct(StringComparer.Ordinal)
            .ToList();

        var checkedUrls = new ConcurrentDictionary<string, AccessibilityResult>(StringComparer.Ordinal);
        await Parallel.ForEachAsync(urls!, new ParallelOptions
        {
            MaxDegreeOfParallelism = opts.MaxConcurrentChecks,
            CancellationToken = cancellationToken
        }, async (url, token) =>
        {
            try
            {
                checkedUrls[url!] = await checker.CheckAsync(url!, token).ConfigureAwait(false);
            }
            catch (Exception ex) when (ex is not OperationCanceledException || !token.IsCancellationRequested)
            {
                logger.LogWarning(ex, "Unexpected accessibility check failure");
                checkedUrls[url!] = new AccessibilityResult(url, AccessibilityStatus.Unknown, null, "Not verified: unexpected check failure.");
            }
        }).ConfigureAwait(false);

        foreach (var r in context.Records)
        {
            var url = r.AccessUrl?.Trim();
            context.AccessibilityResults[r.RowNumber] = string.IsNullOrEmpty(url)
                ? new AccessibilityResult(null, AccessibilityStatus.Unknown, null, "Not verified: no access URL provided.")
                : checkedUrls[url];
        }
    }
}

/// <summary>Stage 4: entity and dataset scoring.</summary>
public sealed class ScoringStep(IScoringEngine engine) : IPipelineStep
{
    public string Name => "Scoring";

    public Task ExecuteAsync(PipelineContext context, CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        context.Score = engine.Calculate(context.Records, context.ValidationResults, context.AccessibilityResults);
        return Task.CompletedTask;
    }
}
