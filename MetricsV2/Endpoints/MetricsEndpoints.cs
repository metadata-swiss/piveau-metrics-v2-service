using MetricsV2.Contracts;
using MetricsV2.Core.Configuration;
using MetricsV2.Core.Interfaces;
using MetricsV2.Core.Models;
using MetricsV2.Core.Pipeline;
using MetricsV2.Core.Validation;
using Microsoft.AspNetCore.Http.HttpResults;
using Microsoft.Extensions.Options;

namespace MetricsV2.Endpoints;

public static class MetricsEndpoints
{
    public static IEndpointRouteBuilder MapMetricsEndpoints(this IEndpointRouteBuilder app)
    {
        var group = app.MapGroup("/api/metrics").WithTags("Metrics");

        group.MapPost("/evaluate", EvaluateAsync)
            .WithName("EvaluateCsv")
            .WithSummary("Upload a CSV file and run the complete quality assessment pipeline.")
            .WithDescription("multipart/form-data with a single field 'file' (UTF-8 CSV with header row). " +
                             "Runs Input -> Annotation (SHACL) -> Accessibility (HTTP HEAD) -> Scoring synchronously.")
            // Stateless API without cookie authentication: antiforgery tokens are not applicable here.
            .DisableAntiforgery()
            .Produces<EvaluationResponse>(StatusCodes.Status200OK)
            .ProducesProblem(StatusCodes.Status400BadRequest)
            .ProducesProblem(StatusCodes.Status413PayloadTooLarge)
            .ProducesProblem(StatusCodes.Status415UnsupportedMediaType)
            .ProducesProblem(StatusCodes.Status500InternalServerError)
            .ProducesProblem(StatusCodes.Status503ServiceUnavailable);

        group.MapGet("/health", (IRuleSetProvider rules) =>
                TypedResults.Ok(new HealthResponse("healthy", DateTimeOffset.UtcNow, rules.GetRuleSet().IsValid)))
            .WithName("Health")
            .WithSummary("Simple liveness/health response.");

        group.MapGet("/rules", (IRuleSetProvider provider) =>
            {
                var r = provider.GetRuleSet();
                return TypedResults.Ok(new RuleSetResponse(r.Version, r.IsValid, r.Format, r.SourceFiles, r.Rules.Count,
                    r.Rules.Select(x => new RuleDto(x.RuleId, x.Property, x.Path, x.Description)).ToList(),
                    r.Errors, r.Warnings, r.LoadedAt));
            })
            .WithName("Rules")
            .WithSummary("Information about the currently loaded RDF/SHACL validation rule set.");

        return app;
    }

    internal static async Task<Results<Ok<EvaluationResponse>, ProblemHttpResult>> EvaluateAsync(
        IFormFile? file,
        HttpContext http,
        IPipelineOrchestrator orchestrator,
        IOptions<UploadOptions> uploadOptions,
        IOptions<ScoringOptions> scoringOptions,
        ILoggerFactory loggerFactory,
        CancellationToken cancellationToken)
    {
        var logger = loggerFactory.CreateLogger("MetricsV2.Evaluate");
        var upload = uploadOptions.Value;

        if (file is null)
            return Problem(StatusCodes.Status400BadRequest, "No file uploaded", "Send the CSV as multipart/form-data in a field named 'file'.");

        var fileName = Path.GetFileName(file.FileName);
        var extension = Path.GetExtension(fileName);
        if (!upload.EffectiveAllowedExtensions.Contains(extension, StringComparer.OrdinalIgnoreCase))
            return Problem(StatusCodes.Status415UnsupportedMediaType, "Unsupported file type",
                $"Only {string.Join(", ", upload.EffectiveAllowedExtensions)} files are accepted.");
        if (file.Length == 0)
            return Problem(StatusCodes.Status400BadRequest, "Empty file", "The uploaded file is empty.");
        if (file.Length > upload.MaxFileSizeBytes)
            return Problem(StatusCodes.Status413PayloadTooLarge, "File too large",
                $"The uploaded file exceeds the limit of {upload.MaxFileSizeBytes} bytes.");

        logger.LogInformation("Evaluating uploaded file ({Length} bytes)", file.Length);

        await using var stream = file.OpenReadStream();
        var context = new PipelineContext(http.TraceIdentifier) { InputStream = stream, SourceName = fileName };
        await orchestrator.ExecuteAsync(context, cancellationToken);

        if (context.Status != PipelineStatus.Failed)
            return TypedResults.Ok(EvaluationResponseMapper.Map(context, scoringOptions.Value));

        var extensions = new Dictionary<string, object?>
        {
            ["evaluationId"] = context.EvaluationId,
            ["correlationId"] = context.CorrelationId,
            ["failedStep"] = context.FailedStep,
            ["pipelineExecution"] = EvaluationResponseMapper.MapSteps(context)
        };

        return context.FailureException switch
        {
            InputValidationException ive => Problem(StatusCodes.Status400BadRequest, "Invalid CSV input", ive.Message,
                Add(extensions, "errors", EvaluationResponseMapper.MapErrors(ive.Errors.Count > 0 ? ive.Errors : context.RecordErrors))),
            RuleSetUnavailableException => Problem(StatusCodes.Status503ServiceUnavailable, "Rule set unavailable",
                "The validation rule set could not be loaded.", extensions),
            _ => Problem(StatusCodes.Status500InternalServerError, "Pipeline execution failed",
                $"Pipeline step '{context.FailedStep}' failed.", extensions)
        };
    }

    private static Dictionary<string, object?> Add(Dictionary<string, object?> d, string key, object? value)
    {
        d[key] = value;
        return d;
    }

    private static ProblemHttpResult Problem(int status, string title, string detail, IDictionary<string, object?>? extensions = null) =>
        TypedResults.Problem(detail: detail, statusCode: status, title: title, extensions: extensions);
}
