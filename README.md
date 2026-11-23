# MetricsV2 - Distribution Metrics Service

ASP.NET Core (.NET 10) Web API that scores the metadata quality of DCAT-AP **distributions**. Upload an RDF/XML file and every `dcat:Distribution` in it is evaluated against the metrics v2 rule set (maximum score per distribution: **7.5**).

## Architecture

```mermaid
flowchart LR
    Client -->|multipart .rdf| API[POST /api/score-distribution]
    API --> Scorer[DistributionScorer]
    Scorer --> Parser[dotNetRDF RdfXmlParser]
    Scorer --> Rules[DistributionRules]
    Rules --> Vocab[IDistributionVocabularies]
    Rules --> Http[IUrlAccessibilityChecker: HTTP HEAD]
    Scorer --> Report[DistributionScoreReport JSON]
```

| Project | Responsibility |
|---|---|
| `Bfs.Iop.MetricsV2.Abstractions` | Contracts and models: `IDistributionScorer`, `IDistributionVocabularies`, `IUrlAccessibilityChecker`, `DistributionScoreReport`, `MetricDimension`, `DcatApImportance` |
| `Bfs.Iop.MetricsV2.Business` | `DistributionScorer`, rule set (`DistributionRules`), `DefaultDistributionVocabularies`, `HttpHeadAccessibilityChecker`, `UrlValidator` |
| `MetricsV2` | Web API host: `ScoreDistributionController`, ProblemDetails, OpenAPI + Swagger UI |
| `Tests/Bfs.Iop.MetricsV2.Business.Tests` | NUnit + AwesomeAssertions tests for the scorer, every indicator, rules and vocabularies |

Distributions are found via `rdf:type dcat:Distribution` and via `dcat:distribution` links from datasets (URI and blank nodes).

## Run

```powershell
dotnet build MetricsV2.slnx
dotnet run --project MetricsV2
```

Open `/swagger` (the root URL redirects there), expand `POST /api/score-distribution`, choose an `.rdf` file and execute. Or:

```powershell
curl.exe -F "file=@distribution.rdf" http://localhost:<port>/api/score-distribution
```

| Endpoint | Purpose |
|---|---|
| `POST /api/score-distribution` | Upload RDF/XML (`file` form field, `.rdf`, max 50 MB); returns per-distribution scores and indicator results |
| `GET /openapi/v1.json` | OpenAPI document |
| `GET /swagger` | Swagger UI |

Errors are returned as ProblemDetails (with `correlationId`): 400 for missing/empty file, non-`.rdf` extension or invalid RDF/XML.

### Response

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
          "dimension": "Findability",
          "indicator": "Description",
          "property": "dct:description",
          "importance": "Recommended",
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
| Reusability | License vocabulary | `dct:license` | Recommended | 0.50 | The [EU licence vocabulary](https://op.europa.eu/en/web/eu-vocabularies/concept-scheme/-/resource?uri=http://publications.europa.eu/resource/authority/licence) is used. |
| Reusability | Rights | `dct:rights` | Optional | 0.25 | The property is set. |
| Reusability | Documentation | `foaf:page` | Optional | 0.25 | The property is set. |
| Reusability | Status | `adms:status` | Optional | 0.25 | The property is set. |

A passed indicator scores its full weight, a failed one scores 0. The distribution score is the sum of all indicator scores; `averageScore` is the mean over all distributions in the file.

## Accessibility checks

`HttpHeadAccessibilityChecker` sends an HTTP HEAD request (10 s timeout) to each valid http/https URL. Any 2xx response passes; non-2xx responses, timeouts and network errors fail. Invalid URLs are not requested.

## Vocabularies

`DefaultDistributionVocabularies` contains a built-in snapshot of the EU file-type vocabulary (with non-proprietary / machine-readable flags), the EU licence base URI and common IANA media types. To use the full vocabularies, provide another `IDistributionVocabularies` implementation and register it in `Program.cs`.

## Test

```powershell
dotnet test MetricsV2.slnx
```

## Limitations

- Only RDF/XML input is supported.
- Only distribution metrics are implemented (no dataset/catalogue metrics yet).
- Vocabularies are a static snapshot, not loaded from op.europa.eu / IANA.
- Accessibility results depend on remote servers; servers that reject HEAD requests fail the test.
