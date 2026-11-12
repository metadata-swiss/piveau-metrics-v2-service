using System.Net;
using System.Text.Json;

namespace MetricsV2.IntegrationTests;

public class ErrorAndMetadataTests(MetricsApiFactory factory) : IClassFixture<MetricsApiFactory>
{
    [Fact]
    public async Task Missing_file_returns_400_problem()
    {
        var (status, body) = await TestApi.Post(factory, new MultipartFormDataContent { { new StringContent("x"), "other" } });
        Assert.Equal(HttpStatusCode.BadRequest, status);
        Assert.Equal(400, body.GetProperty("status").GetInt32());
    }

    [Fact]
    public async Task Empty_file_returns_400()
    {
        var (status, _) = await TestApi.Post(factory, TestApi.Upload(""));
        Assert.Equal(HttpStatusCode.BadRequest, status);
    }

    [Fact]
    public async Task Unsupported_file_type_returns_415()
    {
        var (status, _) = await TestApi.Post(factory, TestApi.Upload("hello", "data.exe"));
        Assert.Equal(HttpStatusCode.UnsupportedMediaType, status);
    }

    [Fact]
    public async Task Missing_required_column_returns_400_without_stack_trace()
    {
        var (status, body) = await TestApi.Post(factory, TestApi.Upload("title,description\nA,B\n"));
        Assert.Equal(HttpStatusCode.BadRequest, status);
        Assert.DoesNotContain("   at ", body.GetRawText());
    }

    [Fact]
    public async Task Csv_with_only_malformed_rows_returns_400()
    {
        var (status, _) = await TestApi.Post(factory, TestApi.Upload(TestApi.Header + "ds-1,a\nds-2,b\n"));
        Assert.Equal(HttpStatusCode.BadRequest, status);
    }

    [Fact]
    public async Task Correlation_id_is_echoed()
    {
        var client = factory.CreateClient();
        client.DefaultRequestHeaders.Add("X-Correlation-ID", "test-corr-123");
        var response = await client.PostAsync("/api/metrics/evaluate", TestApi.Upload(TestApi.Header + "ds-1,T,D,P,,,https://ok.example.org\n"));
        Assert.Equal("test-corr-123", response.Headers.GetValues("X-Correlation-ID").Single());
        var body = JsonDocument.Parse(await response.Content.ReadAsStringAsync()).RootElement;
        Assert.Equal("test-corr-123", body.GetProperty("correlationId").GetString());
    }

    [Fact]
    public async Task Health_endpoint_reports_rule_set_loaded()
    {
        var body = JsonDocument.Parse(await factory.CreateClient().GetStringAsync("/api/metrics/health")).RootElement;
        Assert.True(body.GetProperty("ruleSetLoaded").GetBoolean());
    }

    [Fact]
    public async Task Rules_endpoint_lists_loaded_shacl_rules()
    {
        var body = JsonDocument.Parse(await factory.CreateClient().GetStringAsync("/api/metrics/rules")).RootElement;
        Assert.Equal("demo-1.0", body.GetProperty("ruleSetVersion").GetString());
        Assert.Contains(body.GetProperty("rules").EnumerateArray(), r => r.GetProperty("ruleId").GetString() == "title-required");
    }

    [Fact]
    public async Task OpenApi_document_describes_binary_file_upload()
    {
        var doc = JsonDocument.Parse(await factory.CreateClient().GetStringAsync("/openapi/v1.json")).RootElement;
        var schema = doc.GetProperty("paths").GetProperty("/api/metrics/evaluate").GetProperty("post")
            .GetProperty("requestBody").GetProperty("content").GetProperty("multipart/form-data").GetProperty("schema");
        var file = schema.GetProperty("properties").GetProperty("file");
        if (file.TryGetProperty("$ref", out var reference))
            file = doc.GetProperty("components").GetProperty("schemas").GetProperty(reference.GetString()!.Split('/').Last());
        Assert.Equal("string", file.GetProperty("type").GetString());
        Assert.Equal("binary", file.GetProperty("format").GetString());
    }

    [Fact]
    public async Task Swagger_ui_is_served()
    {
        var response = await factory.CreateClient().GetAsync("/swagger/index.html");
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
    }
}
