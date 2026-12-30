using System.Net.Http.Json;
using Bfs.Iop.MetricsV2.Abstractions.Distributions;
using Bfs.Iop.MetricsV2.Business.Extensions;

namespace Bfs.Iop.MetricsV2.Business.Distributions;

/// <summary>
/// Distribution vocabularies. File types are loaded on first use from i14y (codes)
/// and data.europa.eu (non-proprietary / machine-readable flags) and then cached.
/// </summary>
public sealed class DefaultDistributionVocabulary(HttpClient httpClient) : IDistributionVocabulary
{
    public const string FileTypeBase = "http://publications.europa.eu/resource/authority/file-type/";
    public const string LicenceBase = "http://dcat-ap.ch/vocabulary/licenses/";

    public const string I14yFileTypesUrl =
        "https://input-backend.i14y.c.bfs.admin.ch/api/ConceptView/01a18804-18bd-71aa-8360-c7506328b196/codelist-entries/by-root";

    public const string EuSparqlUrl = "https://data.europa.eu/sparql";

    private const string FlagQuery = """
        PREFIX euvoc: <http://publications.europa.eu/ontology/euvoc#>
        PREFIX skos: <http://www.w3.org/2004/02/skos/core#>
        PREFIX dc: <http://purl.org/dc/elements/1.1/>
        SELECT DISTINCT ?code ?machineReadable ?nonProprietary WHERE {
          ?s skos:inScheme <http://publications.europa.eu/resource/authority/file-type> ;
             dc:identifier ?code .
          OPTIONAL { ?s euvoc:machineReadable ?machineReadable }
          OPTIONAL { ?s euvoc:nonPropExt ?nonProprietary }
        }
        """;

    private static readonly string[] IanaBases =
    [
        "http://www.iana.org/assignments/media-types/",
        "https://www.iana.org/assignments/media-types/"
    ];

    public const string I14yMediaTypesUrl =
        "https://input-backend.i14y.c.bfs.admin.ch/api/ConceptView/08dc23dd-d1de-1a7d-b342-8c6d89d0eb75/codelist-entries/by-root";

    private readonly SemaphoreSlim _loadLock = new(1, 1);
    private Dictionary<string, FileTypeEntry>? _fileTypes;
    private HashSet<string>? _mediaTypes;

    public async Task<FileTypeEntry?> TryFindFileTypeAsync(string format, CancellationToken cancellationToken)
    {
        var code = format.EuAuthorityCode(FileTypeBase);
        if (code is null)
        {
            return null;
        }

        var fileTypes = await GetFileTypesAsync(cancellationToken);
        return fileTypes.GetValueOrDefault(code);
    }

    public bool IsLicenceFromVocabulary(string licence) =>
        licence is LicenceBase + "terms_open"
            or LicenceBase + "terms_by"
            or LicenceBase + "terms_ask"
            or LicenceBase + "terms_by_ask"
            or "https://creativecommons.org/publicdomain/zero/1.0/"
            or "https://creativecommons.org/licenses/by/4.0/"
            or "https://creativecommons.org/licenses/by-sa/4.0/";

    public async Task<bool> IsIanaMediaTypeAsync(string mediaType, CancellationToken cancellationToken)
    {
        var value = mediaType;
        foreach (var b in IanaBases)
        {
            if (value.StartsWith(b, StringComparison.OrdinalIgnoreCase))
            {
                value = value[b.Length..];
                break;
            }
        }

        var mediaTypes = await GetMediaTypesAsync(cancellationToken);
        return mediaTypes.Contains(value.Split(';')[0].Trim());
    }

    private async Task<HashSet<string>> GetMediaTypesAsync(CancellationToken cancellationToken)
    {
        if (_mediaTypes is not null)
        {
            return _mediaTypes;
        }

        await _loadLock.WaitAsync(cancellationToken);
        try
        {
            if (_mediaTypes is null)
            {
                var entries = await httpClient.GetFromJsonAsync<List<I14yCodeListEntry>>(I14yMediaTypesUrl, cancellationToken) ?? [];
                _mediaTypes = entries
                    .Select(e => e.Value?.Trim())
                    .OfType<string>()
                    .Where(v => v.Length > 0)
                    .ToHashSet(StringComparer.OrdinalIgnoreCase);
            }

            return _mediaTypes;
        }
        finally
        {
            _loadLock.Release();
        }
    }

    private async Task<Dictionary<string, FileTypeEntry>> GetFileTypesAsync(CancellationToken cancellationToken)
    {
        if (_fileTypes is not null)
        {
            return _fileTypes;
        }

        await _loadLock.WaitAsync(cancellationToken);
        try
        {
            return _fileTypes ??= await LoadFileTypesAsync(cancellationToken);
        }
        finally
        {
            _loadLock.Release();
        }
    }

    private async Task<Dictionary<string, FileTypeEntry>> LoadFileTypesAsync(CancellationToken cancellationToken)
    {
        var codes = await httpClient.GetFromJsonAsync<List<I14yCodeListEntry>>(I14yFileTypesUrl, cancellationToken) ?? [];

        using var request = new HttpRequestMessage(HttpMethod.Get, $"{EuSparqlUrl}?query={Uri.EscapeDataString(FlagQuery)}");
        request.Headers.Accept.ParseAdd("application/sparql-results+json");
        using var response = await httpClient.SendAsync(request, cancellationToken);
        response.EnsureSuccessStatusCode();
        var sparql = await response.Content.ReadFromJsonAsync<SparqlResult>(cancellationToken);

        var flags = (sparql?.Results?.Bindings ?? [])
            .Where(b => !string.IsNullOrWhiteSpace(b.Code?.Value))
            .GroupBy(b => b.Code!.Value!.Trim(), StringComparer.OrdinalIgnoreCase)
            .ToDictionary(
                g => g.Key,
                g => new FileTypeEntry(g.Key, g.Any(b => IsTrue(b.NonProprietary)), g.Any(b => IsTrue(b.MachineReadable))),
                StringComparer.OrdinalIgnoreCase);

        return codes
            .Select(c => c.Value?.Trim())
            .OfType<string>()
            .Where(code => code.Length > 0)
            .Distinct(StringComparer.OrdinalIgnoreCase)
            .ToDictionary(
                code => code,
                code => flags.TryGetValue(code, out var f) ? f with { Code = code } : new FileTypeEntry(code, false, false),
                StringComparer.OrdinalIgnoreCase);
    }

    private static bool IsTrue(SparqlValue? value) =>
        value?.Value == "1" || (bool.TryParse(value?.Value, out var flag) && flag);

    private sealed record I14yCodeListEntry(string? Value);

    private sealed record SparqlResult(SparqlResults? Results);

    private sealed record SparqlResults(List<SparqlBinding>? Bindings);

    private sealed record SparqlBinding(SparqlValue? Code, SparqlValue? MachineReadable, SparqlValue? NonProprietary);

    private sealed record SparqlValue(string? Value);
}
