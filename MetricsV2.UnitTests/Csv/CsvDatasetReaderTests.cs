using MetricsV2.Core.Configuration;
using MetricsV2.Core.Validation;
using MetricsV2.Infrastructure.Csv;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;

namespace MetricsV2.UnitTests.Csv;

public class CsvDatasetReaderTests
{
    private const string Header = "dataset_id,title,description,publisher,issued,modified,access_url\n";

    private static CsvDatasetReader Reader(CsvOptions? options = null) =>
        new(Options.Create(options ?? new CsvOptions()), NullLogger<CsvDatasetReader>.Instance);

    [Fact]
    public async Task Parses_valid_rows_into_domain_records()
    {
        var result = await Reader().ReadAsync(TestHelpers.Csv(Header +
            "ds-1,Title,Desc,Pub,2024-01-01,,https://data.example.org/a\n"), CancellationToken.None);

        var r = Assert.Single(result.Records);
        Assert.Empty(result.Errors);
        Assert.Equal(2, r.RowNumber);
        Assert.Equal("ds-1", r.DatasetId);
        Assert.Equal("Pub", r.Publisher);
        Assert.Null(r.Modified);
        Assert.Equal("https://data.example.org/a", r.AccessUrl);
    }

    [Fact]
    public async Task Handles_quoted_fields_with_commas_quotes_newlines_and_utf8()
    {
        var result = await Reader().ReadAsync(TestHelpers.Csv(Header +
            "ds-1,\"Gebäude \"\"Zürich\"\"\",\"Line one, with comma\nline two\",Pub,,,https://x.example.org\n"), CancellationToken.None);

        var r = Assert.Single(result.Records);
        Assert.Equal("Gebäude \"Zürich\"", r.Title);
        Assert.Equal("Line one, with comma\nline two", r.Description);
    }

    [Fact]
    public async Task Missing_required_column_throws_input_validation_exception()
    {
        var ex = await Assert.ThrowsAsync<InputValidationException>(() =>
            Reader().ReadAsync(TestHelpers.Csv("title,description\nA,B\n"), CancellationToken.None));
        Assert.Contains("dataset_id", ex.Message);
    }

    [Fact]
    public async Task Empty_input_throws()
    {
        await Assert.ThrowsAsync<InputValidationException>(() => Reader().ReadAsync(TestHelpers.Csv(""), CancellationToken.None));
    }

    [Fact]
    public async Task Malformed_rows_are_reported_with_row_numbers_and_valid_rows_kept()
    {
        var result = await Reader().ReadAsync(TestHelpers.Csv(Header +
            "ds-1,T,D,P,,,https://a.example.org\n" +
            "ds-2,only,three\n" +
            ",T,D,P,,,https://b.example.org\n" +
            "ds-4,T,D,P,,,https://c.example.org\n"), CancellationToken.None);

        Assert.Equal(["ds-1", "ds-4"], result.Records.Select(r => r.DatasetId));
        Assert.Collection(result.Errors,
            e => { Assert.Equal(3, e.RowNumber); Assert.Equal("csv-field-count", e.Code); },
            e => { Assert.Equal(4, e.RowNumber); Assert.Equal("csv-required-field", e.Code); });
    }

    [Fact]
    public async Task Missing_optional_metadata_values_become_null()
    {
        var result = await Reader().ReadAsync(TestHelpers.Csv(Header + "ds-1,,,,,,\n"), CancellationToken.None);
        var r = Assert.Single(result.Records);
        Assert.Null(r.Title);
        Assert.Null(r.Description);
        Assert.Null(r.AccessUrl);
    }

    [Fact]
    public async Task Exceeding_max_records_throws()
    {
        var csv = Header + string.Concat(Enumerable.Range(1, 3).Select(i => $"ds-{i},T,D,P,,,https://a.example.org\n"));
        await Assert.ThrowsAsync<InputValidationException>(() =>
            Reader(new CsvOptions { MaxRecords = 2 }).ReadAsync(TestHelpers.Csv(csv), CancellationToken.None));
    }

    [Fact]
    public async Task Custom_column_mapping_is_applied()
    {
        var options = new CsvOptions();
        options.ColumnMapping["DatasetId"] = "id";
        options.ColumnMapping["Title"] = "name";
        var result = await Reader(options).ReadAsync(TestHelpers.Csv("id;name\nX-1;My title\n".Replace(';', ',')), CancellationToken.None);

        var r = Assert.Single(result.Records);
        Assert.Equal("X-1", r.DatasetId);
        Assert.Equal("My title", r.Title);
    }

    [Fact]
    public async Task Semicolon_file_with_aliased_columns_is_parsed()
    {
        var options = new CsvOptions { Delimiter = "auto" };
        options.ColumnAliases["DatasetId"] = ["catalogue_id"];
        options.ColumnAliases["Publisher"] = ["organisation"];
        options.ColumnAliases["AccessUrl"] = ["url"];
        var result = await Reader(options).ReadAsync(TestHelpers.Csv(
            "organisation;catalogue_id;identifiant_organisation;records_premiere_page;url\n" +
            "Chancellerie d'État  (LU);fcea42ac;CH_KT_LUZERN;1;https://core.i14y.c.bfs.admin.ch/api/DcatCatalogs/fcea42ac/records\n"),
            CancellationToken.None);

        Assert.Empty(result.Errors);
        var r = Assert.Single(result.Records);
        Assert.Equal("fcea42ac", r.DatasetId);
        Assert.Equal("Chancellerie d'État  (LU)", r.Publisher);
        Assert.Equal("https://core.i14y.c.bfs.admin.ch/api/DcatCatalogs/fcea42ac/records", r.AccessUrl);
    }

    [Fact]
    public async Task Invalid_utf8_is_rejected()
    {
        var bytes = new byte[] { (byte)'d', (byte)'a', (byte)'t', 0xC3, 0x28, (byte)'\n' };
        await Assert.ThrowsAsync<InputValidationException>(() => Reader().ReadAsync(new MemoryStream(bytes), CancellationToken.None));
    }

    [Fact]
    public async Task Cancellation_is_honoured()
    {
        using var cts = new CancellationTokenSource();
        cts.Cancel();
        await Assert.ThrowsAnyAsync<OperationCanceledException>(() =>
            Reader().ReadAsync(TestHelpers.Csv(Header + "ds-1,T,D,P,,,https://a.example.org\n"), cts.Token));
    }
}
