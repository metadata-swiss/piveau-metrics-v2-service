using MetricsV2.Core.Validation;
using Microsoft.AspNetCore.Diagnostics;
using Microsoft.AspNetCore.Mvc;

namespace MetricsV2.Hosting;

/// <summary>Maps unhandled exceptions to ProblemDetails without exposing internals.</summary>
public sealed class GlobalExceptionHandler(IProblemDetailsService problemDetails, ILogger<GlobalExceptionHandler> logger) : IExceptionHandler
{
    public async ValueTask<bool> TryHandleAsync(HttpContext httpContext, Exception exception, CancellationToken cancellationToken)
    {
        var (status, title, detail) = exception switch
        {
            BadHttpRequestException bad => (bad.StatusCode, "Invalid request", bad.StatusCode == StatusCodes.Status413PayloadTooLarge
                ? "The request body exceeds the configured size limit." : "The request could not be read."),
            InvalidDataException => (StatusCodes.Status413PayloadTooLarge, "Payload too large", "The multipart body exceeds the configured size limit."),
            InputValidationException ive => (StatusCodes.Status400BadRequest, "Invalid input", ive.Message),
            RuleSetUnavailableException => (StatusCodes.Status503ServiceUnavailable, "Rule set unavailable", "The validation rule set is not available."),
            OperationCanceledException when httpContext.RequestAborted.IsCancellationRequested => (499, "Request cancelled", "The client cancelled the request."),
            _ => (StatusCodes.Status500InternalServerError, "Internal server error", "An unexpected error occurred.")
        };

        if (status >= 500) logger.LogError(exception, "Unhandled exception");
        else logger.LogWarning("Request failed with {StatusCode}: {ExceptionType}", status, exception.GetType().Name);

        httpContext.Response.StatusCode = status;
        return await problemDetails.TryWriteAsync(new ProblemDetailsContext
        {
            HttpContext = httpContext,
            Exception = exception,
            ProblemDetails = new ProblemDetails { Status = status, Title = title, Detail = detail }
        });
    }
}
