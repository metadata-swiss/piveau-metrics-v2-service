using System.Net;
using MetricsV2.Core.Configuration;
using MetricsV2.Core.Interfaces;
using MetricsV2.Core.Models;
using MetricsV2.Core.Pipeline;
using MetricsV2.Core.Pipeline.Steps;
using MetricsV2.Core.Scoring;
using MetricsV2.Core.Validation;
using MetricsV2.Infrastructure.Csv;
using MetricsV2.Infrastructure.Http;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;
using NSubstitute;

namespace MetricsV2.UnitTests.Pipeline;

public class PipelineOrchestratorTests
{
    private sealed class RecordingStep(string name, List<string> log, Func<CancellationToken, Task>? action = null) : IPipelineStep
    {
        public string Name => name;
        public async Task ExecuteAsync(PipelineContext context, CancellationToken cancellationToken)
        {
            log.Add(name);
            if (action is not null) await action(cancellationToken);
        }
    }

    private static PipelineOrchestrator Orchestrator(params IPipelineStep[] steps) => new(steps, NullLogger<PipelineOrchestrator>.Instance);

    [Fact]
    public async Task Executes_steps_in_registration_order_and_records_timing()
    {
        var log = new List<string>();
        var ctx = await Orchestrator(new RecordingStep("A", log), new RecordingStep("B", log), new RecordingStep("C", log))
            .ExecuteAsync(new PipelineContext("corr-1"), CancellationToken.None);

        Assert.Equal(["A", "B", "C"], log);
        Assert.Equal(["A", "B", "C"], ctx.StepExecutions.Select(s => s.Step));
        Assert.All(ctx.StepExecutions, s => Assert.Equal(StepStatus.Completed, s.Status));
        Assert.Equal(PipelineStatus.Completed, ctx.Status);
        Assert.Equal("corr-1", ctx.CorrelationId);
        Assert.NotNull(ctx.CompletedAt);
    }

    [Fact]
    public async Task Failing_step_stops_pipeline_and_skips_remaining_steps()
    {
        var log = new List<string>();
        var ctx = await Orchestrator(
                new RecordingStep("A", log),
                new RecordingStep("B", log, _ => throw new InvalidOperationException("boom")),
                new RecordingStep("C", log))
            .ExecuteAsync(new PipelineContext(), CancellationToken.None);

        Assert.Equal(["A", "B"], log);
        Assert.Equal(PipelineStatus.Failed, ctx.Status);
        Assert.Equal("B", ctx.FailedStep);
        Assert.IsType<InvalidOperationException>(ctx.FailureException);
        Assert.Equal([StepStatus.Completed, StepStatus.Failed, StepStatus.Skipped], ctx.StepExecutions.Select(s => s.Status));
        Assert.Contains(ctx.Errors, e => e.Source == "B");
    }

    [Fact]
    public async Task Cancellation_propagates_and_marks_context_cancelled()
    {
        using var cts = new CancellationTokenSource();
        var log = new List<string>();
        var ctx = new PipelineContext();
        var orchestrator = Orchestrator(
            new RecordingStep("A", log, _ => { cts.Cancel(); return Task.CompletedTask; }),
            new RecordingStep("B", log));

        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => orchestrator.ExecuteAsync(ctx, cts.Token));
        Assert.Equal(["A"], log);
        Assert.Equal(PipelineStatus.Cancelled, ctx.Status);
    }

    [Fact]
    public async Task Record_errors_yield_completed_with_errors()
    {
        var ctx = new PipelineContext();
        ctx.RecordErrors.Add(new RecordError(3, "x", "bad"));
        await Orchestrator(new RecordingStep("A", [])).ExecuteAsync(ctx, CancellationToken.None);
        Assert.Equal(PipelineStatus.CompletedWithErrors, ctx.Status);
    }

    [Fact]
    public async Task Full_pipeline_with_real_components_produces_scores()
    {
        var csv = "dataset_id,title,description,publisher,issued,modified,access_url\n" +
                  "ds-1,T,D,P,2024-01-01,2024-01-02,https://ok.example.org/a\n" +
                  "ds-2,,D,P,2024-01-01,2024-01-02,https://missing.example.org/a\n";
        var accessOptions = Options.Create(new AccessibilityOptions { Enabled = true });
        var handler = new FakeHttpHandler((req, _) => Task.FromResult(new HttpResponseMessage(
            req.RequestUri!.Host == "ok.example.org" ? HttpStatusCode.OK : HttpStatusCode.NotFound)));
        var checker = new HttpAccessibilityChecker(new FakeHttpClientFactory(handler),
            new UrlSafetyValidator(new FakeDnsResolver(), new OutboundDestinationPolicy(), [80, 443]), accessOptions,
            NullLogger<HttpAccessibilityChecker>.Instance);

        var orchestrator = Orchestrator(
            new InputStep(new CsvDatasetReader(Options.Create(new CsvOptions()), NullLogger<CsvDatasetReader>.Instance)),
            new AnnotationStep(TestHelpers.DemoRuleSetProvider(), TestHelpers.DemoValidator()),
            new AccessibilityStep(checker, accessOptions, NullLogger<AccessibilityStep>.Instance),
            new ScoringStep(new ScoringEngine(Options.Create(new ScoringOptions()))));

        var ctx = await orchestrator.ExecuteAsync(new PipelineContext { InputStream = TestHelpers.Csv(csv) }, CancellationToken.None);

        Assert.Equal(PipelineStatus.Completed, ctx.Status);
        Assert.Equal("demo-1.0", ctx.RuleSetVersion);
        Assert.Equal(1.0, ctx.Score!.Entities[0].Score);
        Assert.Contains("title-required", ctx.Score.Entities[1].FailedRuleIds);
        Assert.Equal(AccessibilityStatus.Inaccessible, ctx.AccessibilityResults[3].Status);
        Assert.True(ctx.Score.Entities[1].Score < 1.0);
    }
}

public class PipelineStepTests
{
    [Fact]
    public async Task Input_step_without_valid_records_throws_input_validation()
    {
        var reader = Substitute.For<ICsvDatasetReader>();
        reader.ReadAsync(Arg.Any<Stream>(), Arg.Any<CancellationToken>())
            .Returns(new CsvReadResult([], [new RecordError(2, "csv-field-count", "bad")]));
        var ctx = new PipelineContext { InputStream = new MemoryStream() };

        var ex = await Assert.ThrowsAsync<InputValidationException>(() => new InputStep(reader).ExecuteAsync(ctx, CancellationToken.None));
        Assert.Single(ex.Errors);
    }

    [Fact]
    public async Task Input_step_accepts_preloaded_records_without_stream()
    {
        var ctx = new PipelineContext();
        ctx.Records.Add(TestHelpers.Record());
        await new InputStep(Substitute.For<ICsvDatasetReader>()).ExecuteAsync(ctx, CancellationToken.None);
        Assert.Single(ctx.Records);
    }

    [Fact]
    public async Task Annotation_step_fails_when_rule_set_invalid()
    {
        var provider = Substitute.For<IRuleSetProvider>();
        provider.GetRuleSet().Returns(new RuleSetInfo("v", false, "SHACL", [], [], ["broken"], [], DateTimeOffset.UtcNow));
        var step = new AnnotationStep(provider, Substitute.For<IRecordValidator>());
        await Assert.ThrowsAsync<RuleSetUnavailableException>(() => step.ExecuteAsync(new PipelineContext(), CancellationToken.None));
    }

    [Fact]
    public async Task Accessibility_step_disabled_reports_not_verified_without_requests()
    {
        var checker = Substitute.For<IAccessibilityChecker>();
        var ctx = new PipelineContext();
        ctx.Records.Add(TestHelpers.Record());
        await new AccessibilityStep(checker, Options.Create(new AccessibilityOptions { Enabled = false }), NullLogger<AccessibilityStep>.Instance)
            .ExecuteAsync(ctx, CancellationToken.None);

        Assert.Equal(AccessibilityStatus.Unknown, ctx.AccessibilityResults[2].Status);
        await checker.DidNotReceiveWithAnyArgs().CheckAsync(default!, default);
        Assert.NotEmpty(ctx.Warnings);
    }

    [Fact]
    public async Task Accessibility_step_limits_concurrency_and_deduplicates_urls()
    {
        var current = 0;
        var max = 0;
        var calls = 0;
        var checker = Substitute.For<IAccessibilityChecker>();
        checker.CheckAsync(Arg.Any<string>(), Arg.Any<CancellationToken>()).Returns(async ci =>
        {
            Interlocked.Increment(ref calls);
            var now = Interlocked.Increment(ref current);
            lock (checker) max = Math.Max(max, now);
            await Task.Delay(30);
            Interlocked.Decrement(ref current);
            return new AccessibilityResult(ci.Arg<string>(), AccessibilityStatus.Accessible, 200, "");
        });

        var ctx = new PipelineContext();
        for (var i = 0; i < 10; i++) ctx.Records.Add(TestHelpers.Record(row: i + 2, url: $"https://h{i}.example.org/"));
        ctx.Records.Add(TestHelpers.Record(row: 20, url: "https://h0.example.org/"));

        await new AccessibilityStep(checker, Options.Create(new AccessibilityOptions { Enabled = true, MaxConcurrentChecks = 2 }),
            NullLogger<AccessibilityStep>.Instance).ExecuteAsync(ctx, CancellationToken.None);

        Assert.True(max <= 2, $"max concurrency {max}");
        Assert.Equal(10, calls);
        Assert.Equal(11, ctx.AccessibilityResults.Count);
    }

    [Fact]
    public async Task Accessibility_step_isolates_unexpected_checker_failures()
    {
        var checker = Substitute.For<IAccessibilityChecker>();
        checker.CheckAsync(Arg.Any<string>(), Arg.Any<CancellationToken>()).Returns<AccessibilityResult>(_ => throw new InvalidOperationException("x"));
        var ctx = new PipelineContext();
        ctx.Records.Add(TestHelpers.Record());

        await new AccessibilityStep(checker, Options.Create(new AccessibilityOptions { Enabled = true }), NullLogger<AccessibilityStep>.Instance)
            .ExecuteAsync(ctx, CancellationToken.None);
        Assert.Equal(AccessibilityStatus.Unknown, ctx.AccessibilityResults[2].Status);
    }
}
