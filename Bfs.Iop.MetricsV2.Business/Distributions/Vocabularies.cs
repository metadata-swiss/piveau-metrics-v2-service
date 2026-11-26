using Bfs.Iop.MetricsV2.Abstractions.Distributions;

namespace Bfs.Iop.MetricsV2.Business.Distributions;

/// <summary>Built-in snapshot of the vocabularies; replace it to load the full vocabularies.</summary>
public sealed class DefaultDistributionVocabularies : IDistributionVocabularies
{
    public const string FileTypeBase = "http://publications.europa.eu/resource/authority/file-type/";
    public const string LicenceBase = "http://publications.europa.eu/resource/authority/licence/";
    private static readonly string[] IanaBases =
    [
        "http://www.iana.org/assignments/media-types/",
        "https://www.iana.org/assignments/media-types/"
    ];

    // Snapshot of the EU file-type vocabulary (non-proprietary / machine-readable flags per op.europa.eu).
    private static readonly Dictionary<string, FileTypeEntry> FileTypes = new FileTypeEntry[]
    {
        new("CSV", true, true), new("TSV", true, true), new("JSON", true, true), new("JSON_LD", true, true),
        new("GEOJSON", true, true), new("XML", true, true), new("RDF", true, true), new("RDF_XML", true, true),
        new("RDF_TURTLE", true, true), new("RDF_N_TRIPLES", true, true), new("RDF_N_QUADS", true, true),
        new("RDF_TRIG", true, true), new("N3", true, true), new("RDFA", true, true), new("SPARQLQ", true, true),
        new("ODS", true, true), new("ODT", true, false), new("ODP", true, false), new("ODF", true, false),
        new("HTML", true, true), new("XHTML", true, true), new("TXT", true, false), new("PDF", true, false),
        new("PDFA1A", true, false), new("PDFA1B", true, false), new("PNG", true, false), new("JPEG", false, false),
        new("TIFF", true, false), new("GIF", true, false), new("SVG", true, true), new("GML", true, true),
        new("KML", true, true), new("KMZ", true, true), new("GPKG", true, true), new("NETCDF", true, true),
        new("HDF", true, true), new("PARQUET", true, true), new("AVRO", true, true), new("YAML", true, true),
        new("ATOM", true, true), new("RSS", true, true), new("ZIP", true, false), new("GZIP", true, false),
        new("TAR", true, false), new("7Z", true, false), new("SHP", false, true), new("XLS", false, true),
        new("XLSX", true, true), new("DOC", false, false), new("DOCX", true, false), new("PPT", false, false),
        new("PPTX", true, false), new("MDB", false, true), new("DBF", true, true), new("GDB", false, true),
        new("WMS_SRVC", true, true), new("WFS_SRVC", true, true), new("WMTS_SRVC", true, true),
        new("GTFS", true, true), new("NETEX", true, true), new("SDMX", true, true), new("XSD", true, true),
        new("MAP_SRVC", true, true), new("REST", true, true), new("SPARQL_RES", true, true)
    }.ToDictionary(e => e.Code, StringComparer.OrdinalIgnoreCase);

    // Snapshot of commonly used IANA media types.
    private static readonly HashSet<string> MediaTypes = new(StringComparer.OrdinalIgnoreCase)
    {
        "text/csv", "text/tab-separated-values", "text/plain", "text/html", "text/xml", "text/turtle", "text/n3",
        "application/json", "application/ld+json", "application/geo+json", "application/xml", "application/rdf+xml",
        "application/n-triples", "application/n-quads", "application/trig", "application/pdf", "application/zip",
        "application/gzip", "application/x-tar", "application/vnd.ms-excel",
        "application/vnd.openxmlformats-officedocument.spreadsheetml.sheet",
        "application/vnd.openxmlformats-officedocument.wordprocessingml.document",
        "application/vnd.oasis.opendocument.spreadsheet", "application/vnd.oasis.opendocument.text",
        "application/msword", "application/vnd.google-earth.kml+xml", "application/vnd.google-earth.kmz",
        "application/geopackage+sqlite3", "application/x-netcdf", "application/vnd.apache.parquet",
        "application/sparql-results+json", "application/sparql-results+xml", "application/atom+xml",
        "application/rss+xml", "application/yaml", "application/xhtml+xml", "application/gml+xml",
        "image/png", "image/jpeg", "image/tiff", "image/gif", "image/svg+xml"
    };

    public FileTypeEntry? TryFindFileType(string format)
    {
        if (!format.StartsWith(FileTypeBase, StringComparison.OrdinalIgnoreCase))
        {
            return null;
        }

        var code = format[FileTypeBase.Length..].Trim('/');
        return FileTypes.GetValueOrDefault(code);
    }

    public bool IsLicenceFromVocabulary(string licence) =>
        licence.StartsWith(LicenceBase, StringComparison.OrdinalIgnoreCase)
        && licence.Length > LicenceBase.Length;

    public bool IsIanaMediaType(string mediaType)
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

        return MediaTypes.Contains(value.Split(';')[0].Trim());
    }
}
