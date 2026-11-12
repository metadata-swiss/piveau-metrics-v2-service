using MetricsV2.Core.Models;
using MetricsV2.Core.Pipeline;

namespace MetricsV2.Core.Interfaces;

public interface IPipelineStep
{
    string Name { get; }

    Task ExecuteAsync(PipelineContext context, CancellationToken cancellationToken);
}

public interface IPipelineOrchestrator
{
    Task<PipelineContext> ExecuteAsync(PipelineContext context, CancellationToken cancellationToken);
}

public interface ICsvDatasetReader
{
    Task<CsvReadResult> ReadAsync(Stream input, CancellationToken cancellationToken);
}

public interface IRuleSetProvider
{
    RuleSetInfo GetRuleSet();
}

public interface IRecordValidator
{
    Task<IReadOnlyList<RecordValidationResult>> ValidateAsync(IReadOnlyList<DatasetRecord> records, CancellationToken cancellationToken);
}

public interface IAccessibilityChecker
{
    Task<AccessibilityResult> CheckAsync(string url, CancellationToken cancellationToken);
}

public interface IScoringEngine
{
    DatasetScore Calculate(
        IReadOnlyList<DatasetRecord> records,
        IReadOnlyDictionary<int, RecordValidationResult> validations,
        IReadOnlyDictionary<int, AccessibilityResult> accessibility);
}
