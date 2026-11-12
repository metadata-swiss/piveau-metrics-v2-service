using System.Globalization;
using MetricsV2.Core.Configuration;
using MetricsV2.Core.Interfaces;
using MetricsV2.Core.Models;
using Microsoft.Extensions.Options;

namespace MetricsV2.Core.Scoring;

/// <summary>
/// DEMONSTRATION scoring model (not an official BFS metric).
/// Entity score = weighted mean of the available dimensions:
///   completeness  = non-empty configured fields / configured fields
///   validation    = passed rules / evaluated rules
///   accessibility = 1 (accessible), 0 (inaccessible), configurable or excluded (unknown)
/// Excluded dimensions are removed and the remaining weights renormalized.
/// Overall score = arithmetic mean of entity scores. All scores are rounded to 4 decimals.
/// </summary>
public sealed class ScoringEngine(IOptions<ScoringOptions> options) : IScoringEngine
{
    public const string Completeness = "completeness";
    public const string Validation = "validation";
    public const string Accessibility = "accessibility";

    public DatasetScore Calculate(
        IReadOnlyList<DatasetRecord> records,
        IReadOnlyDictionary<int, RecordValidationResult> validations,
        IReadOnlyDictionary<int, AccessibilityResult> accessibility)
    {
        var opts = options.Value;
        var entities = records
            .OrderBy(r => r.RowNumber)
            .Select(r => ScoreEntity(r, validations.GetValueOrDefault(r.RowNumber), accessibility.GetValueOrDefault(r.RowNumber), opts))
            .ToList();

        if (entities.Count == 0)
            return new DatasetScore(0, entities, opts.Version, "No records were scored; overall score defaults to 0.");

        var overall = Round(entities.Average(e => e.Score));
        return new DatasetScore(overall, entities, opts.Version,
            $"Overall score is the mean of {entities.Count} entity score(s) (demo model {opts.Version}).");
    }

    private static EntityScore ScoreEntity(DatasetRecord record, RecordValidationResult? validation, AccessibilityResult? access, ScoringOptions opts)
    {
        var dims = new List<ScoreDimension>();

        var fields = opts.EffectiveCompletenessFields;
        var present = fields.Count(f => !string.IsNullOrWhiteSpace(record.GetValue(f)));
        dims.Add(fields.Count == 0
            ? new ScoreDimension(Completeness, null, opts.Weights.Completeness, "No completeness fields configured; excluded.")
            : new ScoreDimension(Completeness, Round((double)present / fields.Count), opts.Weights.Completeness,
                $"{present} of {fields.Count} configured fields are filled."));

        var failedRules = new List<string>();
        if (validation is null || validation.Findings.Count == 0)
        {
            dims.Add(new ScoreDimension(Validation, null, opts.Weights.Validation, "No validation rules evaluated; excluded."));
        }
        else
        {
            var passed = validation.Findings.Count(f => f.Passed);
            failedRules.AddRange(validation.Findings.Where(f => !f.Passed).Select(f => f.RuleId).Distinct().Order(StringComparer.Ordinal));
            dims.Add(new ScoreDimension(Validation, Round((double)passed / validation.Findings.Count), opts.Weights.Validation,
                $"{passed} of {validation.Findings.Count} rules passed."));
        }

        var status = access?.Status ?? AccessibilityStatus.Unknown;
        dims.Add(status switch
        {
            AccessibilityStatus.Accessible => new ScoreDimension(Accessibility, 1, opts.Weights.Accessibility, "Resource is accessible."),
            AccessibilityStatus.Inaccessible => new ScoreDimension(Accessibility, 0, opts.Weights.Accessibility, "Resource is not accessible."),
            _ when opts.UnknownAccessibilityScore is { } u => new ScoreDimension(Accessibility, u, opts.Weights.Accessibility,
                $"Accessibility not verified; configured unknown score {u.ToString(CultureInfo.InvariantCulture)} applied."),
            _ => new ScoreDimension(Accessibility, null, opts.Weights.Accessibility,
                "Accessibility not verified; dimension excluded (not treated as success).")
        });

        var included = dims.Where(d => d.Value.HasValue && d.Weight > 0).ToList();
        var totalWeight = included.Sum(d => d.Weight);
        double score;
        string explanation;
        if (totalWeight <= 0)
        {
            score = 0;
            explanation = "No scoring dimension available; score defaults to 0.";
        }
        else
        {
            score = Round(included.Sum(d => d.Value!.Value * d.Weight) / totalWeight);
            explanation = "Weighted mean of " + string.Join(", ", included.Select(d =>
                $"{d.Name}={d.Value!.Value.ToString("0.####", CultureInfo.InvariantCulture)} (w={d.Weight.ToString("0.####", CultureInfo.InvariantCulture)})"))
                + (included.Count < dims.Count ? "; excluded: " + string.Join(", ", dims.Except(included).Select(d => d.Name)) : string.Empty)
                + ".";
        }

        return new EntityScore(record.RowNumber, record.DatasetId, score, dims, failedRules, explanation);
    }

    private static double Round(double v) => Math.Round(v, 4, MidpointRounding.AwayFromZero);
}
