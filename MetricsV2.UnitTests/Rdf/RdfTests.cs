using MetricsV2.Core.Configuration;
using MetricsV2.Core.Validation;
using MetricsV2.Infrastructure.Rdf;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;
using VDS.RDF;
using Options = Microsoft.Extensions.Options.Options;

namespace MetricsV2.UnitTests.Rdf;

public class ShaclRuleSetLoaderTests
{
    private static ShaclRuleSetLoader Loader => new(NullLogger<ShaclRuleSetLoader>.Instance);

    [Fact]
    public void Loads_demo_shacl_rule_set_with_version_and_rules()
    {
        var loaded = Loader.Load(TestHelpers.RulesDirectory, "fallback");

        Assert.True(loaded.Info.IsValid, string.Join("; ", loaded.Info.Errors));
        Assert.Equal("demo-1.0", loaded.Info.Version);
        Assert.NotNull(loaded.Shapes);
        Assert.Contains(loaded.Rules, r => r.RuleId == "title-required" && r.Property == "title");
        Assert.Contains(loaded.Rules, r => r.RuleId == "accessUrl-valid-http");
        Assert.Equal(8, loaded.Rules.Count);
    }

    [Fact]
    public void Malformed_rdf_file_yields_invalid_rule_set_with_error()
    {
        var loaded = Loader.Load(TestHelpers.FixtureDirectory("malformed"), "v");
        Assert.False(loaded.Info.IsValid);
        Assert.Contains(loaded.Info.Errors, e => e.Contains("broken.ttl"));
        Assert.Null(loaded.Shapes);
    }

    [Fact]
    public void Vocabulary_without_shapes_is_not_treated_as_rule_set()
    {
        var loaded = Loader.Load(TestHelpers.FixtureDirectory("vocabulary"), "v");
        Assert.False(loaded.Info.IsValid);
        Assert.Contains(loaded.Info.Errors, e => e.Contains("vocabulary"));
    }

    [Fact]
    public void Missing_directory_yields_invalid_rule_set()
    {
        var loaded = Loader.Load(Path.Combine(AppContext.BaseDirectory, "does-not-exist"), "v");
        Assert.False(loaded.Info.IsValid);
        Assert.Equal("v", loaded.Info.Version);
    }

    [Fact]
    public async Task Validator_fails_explicitly_when_rule_set_unavailable()
    {
        var validator = new ShaclRecordValidator(TestHelpers.DemoRuleSetProvider(TestHelpers.FixtureDirectory("malformed")),
            new CsvToRdfMapper(Options.Create(new RdfRulesOptions())));
        await Assert.ThrowsAsync<RuleSetUnavailableException>(() => validator.ValidateAsync([TestHelpers.Record()], CancellationToken.None));
    }
}

public class ShaclRecordValidatorTests
{
    private static async Task<Dictionary<string, bool>> Validate(Core.Models.DatasetRecord record)
    {
        var result = Assert.Single(await TestHelpers.DemoValidator().ValidateAsync([record], CancellationToken.None));
        return result.Findings.ToDictionary(f => f.RuleId, f => f.Passed);
    }

    [Fact]
    public async Task Complete_valid_record_passes_all_rules()
    {
        var findings = await Validate(TestHelpers.Record(modified: "2024-02-01T10:00:00Z"));
        Assert.Equal(8, findings.Count);
        Assert.All(findings, f => Assert.True(f.Value, f.Key));
    }

    [Fact]
    public async Task Missing_title_and_publisher_fail_their_rules_only()
    {
        var findings = await Validate(TestHelpers.Record(title: null, publisher: null));
        Assert.False(findings["title-required"]);
        Assert.False(findings["publisher-required"]);
        Assert.True(findings["description-required"]);
        Assert.True(findings["identifier-required"]);
    }

    [Theory]
    [InlineData("ftp://files.example.org/x")]
    [InlineData("not a url")]
    [InlineData("/relative/path")]
    public async Task Invalid_access_url_fails_http_rule(string url)
    {
        var findings = await Validate(TestHelpers.Record(url: url));
        Assert.False(findings["accessUrl-valid-http"]);
        Assert.True(findings["accessUrl-required"]);
    }

    [Fact]
    public async Task Missing_access_url_fails_required_but_not_format_rule()
    {
        var findings = await Validate(TestHelpers.Record(url: null));
        Assert.False(findings["accessUrl-required"]);
        Assert.True(findings["accessUrl-valid-http"]);
    }

    [Theory]
    [InlineData("01.02.2023", false)]
    [InlineData("2023-13-01", false)]
    [InlineData("2023-02-01", true)]
    [InlineData("2023-02-01T12:30:00+01:00", true)]
    public async Task Date_format_rule(string issued, bool expected)
    {
        var findings = await Validate(TestHelpers.Record(issued: issued));
        Assert.Equal(expected, findings["issued-date-format"]);
    }

    [Fact]
    public async Task Failure_messages_come_from_rdf_rules()
    {
        var result = Assert.Single(await TestHelpers.DemoValidator().ValidateAsync([TestHelpers.Record(title: null)], CancellationToken.None));
        var title = result.Findings.Single(f => f.RuleId == "title-required");
        Assert.Equal("Title is missing", title.Message);
        Assert.Equal("title", title.Property);
        Assert.Equal("violation", title.Severity);
    }

    [Fact]
    public async Task Multiple_records_are_validated_independently()
    {
        var results = await TestHelpers.DemoValidator().ValidateAsync(
            [TestHelpers.Record(row: 2), TestHelpers.Record(row: 3, title: null)], CancellationToken.None);
        Assert.True(results.Single(r => r.RowNumber == 2).Conforms);
        Assert.False(results.Single(r => r.RowNumber == 3).Conforms);
    }
}

public class CsvToRdfMapperTests
{
    [Fact]
    public void Maps_record_to_typed_subject_with_configured_predicates_and_skips_empty_values()
    {
        var mapper = new CsvToRdfMapper(Options.Create(new RdfRulesOptions()));
        var result = mapper.Map([TestHelpers.Record(row: 5, title: "My title", description: null)]);
        var g = result.Graph;
        var subject = result.SubjectsByRow[5];

        Assert.Equal("https://metrics.example.org/demo/record/row/5", ((IUriNode)subject).Uri.AbsoluteUri);
        Assert.Contains(g.GetTriplesWithSubject(subject), t =>
            t.Predicate is IUriNode { Uri.AbsoluteUri: "http://www.w3.org/1999/02/22-rdf-syntax-ns#type" } &&
            t.Object is IUriNode { Uri.AbsoluteUri: "http://www.w3.org/ns/dcat#Dataset" });
        Assert.Contains(g.GetTriplesWithSubject(subject), t =>
            t.Predicate is IUriNode { Uri.AbsoluteUri: "http://purl.org/dc/terms/title" } && t.Object is ILiteralNode { Value: "My title" });
        Assert.DoesNotContain(g.GetTriplesWithSubject(subject), t =>
            t.Predicate is IUriNode { Uri.AbsoluteUri: "http://purl.org/dc/terms/description" });
    }

    [Fact]
    public void Uses_configured_predicate_mapping()
    {
        var options = new RdfRulesOptions();
        options.Mapping.Properties["Title"] = "https://example.org/custom#name";
        var result = new CsvToRdfMapper(Options.Create(options)).Map([TestHelpers.Record()]);
        Assert.Contains(result.Graph.Triples, t => t.Predicate is IUriNode { Uri.AbsoluteUri: "https://example.org/custom#name" });
    }
}
