using System.Net.Http.Json;
using System.Text;
using System.Text.Json;

namespace TreeResearcher.Web.Services;

public record PersonDetailDto(
    Guid Id,
    string? FamilySearchId,
    string? WikiTreeId,
    string FullName,
    string? GivenName,
    string? Surname,
    string Gender,
    string? BirthDate,
    string? BirthPlace,
    string? DeathDate,
    string? DeathPlace,
    double OverallConfidenceScore,
    List<FactDto> Facts,
    DateTime CreatedAt,
    DateTime UpdatedAt);

public record FactDto(
    Guid Id,
    string FactType,
    string? Date,
    string? Place,
    string? Value,
    double ConfidenceScore,
    string? ConfidenceExplanation,
    List<ProvenanceDto> Sources);

public record ProvenanceDto(
    Guid Id,
    string SourceTitle,
    string SourceType,
    string? Url,
    double TrustLevel,
    double ConfidenceScore,
    string? Notes);

public record SuggestionDto(
    Guid Id,
    string SuggestedName,
    string RelationshipType,
    double ConfidenceScore,
    string ExternalSource,
    string ExternalId,
    string? BirthDate,
    string? BirthPlace,
    string? Evidence,
    bool IsReviewed,
    bool? IsAccepted,
    string? WikiTreeId = null);

public record RelationshipDto(
    Guid Id,
    string RelationshipType,
    double ConfidenceScore,
    Guid RelatedPersonId,
    string RelatedPersonName,
    string? FamilySearchId,
    string? BirthDate,
    string? DeathDate);

public record SearchJobDto(
    Guid JobId,
    string Status,
    int ProgressPercent,
    string? ProgressMessage,
    Guid? ResultPersonId,
    string? ErrorMessage,
    DateTime CreatedAt,
    DateTime? CompletedAt);

public class TreeResearcherApiClient(HttpClient http, ILogger<TreeResearcherApiClient> logger)
{
    private static readonly JsonSerializerOptions JsonOpts = new() { PropertyNameCaseInsensitive = true };

    public async Task<(string? Url, string? CodeVerifier)> GetAuthorizationUrlAsync(string redirectUri, string state)
    {
        var response = await http.GetAsync($"/api/auth/familysearch/authorize?redirectUri={Uri.EscapeDataString(redirectUri)}&state={state}");
        if (!response.IsSuccessStatusCode) return (null, null);
        var result = await response.Content.ReadFromJsonAsync<Dictionary<string, string>>(JsonOpts);
        var url = result?.TryGetValue("authorizationUrl", out var u) == true ? u : null;
        var verifier = result?.TryGetValue("codeVerifier", out var v) == true ? v : null;
        return (url, verifier);
    }

    public async Task<string?> ExchangeTokenAsync(string code, string redirectUri, string codeVerifier)
    {
        var body = JsonSerializer.Serialize(new { Code = code, RedirectUri = redirectUri, CodeVerifier = codeVerifier });
        var response = await http.PostAsync("/api/auth/familysearch/token",
            new StringContent(body, Encoding.UTF8, "application/json"));
        if (!response.IsSuccessStatusCode)
        {
            logger.LogWarning("Token exchange failed: {StatusCode}", response.StatusCode);
            return null;
        }
        var result = await response.Content.ReadFromJsonAsync<Dictionary<string, string>>(JsonOpts);
        return result?.TryGetValue("accessToken", out var token) == true ? token : null;
    }

    public async Task<SearchJobDto?> StartSearchAsync(string familySearchPersonId, string accessToken)
    {
        var body = JsonSerializer.Serialize(new
        {
            FamilySearchPersonId = familySearchPersonId,
            AccessToken = accessToken,
            MaxGenerations = 3,
            SearchExternalSources = true
        });
        var response = await http.PostAsync("/api/search/person",
            new StringContent(body, Encoding.UTF8, "application/json"));
        if (!response.IsSuccessStatusCode) return null;
        return await response.Content.ReadFromJsonAsync<SearchJobDto>(JsonOpts);
    }

    public async Task<SearchJobDto?> GetJobStatusAsync(Guid jobId)
    {
        try
        {
            return await http.GetFromJsonAsync<SearchJobDto>($"/api/search/jobs/{jobId}", JsonOpts);
        }
        catch (Exception ex)
        {
            logger.LogWarning(ex, "Failed to get job status for {JobId}", jobId);
            return null;
        }
    }

    public async Task<PersonDetailDto?> GetPersonAsync(Guid personId)
    {
        try
        {
            return await http.GetFromJsonAsync<PersonDetailDto>($"/api/person/{personId}", JsonOpts);
        }
        catch (Exception ex)
        {
            logger.LogWarning(ex, "Failed to get person {PersonId}", personId);
            return null;
        }
    }

    public async Task<List<SuggestionDto>> GetSuggestionsAsync(Guid personId)
    {
        try
        {
            return await http.GetFromJsonAsync<List<SuggestionDto>>($"/api/person/{personId}/suggestions", JsonOpts) ?? [];
        }
        catch (Exception ex)
        {
            logger.LogWarning(ex, "Failed to get suggestions for {PersonId}", personId);
            return [];
        }
    }

    public async Task<List<RelationshipDto>> GetRelationshipsAsync(Guid personId)
    {
        try
        {
            return await http.GetFromJsonAsync<List<RelationshipDto>>($"/api/person/{personId}/relationships", JsonOpts) ?? [];
        }
        catch (Exception ex)
        {
            logger.LogWarning(ex, "Failed to get relationships for {PersonId}", personId);
            return [];
        }
    }

    public async Task<SearchJobDto?> StartWikiTreeSearchAsync(string wikiTreeId, string? familySearchAccessToken = null)
    {
        var body = JsonSerializer.Serialize(new { WikiTreeId = wikiTreeId, FamilySearchAccessToken = familySearchAccessToken });
        var response = await http.PostAsync("/api/search/wikitree",
            new StringContent(body, Encoding.UTF8, "application/json"));
        if (!response.IsSuccessStatusCode)
        {
            logger.LogWarning("WikiTree search failed: {StatusCode}", response.StatusCode);
            return null;
        }
        return await response.Content.ReadFromJsonAsync<SearchJobDto>(JsonOpts);
    }

    public string GetExportUrl(Guid personId, string format) => $"/api/export/{personId}?format={format}";
}
