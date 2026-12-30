using Bfs.Iop.MetricsV2.Abstractions.DataServices;
using Microsoft.AspNetCore.Mvc;
using VDS.RDF.Parsing;

namespace MetricsV2.Controllers;

[ApiController]
[Route("api")]
public class ScoreDataServiceController(IDataServiceScorer scorer) : ControllerBase
{
    private const long MaxFileSize = 50 * 1024 * 1024;

    [HttpPost("score-data-service", Name = "score-data-service")]
    [Consumes("multipart/form-data")]
    [RequestSizeLimit(MaxFileSize)]
    [ProducesResponseType<DataServiceScoreReport>(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    public async Task<IActionResult> ScoreDataService(IFormFile file, CancellationToken cancellationToken)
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
