namespace MetricsV2.Core.Models;

/// <summary>
/// Canonical names of the dataset properties known to the domain model.
/// NOTE: this is a DEMONSTRATION schema and not the official BFS metadata schema.
/// </summary>
public static class DatasetFields
{
    public const string DatasetId = "DatasetId";
    public const string Title = "Title";
    public const string Description = "Description";
    public const string Publisher = "Publisher";
    public const string Issued = "Issued";
    public const string Modified = "Modified";
    public const string AccessUrl = "AccessUrl";

    public static readonly IReadOnlyList<string> All =
        [DatasetId, Title, Description, Publisher, Issued, Modified, AccessUrl];

    /// <summary>Returns the canonical field name (case-insensitive match) or null when unknown.</summary>
    public static string? Normalize(string? field) =>
        field is null ? null : All.FirstOrDefault(f => string.Equals(f, field.Trim(), StringComparison.OrdinalIgnoreCase));
}

/// <summary>
/// Normalized metadata record, independent of the CSV library used to read it.
/// </summary>
public sealed record DatasetRecord
{
    /// <summary>1-based row number in the source file (header row = 1).</summary>
    public required int RowNumber { get; init; }
    public string? DatasetId { get; init; }
    public string? Title { get; init; }
    public string? Description { get; init; }
    public string? Publisher { get; init; }
    public string? Issued { get; init; }
    public string? Modified { get; init; }
    public string? AccessUrl { get; init; }

    public string? GetValue(string field) => DatasetFields.Normalize(field) switch
    {
        DatasetFields.DatasetId => DatasetId,
        DatasetFields.Title => Title,
        DatasetFields.Description => Description,
        DatasetFields.Publisher => Publisher,
        DatasetFields.Issued => Issued,
        DatasetFields.Modified => Modified,
        DatasetFields.AccessUrl => AccessUrl,
        _ => throw new ArgumentException($"Unknown dataset field '{field}'.", nameof(field))
    };

    public static DatasetRecord FromValues(int rowNumber, IReadOnlyDictionary<string, string?> values)
    {
        string? Get(string f) => values.TryGetValue(f, out var v) && !string.IsNullOrWhiteSpace(v) ? v.Trim() : null;
        return new DatasetRecord
        {
            RowNumber = rowNumber,
            DatasetId = Get(DatasetFields.DatasetId),
            Title = Get(DatasetFields.Title),
            Description = Get(DatasetFields.Description),
            Publisher = Get(DatasetFields.Publisher),
            Issued = Get(DatasetFields.Issued),
            Modified = Get(DatasetFields.Modified),
            AccessUrl = Get(DatasetFields.AccessUrl)
        };
    }
}
