using MetricsV2.Core.Models;

namespace MetricsV2.Core.Validation;

/// <summary>Raised when the input as a whole cannot be processed (client error).</summary>
public sealed class InputValidationException(string message, IReadOnlyList<RecordError>? errors = null) : Exception(message)
{
    public IReadOnlyList<RecordError> Errors { get; } = errors ?? [];
}

/// <summary>Raised when a required validation rule set is not available.</summary>
public sealed class RuleSetUnavailableException(string message) : Exception(message);
