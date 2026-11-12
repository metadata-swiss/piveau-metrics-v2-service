using System.Net;

namespace MetricsV2.IntegrationTests;

public class EvaluateTests(MetricsApiFactory factory) : IClassFixture<MetricsApiFactory>
{
    [Fact]
    public async Task Valid_csv_runs_full_pipeline_and_returns_scores()
    {
        var (status, body) = await TestApi.Post(factory, TestApi.Upload(TestApi.Header +
            "ds-1,Title,Desc,Pub,2024-01-01,2024-02-01,https://ok.example.org/a\n" +
            "ds-2,Title 2,Desc,Pub,2024-01-01,2024-02-01,https://missing.example.org/b\n"));

        Assert.Equal(HttpStatusCode.OK, status);
        Assert.Equal("completed", body.GetProperty("status").GetString());
        Assert.Equal(["Input", "Annotation", "Accessibility", "Scoring"],
            body.GetProperty("pipelineExecution").EnumerateArray().Select(s => s.GetProperty("step").GetString()));

        var entities = body.GetProperty("entities").EnumerateArray().ToList();
        Assert.Equal(2, entities.Count);
        Assert.Equal("accessible", entities[0].GetProperty("accessibility").GetProperty("status").GetString());
        Assert.Equal("inaccessible", entities[1].GetProperty("accessibility").GetProperty("status").GetString());
        Assert.Equal(1.0, entities[0].GetProperty("score").GetDouble());
        Assert.True(entities[1].GetProperty("score").GetDouble() < 1.0);
        Assert.Equal("demo-1.0", body.GetProperty("ruleSetVersion").GetString());
    }

    [Fact]
    public async Task Invalid_records_produce_shacl_findings_and_rejected_rows()
    {
        var (status, body) = await TestApi.Post(factory, TestApi.Upload(TestApi.Header +
            "ds-1,,Desc,,01.01.2024,,ftp://files.example.org/x\n" +
            "ds-2,short\n"));

        Assert.Equal(HttpStatusCode.OK, status);
        Assert.Equal("completedWithErrors", body.GetProperty("status").GetString());
        var entity = Assert.Single(body.GetProperty("entities").EnumerateArray());
        var failed = entity.GetProperty("validations").EnumerateArray()
            .Where(v => !v.GetProperty("passed").GetBoolean()).Select(v => v.GetProperty("ruleId").GetString()).ToList();
        Assert.Contains("title-required", failed);
        Assert.Contains("publisher-required", failed);
        Assert.Contains("issued-date-format", failed);
        Assert.Contains("accessUrl-valid-http", failed);
        Assert.Equal("unknown", entity.GetProperty("accessibility").GetProperty("status").GetString());
        var rejected = Assert.Single(body.GetProperty("rejectedRecords").EnumerateArray());
        Assert.Equal(3, rejected.GetProperty("rowNumber").GetInt32());
    }

    [Theory]
    [InlineData("valid-datasets.csv")]
    [InlineData("invalid-datasets.csv")]
    public async Task Sample_files_are_processed(string name)
    {
        var (status, body) = await TestApi.Post(factory, TestApi.Upload(await File.ReadAllTextAsync(TestApi.SamplesPath(name)), name));
        Assert.Equal(HttpStatusCode.OK, status);
        Assert.NotEmpty(body.GetProperty("entities").EnumerateArray());
    }

    [Fact]
    public async Task Ssrf_targets_in_csv_are_never_requested()
    {
        var before = factory.OutboundRequestCount;
        var (status, body) = await TestApi.Post(factory, TestApi.Upload(TestApi.Header +
            "ds-1,T,D,P,2024-01-01,,http://169.254.169.254/latest/meta-data\n" +
            "ds-2,T,D,P,2024-01-01,,http://localhost/admin\n"));

        Assert.Equal(HttpStatusCode.OK, status);
        Assert.Equal(before, factory.OutboundRequestCount);
        Assert.All(body.GetProperty("entities").EnumerateArray(),
            e => Assert.Equal("unknown", e.GetProperty("accessibility").GetProperty("status").GetString()));
    }

    [Fact]
    public async Task Concurrent_requests_are_isolated()
    {
        var results = await Task.WhenAll(Enumerable.Range(0, 8).Select(i => TestApi.Post(factory, TestApi.Upload(TestApi.Header +
            string.Concat(Enumerable.Range(0, i + 1).Select(j => $"ds-{i}-{j},T,D,P,2024-01-01,,https://ok.example.org/{j}\n"))))));

        Assert.Equal(8, results.Select(r => r.Body.GetProperty("evaluationId").GetString()).Distinct().Count());
        for (var i = 0; i < 8; i++)
        {
            var entities = results[i].Body.GetProperty("entities").EnumerateArray().ToList();
            Assert.Equal(i + 1, entities.Count);
            Assert.All(entities, e => Assert.StartsWith($"ds-{i}-", e.GetProperty("datasetId").GetString()));
        }
    }
}
