using MetricsV2.Core.Configuration;
using MetricsV2.Core.Interfaces;
using MetricsV2.Endpoints;
using MetricsV2.Hosting;
using MetricsV2.Infrastructure;
using Microsoft.AspNetCore.Http.Features;

var builder = WebApplication.CreateBuilder(args);

builder.Services.AddMetricsPipeline(builder.Configuration);

var maxUpload = builder.Configuration.GetSection(UploadOptions.SectionName).Get<UploadOptions>()?.MaxFileSizeBytes
                ?? new UploadOptions().MaxFileSizeBytes;
builder.Services.Configure<FormOptions>(o => o.MultipartBodyLengthLimit = maxUpload + 64 * 1024);
builder.WebHost.ConfigureKestrel(k => k.Limits.MaxRequestBodySize = maxUpload + 1024 * 1024);

builder.Services.AddProblemDetails(o => o.CustomizeProblemDetails = c =>
    c.ProblemDetails.Extensions["correlationId"] = c.HttpContext.TraceIdentifier);
builder.Services.AddExceptionHandler<GlobalExceptionHandler>();
builder.Services.AddOpenApi(o => o.AddDocumentTransformer((doc, _, _) =>
{
    doc.Info.Title = "MetricsV2 Data Quality Assessment API";
    doc.Info.Description = "Metadata quality assessment pipeline (DEMO rule set and DEMO scoring model - not official BFS metrics).";
    doc.Info.Version = "v1";
    return Task.CompletedTask;
}));

var app = builder.Build();

// Fail fast when a required rule set cannot be loaded.
var rulesOptions = app.Services.GetRequiredService<Microsoft.Extensions.Options.IOptions<RdfRulesOptions>>().Value;
var ruleSet = app.Services.GetRequiredService<IRuleSetProvider>().GetRuleSet();
if (!ruleSet.IsValid)
{
    app.Logger.LogCritical("RDF rule set could not be loaded: {Errors}", string.Join("; ", ruleSet.Errors));
    if (rulesOptions.Required)
        throw new InvalidOperationException("Required RDF rule set could not be loaded: " + string.Join("; ", ruleSet.Errors));
}

app.UseMiddleware<CorrelationIdMiddleware>();
app.UseExceptionHandler();
app.UseStatusCodePages();

app.MapOpenApi();
app.UseSwaggerUI(o =>
{
    o.SwaggerEndpoint("/openapi/v1.json", "MetricsV2 v1");
    o.RoutePrefix = "swagger";
});

app.MapGet("/", () => Results.Redirect("/swagger")).ExcludeFromDescription();
app.MapMetricsEndpoints();

app.Run();

public partial class Program;

