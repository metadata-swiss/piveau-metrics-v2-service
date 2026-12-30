using Bfs.Iop.MetricsV2.Abstractions.Catalogs;
using Bfs.Iop.MetricsV2.Abstractions.DataServices;
using Bfs.Iop.MetricsV2.Abstractions.Datasets;
using Bfs.Iop.MetricsV2.Abstractions.Distributions;
using Bfs.Iop.MetricsV2.Business.Catalogs;
using Bfs.Iop.MetricsV2.Business.DataServices;
using Bfs.Iop.MetricsV2.Business.Datasets;
using Bfs.Iop.MetricsV2.Business.Distributions;

var builder = WebApplication.CreateBuilder(args);

builder.Services.AddControllers();
builder.Services.AddHttpClient(nameof(DefaultDistributionVocabulary), c => c.Timeout = TimeSpan.FromSeconds(30));
builder.Services.AddSingleton<IDistributionVocabulary>(sp => new DefaultDistributionVocabulary(
    sp.GetRequiredService<IHttpClientFactory>().CreateClient(nameof(DefaultDistributionVocabulary))));
builder.Services.AddHttpClient<IUrlAccessibilityChecker, HttpHeadAccessibilityChecker>(c => c.Timeout = TimeSpan.FromSeconds(10))
    .ConfigurePrimaryHttpMessageHandler(() => new HttpClientHandler { AllowAutoRedirect = false });
builder.Services.AddScoped<IDistributionScorer, DistributionScorer>();
builder.Services.AddScoped<IDistributionGraphScorer, DistributionScorer>();
builder.Services.AddSingleton<IDatasetVocabularies, DefaultDatasetVocabularies>();
builder.Services.AddScoped<IDatasetScorer, DatasetScorer>();
builder.Services.AddScoped<IDatasetGraphScorer, DatasetScorer>();
builder.Services.AddHttpClient<ICatalogGraphSource, I14yCatalogGraphSource>(client =>
{
    var baseUrl = builder.Configuration["Catalog:BaseUrl"] ?? throw new InvalidOperationException("Missing Catalog:BaseUrl.");
    client.BaseAddress = new Uri(baseUrl.TrimEnd('/') + "/");
    client.Timeout = TimeSpan.FromSeconds(30);
    client.MaxResponseContentBufferSize = 50 * 1024 * 1024;
});
builder.Services.AddScoped<ICatalogScorer, CatalogScorer>();
builder.Services.AddScoped<IDataServiceScorer, DataServiceScorer>();
builder.Services.AddScoped<IDataServiceGraphScorer, DataServiceScorer>();

builder.Services.AddProblemDetails(o => o.CustomizeProblemDetails = c =>
    c.ProblemDetails.Extensions["correlationId"] = c.HttpContext.TraceIdentifier);
builder.Services.AddOpenApi(o => o.AddDocumentTransformer((doc, _, _) =>
{
    doc.Info.Title = "MetricsV2 Data Quality Assessment API";
    doc.Info.Description = "Metadata quality assessment pipeline (DEMO rule set and DEMO scoring model - not official BFS metrics).";
    doc.Info.Version = "v1";
    return Task.CompletedTask;
}));

var app = builder.Build();

app.UseExceptionHandler();
app.UseStatusCodePages();

app.MapOpenApi();
app.UseSwaggerUI(o =>
{
    o.SwaggerEndpoint("/openapi/v1.json", "MetricsV2 v1");
    o.RoutePrefix = "swagger";
});

app.MapControllers();

app.MapGet("/", () => Results.Redirect("/swagger")).ExcludeFromDescription();

app.Run();

public partial class Program;

