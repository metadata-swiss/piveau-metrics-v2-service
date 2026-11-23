# MetricsV2 - Metadata Quality Assessment Service

ASP.NET Core (.NET 10) Web API that evaluates dataset metadata uploaded as CSV. One upload runs the full pipeline: **Input -> Annotation (RDF/SHACL) -> Accessibility (HTTP) -> Scoring**.

> The SHACL rules (`MetricsV2/rules/demo-dataset-shapes.ttl`), CSV schema and scoring model are **demonstration artefacts**, not official BFS rules or metrics.

## Architecture

```mermaid
flowchart LR
    Client -->|multipart CSV| API[POST /api/metrics/evaluate]
    API --> Orchestrator[PipelineOrchestrator]
    Orchestrator --> Input[InputStep: CsvHelper]
    Input --> Annotation[AnnotationStep: CSV to RDF + SHACL]
    Annotation --> Access[AccessibilityStep: HTTP HEAD + SSRF guard]
    Access --> Scoring[ScoringStep: weighted score]
    Scoring --> Response[EvaluationResponse JSON]
```

| Project | Responsibility |
|---|---|
| `MetricsV2.Core` | Domain models, options, `IPipelineStep`, orchestrator, steps, scoring engine |
| `MetricsV2.Infrastructure` | CSV reader, CSV-to-RDF mapper, SHACL loader/validator (dotNetRDF), HTTP accessibility checker, SSRF policy, DI registration (`AddMetricsPipeline`) |
| `MetricsV2` | Minimal API endpoints, DTOs, ProblemDetails, correlation IDs, OpenAPI + Swagger UI |
| `MetricsV2.UnitTests` | CSV, RDF/SHACL, SSRF/accessibility (fake handlers), scoring, pipeline tests |
| `MetricsV2.IntegrationTests` | `WebApplicationFactory` end-to-end tests with fake DNS/HTTP (no network) |

Steps run in DI registration order. A failing step stops the pipeline; remaining steps are reported as `skipped`. The pipeline is host-agnostic, so it can later run in a worker or message consumer.

## Run

```powershell
dotnet build MetricsV2.slnx
dotnet run --project MetricsV2 --urls http://localhost:5080
```

Open http://localhost:5080/swagger, expand `POST /api/metrics/evaluate`, choose a CSV file and execute. Or:

```powershell
curl.exe -F "file=@samples/valid-datasets.csv" http://localhost:5080/api/metrics/evaluate
```

| Endpoint | Purpose |
|---|---|
| `POST /api/metrics/evaluate` | Upload CSV (`file` field), returns per-entity validation, accessibility and scores |
| `GET /api/metrics/rules` | Loaded rule set version and rules |
| `GET /api/metrics/health` | Service health and rule-set status |
| `GET /openapi/v1.json` | OpenAPI document |

Errors are returned as ProblemDetails: 400 (missing/empty/invalid CSV), 413 (too large), 415 (not .csv), 503 (rule set unavailable).

## Test

```powershell
dotnet test MetricsV2.slnx
```

## Demo CSV schema

`dataset_id` (required), `title`, `description`, `publisher`, `issued`, `modified`, `access_url`. Column names are configurable under `Csv:ColumnMapping`. Malformed rows (wrong field count, missing id) are rejected individually and reported in `rejectedRecords`; valid rows are still processed. See `samples/`.

## Scoring (demo model)

Per entity, three dimensions in [0,1]:

- **Completeness** - share of configured fields that are filled.
- **Validation** - share of SHACL rules passed.
- **Accessibility** - accessible = 1, inaccessible = 0, unknown = excluded (or `Scoring:UnknownAccessibilityScore`).

Entity score = weighted mean of available dimensions (weights renormalised; defaults 0.3/0.5/0.2). Overall score = mean of entity scores. Configure under `Scoring` in `appsettings.json`.

## Accessibility and security

HTTP HEAD with timeout, bounded concurrency and manual redirect handling. Every URL and redirect hop is checked: only http/https on ports 80/443, no credentials, no localhost/internal names, and all resolved IPs must be public (private, loopback, link-local, cloud metadata and other reserved ranges are blocked). Blocked or unverifiable URLs are reported as `unknown`, never as accessible. 405/501/403/429 are also `unknown`.

## Replacing the demo rules with BFS rules

1. Put the official SHACL files (`.ttl`, `.shacl`, `.nt`, `.rdf`) in `MetricsV2/rules` (or set `RdfRules:RulesDirectory`).
2. Adjust `RdfRules:Mapping` so CSV fields map to the predicates the shapes expect (and the target class).
3. Give each property shape an IRI; its local name becomes the rule id. Set `owl:versionInfo` for the rule-set version.
4. Vocabulary-only files (no shapes) are rejected explicitly; the service reports 503 rather than silently passing.

## Limitations

- Rules, schema and scoring are demonstrations, not official BFS metrics.
- Evaluation is synchronous per request; large files should move to a background queue.
- Accessibility results depend on remote servers; HEAD-unsupported servers yield `unknown`.
