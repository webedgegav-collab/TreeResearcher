namespace TreeResearcher.Domain.Services;

public interface ISearchOrchestrationService
{
    Task<Guid> StartSearchAsync(string familySearchPersonId, string accessToken, CancellationToken ct = default);
    Task<Guid> StartWikiTreeSearchAsync(string wikiTreeId, string? familySearchAccessToken = null, CancellationToken ct = default);
    Task ExecuteSearchAsync(Guid jobId, CancellationToken ct = default);
}
