using MetricsV2.Core.Configuration;
using MetricsV2.Core.Interfaces;
using MetricsV2.Core.Pipeline;
using MetricsV2.Core.Pipeline.Steps;
using MetricsV2.Core.Scoring;
using MetricsV2.Infrastructure.Csv;
using MetricsV2.Infrastructure.Http;
using MetricsV2.Infrastructure.Rdf;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.Extensions.Options;

namespace MetricsV2.Infrastructure;

public static class ServiceCollectionExtensions
{
    /// <summary>
    /// Registers the complete evaluation pipeline. Host-agnostic: usable from ASP.NET Core,
    /// a worker service or a message consumer.
    /// </summary>
    public static IServiceCollection AddMetricsPipeline(this IServiceCollection services, IConfiguration configuration)
    {
        services.AddValidatedOptions<CsvOptions>(configuration, CsvOptions.SectionName);
        services.AddValidatedOptions<UploadOptions>(configuration, UploadOptions.SectionName);
        services.AddValidatedOptions<RdfRulesOptions>(configuration, RdfRulesOptions.SectionName);
        services.AddValidatedOptions<AccessibilityOptions>(configuration, AccessibilityOptions.SectionName);
        services.AddValidatedOptions<ScoringOptions>(configuration, ScoringOptions.SectionName);

        // Input
        services.AddSingleton<ICsvDatasetReader, CsvDatasetReader>();

        // RDF / SHACL
        services.AddSingleton<ShaclRuleSetLoader>();
        services.AddSingleton<ShaclRuleSetProvider>();
        services.AddSingleton<IRuleSetProvider>(sp => sp.GetRequiredService<ShaclRuleSetProvider>());
        services.AddSingleton<CsvToRdfMapper>();
        services.AddSingleton<IRecordValidator, ShaclRecordValidator>();

        // Accessibility
        services.TryAddSingleton<IDnsResolver, SystemDnsResolver>();
        services.AddSingleton(sp => new OutboundDestinationPolicy(sp.GetRequiredService<IOptions<AccessibilityOptions>>().Value.BlockedHosts));
        services.AddSingleton(sp => new UrlSafetyValidator(
            sp.GetRequiredService<IDnsResolver>(),
            sp.GetRequiredService<OutboundDestinationPolicy>(),
            sp.GetRequiredService<IOptions<AccessibilityOptions>>().Value.EffectiveAllowedPorts.ToArray()));
        services.AddHttpClient(HttpAccessibilityChecker.HttpClientName, c => c.Timeout = Timeout.InfiniteTimeSpan)
            .ConfigurePrimaryHttpMessageHandler(sp => HttpAccessibilityChecker.CreateSecureHandler(sp.GetRequiredService<OutboundDestinationPolicy>()));
        services.AddSingleton<IAccessibilityChecker, HttpAccessibilityChecker>();

        // Scoring
        services.AddSingleton<IScoringEngine, ScoringEngine>();

        // Pipeline steps: registration order == execution order.
        services.AddScoped<IPipelineStep, InputStep>();
        services.AddScoped<IPipelineStep, AnnotationStep>();
        services.AddScoped<IPipelineStep, AccessibilityStep>();
        services.AddScoped<IPipelineStep, ScoringStep>();
        services.AddScoped<IPipelineOrchestrator, PipelineOrchestrator>();

        return services;
    }

    private static void AddValidatedOptions<T>(this IServiceCollection services, IConfiguration configuration, string section)
        where T : class, IValidatableOptions
    {
        services.AddOptions<T>().Bind(configuration.GetSection(section)).ValidateOnStart();
        services.AddSingleton<IValidateOptions<T>, ValidatableOptionsValidator<T>>();
    }
}

internal sealed class ValidatableOptionsValidator<T> : IValidateOptions<T> where T : class, IValidatableOptions
{
    public ValidateOptionsResult Validate(string? name, T options)
    {
        var errors = options.Validate().ToList();
        return errors.Count == 0 ? ValidateOptionsResult.Success : ValidateOptionsResult.Fail(errors);
    }
}
