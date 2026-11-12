using MetricsV2.Core.Configuration;
using MetricsV2.Core.Models;
using MetricsV2.Core.Scoring;
using Microsoft.Extensions.Options;

namespace MetricsV2.UnitTests.Scoring;

public class ScoringEngineTests
{
    private static ScoringEngine Engine(Action<ScoringOptions>? configure = null)
    {
        var o = new ScoringOptions();
        configure?.Invoke(o);
        return new ScoringEngine(Options.Create(o));
    }

    private static RecordValidationResult Validation(int row, int passed, int failed) =>
        new(row, "ds", Enumerable.Range(0, passed).Select(i => new ValidationFinding($"ok-{i}", "p", true, "", "info"))
            .Concat(Enumerable.Range(0, failed).Select(i => new ValidationFinding($"fail-{i}", "p", false, "", "violation"))).ToList());

    private static AccessibilityResult Access(AccessibilityStatus s) => new("https://x", s, null, "");

    [Fact]
    public void Perfect_record_scores_one()
    {
        var record = TestHelpers.Record(modified: "2024-01-01");
        var score = Engine().Calculate([record], new Dictionary<int, RecordValidationResult> { [2] = Validation(2, 8, 0) },
            new Dictionary<int, AccessibilityResult> { [2] = Access(AccessibilityStatus.Accessible) });

        Assert.Equal(1.0, score.OverallScore);
        Assert.Equal("demo-1.0", score.ScoringVersion);
        Assert.Empty(score.Entities[0].FailedRuleIds);
    }

    [Fact]
    public void Weighted_mean_is_calculated_from_configured_weights()
    {
        // completeness 6/7, validation 6/8 = 0.75, accessibility 0
        var record = TestHelpers.Record(modified: null);
        var score = Engine().Calculate([record], new Dictionary<int, RecordValidationResult> { [2] = Validation(2, 6, 2) },
            new Dictionary<int, AccessibilityResult> { [2] = Access(AccessibilityStatus.Inaccessible) });

        var expected = Math.Round((6.0 / 7 * 0.3 + 0.75 * 0.5 + 0 * 0.2) / 1.0, 4);
        Assert.Equal(expected, score.Entities[0].Score);
        Assert.Equal(["fail-0", "fail-1"], score.Entities[0].FailedRuleIds);
    }

    [Fact]
    public void Changing_weights_changes_score()
    {
        var record = TestHelpers.Record(modified: "2024-01-01");
        var v = new Dictionary<int, RecordValidationResult> { [2] = Validation(2, 1, 1) };
        var a = new Dictionary<int, AccessibilityResult> { [2] = Access(AccessibilityStatus.Accessible) };

        var onlyValidation = Engine(o => o.Weights = new ScoreWeights { Completeness = 0, Validation = 1, Accessibility = 0 }).Calculate([record], v, a);
        var onlyAccess = Engine(o => o.Weights = new ScoreWeights { Completeness = 0, Validation = 0, Accessibility = 1 }).Calculate([record], v, a);

        Assert.Equal(0.5, onlyValidation.OverallScore);
        Assert.Equal(1.0, onlyAccess.OverallScore);
    }

    [Fact]
    public void Unknown_accessibility_is_excluded_by_default_not_treated_as_success()
    {
        var record = TestHelpers.Record(modified: "2024-01-01");
        var score = Engine().Calculate([record], new Dictionary<int, RecordValidationResult> { [2] = Validation(2, 1, 1) },
            new Dictionary<int, AccessibilityResult> { [2] = Access(AccessibilityStatus.Unknown) });

        // (1*0.3 + 0.5*0.5) / 0.8
        Assert.Equal(Math.Round(0.55 / 0.8, 4), score.OverallScore);
        var dim = score.Entities[0].Dimensions.Single(d => d.Name == "accessibility");
        Assert.Null(dim.Value);
    }

    [Fact]
    public void Unknown_accessibility_uses_configured_value()
    {
        var record = TestHelpers.Record(modified: "2024-01-01");
        var score = Engine(o => o.UnknownAccessibilityScore = 0).Calculate([record],
            new Dictionary<int, RecordValidationResult> { [2] = Validation(2, 2, 0) },
            new Dictionary<int, AccessibilityResult>());
        Assert.Equal(0.8, score.OverallScore);
    }

    [Fact]
    public void No_records_gives_zero_without_division_by_zero()
    {
        var score = Engine().Calculate([], new Dictionary<int, RecordValidationResult>(), new Dictionary<int, AccessibilityResult>());
        Assert.Equal(0, score.OverallScore);
        Assert.Empty(score.Entities);
    }

    [Fact]
    public void All_dimensions_unavailable_gives_zero()
    {
        var score = Engine(o => o.Weights = new ScoreWeights { Completeness = 0, Validation = 1, Accessibility = 1 })
            .Calculate([TestHelpers.Record()], new Dictionary<int, RecordValidationResult>(), new Dictionary<int, AccessibilityResult>());
        Assert.Equal(0, score.OverallScore);
        Assert.False(double.IsNaN(score.OverallScore));
    }

    [Fact]
    public void Overall_score_is_mean_of_entities_and_is_deterministic()
    {
        var records = new[] { TestHelpers.Record(row: 2, modified: "2024-01-01"), TestHelpers.Record(row: 3, modified: "2024-01-01") };
        var v = new Dictionary<int, RecordValidationResult> { [2] = Validation(2, 4, 0), [3] = Validation(3, 0, 4) };
        var a = new Dictionary<int, AccessibilityResult> { [2] = Access(AccessibilityStatus.Accessible), [3] = Access(AccessibilityStatus.Accessible) };

        var first = Engine().Calculate(records, v, a);
        var second = Engine().Calculate(records, v, a);

        Assert.Equal(1.0, first.Entities[0].Score);
        Assert.Equal(0.5, first.Entities[1].Score);
        Assert.Equal(0.75, first.OverallScore);
        Assert.Equal(first.OverallScore, second.OverallScore);
    }

    [Fact]
    public void Invalid_weight_configuration_is_rejected()
    {
        var o = new ScoringOptions { Weights = new ScoreWeights { Completeness = 0, Validation = 0, Accessibility = 0 } };
        Assert.NotEmpty(o.Validate());
        Assert.NotEmpty(new ScoringOptions { Weights = new ScoreWeights { Completeness = -1 } }.Validate());
    }
}
