using Bfs.Iop.MetricsV2.Abstractions.Catalogs;
using Microsoft.AspNetCore.Mvc;
using VDS.RDF.Parsing;

namespace MetricsV2.Controllers;

[ApiController]
[Route("api")]
public class ScoreCatalogController(ICatalogScorer scorer) : ControllerBase
{
    private const long MaxFileSize = 50 * 1024 * 1024;

    [HttpGet("score-catalog/{catalogId:guid}", Name = "score-catalog")]
    [ProducesResponseType<CatalogScoreReport>(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    public async Task<IActionResult> ScoreCatalog(Guid catalogId, CancellationToken cancellationToken)
    {
        if (catalogId == Guid.Empty)
        {
            return Problem(detail: "Catalog id must not be empty.", statusCode: StatusCodes.Status400BadRequest);
        }

        var report = await scorer.ScoreAsync(catalogId, cancellationToken);
        return Ok(report);
    }

    [HttpPost("score-catalog", Name = "score-catalog-upload")]
    [Consumes("multipart/form-data")]
    [RequestSizeLimit(MaxFileSize)]
    [ProducesResponseType<CatalogScoreReport>(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    public async Task<IActionResult> ScoreCatalogFile(IFormFile file, CancellationToken cancellationToken)
    {
        if (file is null || file.Length == 0)
        {
            return Problem(detail: "No file uploaded or file is empty.", statusCode: StatusCodes.Status400BadRequest);
        }

        if (!string.Equals(Path.GetExtension(file.FileName), ".rdf", StringComparison.OrdinalIgnoreCase))
        {
            return Problem(detail: "Only .rdf files are accepted.", statusCode: StatusCodes.Status400BadRequest);
        }

        try
        {
            await using var stream = file.OpenReadStream();
            var report = await scorer.ScoreAsync(stream, cancellationToken);
            return Ok(report);
        }
        catch (RdfParseException ex)
        {
            return Problem(detail: $"Invalid RDF/XML: {ex.Message}", statusCode: StatusCodes.Status400BadRequest);
        }
    }
}
