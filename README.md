# MetricsV2 – DCAT metadata quality API

ASP.NET Core (.NET 10) service for [piveau Metrics v2](https://doc.piveau.eu/metrics/v2/scoring/). Scores range from 0 to 7.5. Only per-indicator coverage is expressed as a percentage.

## Run and verify

From the repository root with the .NET 10 SDK and access to NuGet, run

```powershell
dotnet build metricsV2.slnx -c Release
dotnet test metricsV2.slnx -c Release --no-build
dotnet run --project metricsV2/metricsV2.csproj -c Release --no-build --no-launch-profile -- --urls http://localhost:5080
```

Open http://localhost:5080/swagger or use the OpenAPI document at /openapi/v1.json. The checked-in publish.zip predates catalog scoring. Build from source.

| Endpoint | Result |
|---|---|
| GET /api/score-catalog/{catalogId} | Complete catalog report from the I14Y Core RDF export |
| POST /api/score-catalog | Same calculation for one uploaded catalog |
| POST /api/score-dataset | Individual dataset metadata scores before aggregation |
| POST /api/score-distribution | Distribution scores excluding deprecated entries |
| POST /api/score-data-service | Data service scores for typed and linked services |

POST requests use multipart/form-data with a file field named file containing RDF/XML (.rdf). Use one catalog per graph. The request limit is 50 MiB including form overhead.

## Catalog acceptance check

On Windows with .NET 10, NuGet and BFS network access, run this from the repository root in PowerShell. No running API instance is required.

```powershell
.\Tests\Invoke-I14yLive.ps1
```

The script builds the Release solution, runs NUnit, starts a local API on port 5080 (override with `-Port`), checks six catalog IDs and stops its own process. Results and logs are saved under `Tests/TestResults/Live-*`. The checks verify identity, counts, score bounds and coverage arithmetic. Only SFTI also has an independent score calculation. It expects a service-only RDF/XML catalog with explicitly linked services, checks all 18 indicators and compares pass counts and the mean with the API. This second fetch and the HEAD requests can differ if data or availability changes between runs. Review failures against the saved JSON and reference CSV. A failed build or test stops the run before catalog requests.

Run in a second PowerShell terminal with network access to I14Y Core. The service requests DcatCatalogs/{catalogId}/export/RDF relative to Catalog:BaseUrl (override via Catalog__BaseUrl). It sends no credentials. The export has a 30-second timeout and a 50 MiB response limit.

```powershell
$id = 'e74a6158-4410-498d-a2cb-22da918b7b8a'
$report = Invoke-RestMethod "http://localhost:5080/api/score-catalog/$id"
$report | Select-Object catalogUri, score, maxScore, datasetCount, distributionCount, dataServiceCount, standaloneDataServiceCount
$report.coverage.datasets | Format-Table
```

Confirm the identity and counts against the same export. A nonempty catalog should have the expected eligible datasets or standalone services. Check that maxScore is 7.5 and score is within range. Upload the same export to compare results under identical network conditions.

```powershell
curl.exe -F "file=@catalog.rdf" http://localhost:5080/api/score-catalog
```

The graph must contain exactly one `dcat:Catalog`. Missing or multiple catalogs return 400 for uploads and 502 for I14Y exports. A zero GUID returns 400. A missing upstream catalog returns 404. A failed or invalid export returns 502 and an export timeout returns 504. A valid empty catalog scores zero.

## Catalog calculation

Each dataset contributes the mean of its own score, the average of its active distributions and the average of distinct embedded services reached through those distributions. Absent groups are omitted. A metadata-only dataset contributes its own score. Distributions marked with adms:status http://purl.org/adms/status/Deprecated are skipped. Datasets with only deprecated distributions are excluded.

The catalog score averages these dataset results and each standalone `dcat:service` once. A service counts as embedded only when an active distribution of an included dataset references it through `dcat:accessService`. A link from a deprecated distribution alone therefore leaves a catalog service standalone. The final mean is rounded to four decimal places. Coverage reports passed and evaluated counts separately for datasets, distributions and services.

## Distribution response example

```json
{
  "distributionCount": 1,
  "averageScore": 7.5,
  "maxScore": 7.5,
  "distributions": [
    {
      "distributionUri": "https://example.org/distribution/1",
      "score": 7.5,
      "maxScore": 7.5,
      "results": [
        {
          "dimension": 0,
          "indicator": "Description",
          "property": "dct:description",
          "importance": 1,
          "weight": 0.5,
          "passed": true,
          "score": 0.5,
          "detail": null
        }
      ]
    }
  ]
}
```

## Distribution metrics

| Dimension | Indicator | Property | DCAT-AP Importance | Weight | Metric definition |
|---|---|---|---|---|---|
| Findability | Description | `dct:description` | Recommended | 0.50 | The property is set. |
| Findability | Title | `dct:title` | Optional | 0.25 | The property is set. |
| Findability | Date of issue | `dct:issued` | Optional | 0.25 | The property is set. |
| Findability | Modification date | `dct:modified` | Optional | 0.25 | The property is set. |
| Accessibility | Access URL | `dcat:accessURL` | Mandatory | 1.00 | The property is set and has a valid URL format. |
| Accessibility | Format | `dct:format` | Recommended | 0.50 | The property is set. |
| Accessibility | Access URL accessibility test | `dcat:accessURL` | Mandatory | 0.25 | The URL returns an HTTP 2xx response to a HEAD request. |
| Accessibility | Download URL | `dcat:downloadURL` | Optional | 0.25 | The property is set and has a valid URL format. |
| Accessibility | Download URL accessibility test | `dcat:downloadURL` | Optional | 0.25 | The URL returns an HTTP 2xx response to a HEAD request. |
| Accessibility | Media type | `dcat:mediaType` | Optional | 0.25 | The property is set. |
| Accessibility | File size | `dcat:byteSize` | Optional | 0.25 | The property is set. |
| Interoperability | Format from vocabulary | `dct:format` | Recommended | 0.50 | The [EU file-type vocabulary](https://op.europa.eu/en/web/eu-vocabularies/concept-scheme/-/resource?uri=http://publications.europa.eu/resource/authority/file-type) is used. |
| Interoperability | Non-proprietary | `dct:format` | Recommended | 0.50 | The format is marked as non-proprietary in the file-type vocabulary. |
| Interoperability | Machine readable | `dct:format` | Recommended | 0.50 | The format is marked as machine-readable in the file-type vocabulary. |
| Interoperability | Media type from vocabulary | `dcat:mediaType` | Optional | 0.25 | The media type is in the IANA register. |
| Reusability | License information | `dct:license` | Recommended | 0.50 | The property is set. |
| Reusability | License vocabulary | `dct:license` | Recommended | 0.50 | The [DCAT-AP CH licence vocabulary](https://www.dcat-ap.ch/vocabulary/licenses/20240716.html) is used. |
| Reusability | Rights | `dct:rights` | Optional | 0.25 | The property is set. |
| Reusability | Documentation | `foaf:page` | Optional | 0.25 | The property is set. |
| Reusability | Status | `adms:status` | Optional | 0.25 | The property is set. |

A passed indicator scores its full weight, a failed one scores 0. The distribution score is the sum of all indicator scores; `averageScore` is the mean over all distributions in the file.

## Accessibility checks

`HttpHeadAccessibilityChecker` sends an HTTP HEAD request (10 s timeout) to each valid http/https URL. Any 2xx response passes; non-2xx responses, timeouts and network errors fail. Invalid URLs are not requested.

## Vocabularies and network requirements

File types and media types are loaded on demand from I14Y input-backend. File type flags come from data.europa.eu SPARQL. Successful lookups populate in-memory lists. Dataset access rights use a built-in list. Vocabulary outages may prevent scoring.

For distributions and data services, the License vocabulary check awards 0.50 and 0.25 points respectively if any `dct:license` value matches one of the seven DCAT-AP CH IRIs exactly. These are `terms_open`, `terms_by`, `terms_ask` and `terms_by_ask` under `http://dcat-ap.ch/vocabulary/licenses/`, plus the Creative Commons IRIs for CC0 1.0, CC BY 4.0 and CC BY-SA 4.0. EU authority IRIs still count as licence information but earn no vocabulary points.

URL checks make outbound requests to addresses in the metadata. Run only with trusted input and appropriate network egress restrictions. Checks are sequential, so large catalogs with unreachable URLs can take substantially longer than the export itself.
