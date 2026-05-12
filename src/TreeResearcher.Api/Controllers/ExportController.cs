using Microsoft.AspNetCore.Mvc;
using TreeResearcher.Domain.Services;

namespace TreeResearcher.Api.Controllers;

[ApiController]
[Route("api/[controller]")]
public class ExportController(IExportService exportService, ILogger<ExportController> logger) : ControllerBase
{
    /// <summary>Export person data in specified format.</summary>
    [HttpGet("{personId:guid}")]
    [ProducesResponseType(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    public async Task<IActionResult> Export(
        Guid personId,
        [FromQuery] string format = "gedcom",
        CancellationToken ct = default)
    {
        try
        {
            logger.LogInformation("Exporting person {PersonId} as {Format}", personId, format);
            var (bytes, contentType, fileName) = format.ToLower() switch
            {
                "gedcom" => (await exportService.ExportGedcomAsync(personId, ct), "text/plain", $"{personId}.ged"),
                "csv" => (await exportService.ExportCsvAsync(personId, ct), "text/csv", $"{personId}.csv"),
                "pdf" => (await exportService.ExportPdfAsync(personId, ct), "application/pdf", $"{personId}.pdf"),
                _ => throw new ArgumentException($"Unknown format: {format}")
            };

            return File(bytes, contentType, fileName);
        }
        catch (KeyNotFoundException)
        {
            return NotFound(new { Error = $"Person {personId} not found" });
        }
        catch (ArgumentException ex)
        {
            return BadRequest(new { Error = ex.Message });
        }
    }
}
