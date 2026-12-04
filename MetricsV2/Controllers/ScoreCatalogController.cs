using Bfs.Iop.MetricsV2.Abstractions.Catalogs;
using Microsoft.AspNetCore.Mvc;

namespace MetricsV2.Controllers;

[ApiController]
[Route("api")]
public class ScoreCatalogController(ICatalogScorer scorer) : ControllerBase
{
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
}
