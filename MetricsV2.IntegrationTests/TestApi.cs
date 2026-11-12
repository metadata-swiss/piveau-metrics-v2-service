using System.Net;
using System.Net.Http.Headers;
using System.Text;
using System.Text.Json;

namespace MetricsV2.IntegrationTests;

internal static class TestApi
{
    public const string Header = "dataset_id,title,description,publisher,issued,modified,access_url\n";

    public static MultipartFormDataContent Upload(string content, string fileName = "data.csv")
    {
        var file = new ByteArrayContent(Encoding.UTF8.GetBytes(content));
        file.Headers.ContentType = new MediaTypeHeaderValue("text/csv");
        return new MultipartFormDataContent { { file, "file", fileName } };
    }

    public static async Task<(HttpStatusCode Status, JsonElement Body)> Post(MetricsApiFactory factory, HttpContent content)
    {
        var response = await factory.CreateClient().PostAsync("/api/metrics/evaluate", content);
        var text = await response.Content.ReadAsStringAsync();
        return (response.StatusCode, JsonDocument.Parse(text).RootElement.Clone());
    }

    public static string SamplesPath(string name)
    {
        var dir = new DirectoryInfo(AppContext.BaseDirectory);
        while (dir is not null && !File.Exists(Path.Combine(dir.FullName, "MetricsV2.slnx"))) dir = dir.Parent;
        return Path.Combine(dir!.FullName, "samples", name);
    }
}
