using Microsoft.AspNetCore.Mvc;
using TreeResearcher.Domain.Interfaces;
using TreeResearcher.Domain.Services;

namespace TreeResearcher.Api.Controllers;

[ApiController]
[Route("api/[controller]")]
[Produces("application/json")]
public class SearchController(
    ISearchOrchestrationService orchestration,
    ISearchJobRepository jobRepository,
    ILogger<SearchController> logger) : ControllerBase
{
    /// <summary>Start a research job for a FamilySearch person ID.</summary>
    [HttpPost("person")]
    [ProducesResponseType(typeof(SearchJobStatusResponse), StatusCodes.Status202Accepted)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    public async Task<IActionResult> StartSearch(
        [FromBody] SearchPersonRequest request,
        CancellationToken ct)
    {
        if (string.IsNullOrWhiteSpace(request.FamilySearchPersonId))
            return BadRequest(new { Error = "FamilySearchPersonId is required" });

        if (string.IsNullOrWhiteSpace(request.AccessToken))
            return BadRequest(new { Error = "AccessToken is required. Complete FamilySearch OAuth2 first." });

        logger.LogInformation("Starting search for {PersonId}", request.FamilySearchPersonId);
        var jobId = await orchestration.StartSearchAsync(request.FamilySearchPersonId, request.AccessToken, ct);

        return Accepted(new SearchJobStatusResponse(jobId, "Pending", 0, "Job queued", null, null, DateTime.UtcNow, null));
    }

    /// <summary>Get status of a search job.</summary>
    [HttpGet("jobs/{jobId:guid}")]
    [ProducesResponseType(typeof(SearchJobStatusResponse), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<IActionResult> GetJobStatus(Guid jobId, CancellationToken ct)
    {
        var job = await jobRepository.GetByIdAsync(jobId, ct);
        if (job is null) return NotFound();

        return Ok(new SearchJobStatusResponse(
            job.Id,
            job.Status.ToString(),
            job.ProgressPercent,
            job.ProgressMessage,
            job.ResultPersonId,
            job.ErrorMessage,
            job.CreatedAt,
            job.CompletedAt));
    }

    /// <summary>Start a research job using a WikiTree person ID (no auth required).</summary>
    [HttpPost("wikitree")]
    [ProducesResponseType(typeof(SearchJobStatusResponse), StatusCodes.Status202Accepted)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    public async Task<IActionResult> StartWikiTreeSearch(
        [FromBody] WikiTreeSearchRequest request,
        CancellationToken ct)
    {
        if (!IsValidWikiTreeId(request.WikiTreeId))
            return BadRequest(new { Error = "WikiTree ID must be in format Surname-Number (e.g. Dixon-123)" });

        var normalisedId = NormaliseWikiTreeId(request.WikiTreeId);
        logger.LogInformation("Starting WikiTree search for {WikiTreeId}", normalisedId);
        var jobId = await orchestration.StartWikiTreeSearchAsync(normalisedId, request.FamilySearchAccessToken, ct);

        return Accepted(new SearchJobStatusResponse(jobId, "Pending", 0, "Job queued", null, null, DateTime.UtcNow, null));
    }

    private static bool IsValidWikiTreeId(string? id) =>
        !string.IsNullOrWhiteSpace(id) &&
        System.Text.RegularExpressions.Regex.IsMatch(id, @"^[A-Za-z_]+-\d+$");

    private static string NormaliseWikiTreeId(string id) =>
        id.Length > 0 ? char.ToUpperInvariant(id[0]) + id[1..] : id;

    /// <summary>List recent search jobs.</summary>
    [HttpGet("jobs")]
    [ProducesResponseType(typeof(IReadOnlyList<SearchJobStatusResponse>), StatusCodes.Status200OK)]
    public async Task<IActionResult> GetRecentJobs(CancellationToken ct)
    {
        var jobs = await jobRepository.GetRecentJobsAsync(20, ct);
        var responses = jobs.Select(j => new SearchJobStatusResponse(
            j.Id, j.Status.ToString(), j.ProgressPercent, j.ProgressMessage,
            j.ResultPersonId, j.ErrorMessage, j.CreatedAt, j.CompletedAt)).ToList();
        return Ok(responses);
    }
}

public record SearchPersonRequest(
    string FamilySearchPersonId,
    string AccessToken,
    int? MaxGenerations = 3,
    bool SearchExternalSources = true);

public record WikiTreeSearchRequest(string WikiTreeId, string? FamilySearchAccessToken = null);

public record SearchJobStatusResponse(
    Guid JobId,
    string Status,
    int ProgressPercent,
    string? ProgressMessage,
    Guid? ResultPersonId,
    string? ErrorMessage,
    DateTime CreatedAt,
    DateTime? CompletedAt);
