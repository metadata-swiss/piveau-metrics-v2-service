using System.Globalization;
using System.Text;
using CsvHelper;
using CsvHelper.Configuration;
using MetricsV2.Core.Configuration;
using MetricsV2.Core.Interfaces;
using MetricsV2.Core.Models;
using MetricsV2.Core.Validation;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace MetricsV2.Infrastructure.Csv;

/// <summary>
/// Streams a CSV file row by row (CsvHelper) and normalizes rows into <see cref="DatasetRecord"/>.
/// Row-level problems are collected as <see cref="RecordError"/>; file-level problems throw <see cref="InputValidationException"/>.
/// </summary>
public sealed class CsvDatasetReader(IOptions<CsvOptions> options, ILogger<CsvDatasetReader> logger) : ICsvDatasetReader
{
    public async Task<CsvReadResult> ReadAsync(Stream input, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(input);
        var opts = options.Value;
        var records = new List<DatasetRecord>();
        var errors = new List<RecordError>();
        var badDataRows = new HashSet<int>();

        var config = new CsvConfiguration(CultureInfo.InvariantCulture)
        {
            HasHeaderRecord = true,
            Delimiter = opts.AutoDetectDelimiter ? "," : opts.Delimiter,
            DetectDelimiter = opts.AutoDetectDelimiter,
            DetectDelimiterValues = [",", ";", "|", "\t"],
            TrimOptions = TrimOptions.Trim,
            IgnoreBlankLines = true,
            MaxFieldSize = opts.MaxFieldLength,
            BadDataFound = args => badDataRows.Add(args.Context.Parser?.Row ?? 0),
            MissingFieldFound = null,
            DetectColumnCountChanges = false
        };

        // Strict UTF-8 (BOM is accepted); invalid byte sequences are reported instead of silently replaced.
        using var textReader = new StreamReader(input, new UTF8Encoding(false, throwOnInvalidBytes: true), detectEncodingFromByteOrderMarks: true, bufferSize: 16 * 1024, leaveOpen: true);
        using var csv = new CsvReader(textReader, config);

        try
        {
            if (!await csv.ReadAsync().ConfigureAwait(false) || !csv.ReadHeader() || csv.HeaderRecord is not { Length: > 0 } header)
                throw new InputValidationException("The CSV file is empty or has no header row.");

            var columnIndex = ResolveColumns(header, opts);

            while (await csv.ReadAsync().ConfigureAwait(false))
            {
                cancellationToken.ThrowIfCancellationRequested();
                var row = csv.Parser.Row;

                if (badDataRows.Remove(row))
                {
                    errors.Add(new RecordError(row, "csv-bad-data", "Row contains improperly quoted data."));
                    continue;
                }

                if (csv.Parser.Count != header.Length)
                {
                    errors.Add(new RecordError(row, "csv-field-count",
                        $"Expected {header.Length} fields but found {csv.Parser.Count}."));
                    continue;
                }

                var values = new Dictionary<string, string?>(StringComparer.Ordinal);
                foreach (var (field, index) in columnIndex)
                    values[field] = csv.GetField(index);

                var record = DatasetRecord.FromValues(row, values);
                var missing = opts.EffectiveRequiredFields
                    .Select(f => DatasetFields.Normalize(f)!)
                    .Where(f => string.IsNullOrWhiteSpace(record.GetValue(f)))
                    .ToList();
                if (missing.Count > 0)
                {
                    errors.Add(new RecordError(row, "csv-required-field",
                        "Required field(s) missing: " + string.Join(", ", missing.Select(f => opts.ColumnMapping.GetValueOrDefault(f, f)))));
                    continue;
                }

                if (records.Count >= opts.MaxRecords)
                    throw new InputValidationException($"The CSV file exceeds the maximum of {opts.MaxRecords} records.");

                records.Add(record);
            }
        }
        catch (DecoderFallbackException)
        {
            throw new InputValidationException("The file is not valid UTF-8 text.");
        }
        catch (MaxFieldSizeException ex)
        {
            throw new InputValidationException($"A field exceeds the maximum length of {opts.MaxFieldLength} characters (row {ex.Context?.Parser?.Row}).");
        }
        catch (CsvHelperException ex)
        {
            logger.LogWarning("CSV parsing failed at row {Row}: {ErrorType}", ex.Context?.Parser?.Row, ex.GetType().Name);
            throw new InputValidationException($"The CSV file is malformed near row {ex.Context?.Parser?.Row}.");
        }

        logger.LogInformation("CSV parsed: {RecordCount} records accepted, {ErrorCount} rows rejected", records.Count, errors.Count);
        return new CsvReadResult(records, errors);
    }

    private static List<(string Field, int Index)> ResolveColumns(string[] header, CsvOptions opts)
    {
        var trimmed = header.Select(h => h.Trim()).ToArray();
        var result = new List<(string, int)>();
        var missingRequired = new List<string>();
        var required = opts.EffectiveRequiredFields.Select(DatasetFields.Normalize).ToHashSet();

        foreach (var (key, column) in opts.ColumnMapping)
        {
            var field = DatasetFields.Normalize(key)!;
            var candidates = new List<string> { column };
            if (opts.ColumnAliases.TryGetValue(key, out var aliases)) candidates.AddRange(aliases);
            var index = candidates
                .Select(c => Array.FindIndex(trimmed, h => string.Equals(h, c.Trim(), StringComparison.OrdinalIgnoreCase)))
                .FirstOrDefault(i => i >= 0, -1);
            if (index >= 0) result.Add((field, index));
            else if (required.Contains(field)) missingRequired.Add(string.Join(" / ", candidates));
        }

        if (missingRequired.Count > 0)
            throw new InputValidationException("The CSV header is missing required column(s): " + string.Join(", ", missingRequired));
        if (result.Count == 0)
            throw new InputValidationException("The CSV header does not contain any mapped column.");
        return result;
    }
}
