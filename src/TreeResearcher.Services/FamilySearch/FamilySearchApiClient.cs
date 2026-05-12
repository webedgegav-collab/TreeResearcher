using System.Net.Http.Headers;
using System.Text.Json;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using TreeResearcher.Domain.Models;
using TreeResearcher.Domain.Services;
using TreeResearcher.Services.FamilySearch.Models;

namespace TreeResearcher.Services.FamilySearch;

public class FamilySearchApiClient(
    HttpClient httpClient,
    IOptions<FamilySearchOptions> options,
    FamilySearchOAuthService oauthService,
    ILogger<FamilySearchApiClient> logger) : IFamilySearchService
{
    private static readonly JsonSerializerOptions JsonOpts = new() { PropertyNameCaseInsensitive = true };
    private readonly FamilySearchOptions _opts = options.Value;

    public (string AuthorizationUrl, string CodeVerifier) GetAuthorizationUrl(string state, string redirectUri)
        => oauthService.GetAuthorizationUrl(state, redirectUri);

    public Task<string> ExchangeCodeForTokenAsync(string code, string redirectUri, string codeVerifier, CancellationToken ct = default)
        => oauthService.ExchangeCodeForTokenAsync(code, redirectUri, codeVerifier, ct);

    public async Task<FamilySearchPersonData> GetPersonAsync(string personId, string accessToken, CancellationToken ct = default)
    {
        logger.LogInformation("Fetching FamilySearch person {PersonId}", personId);
        var response = await GetAsync<FsPersonsResponse>($"/platform/tree/persons/{personId}", accessToken, ct);
        var person = response.Persons.FirstOrDefault()
            ?? throw new KeyNotFoundException($"Person {personId} not found in FamilySearch response");

        return MapPerson(person);
    }

    public async Task<IReadOnlyList<FamilySearchRelationship>> GetRelationshipsAsync(string personId, string accessToken, CancellationToken ct = default)
    {
        logger.LogInformation("Fetching relationships for {PersonId}", personId);
        var results = new List<FamilySearchRelationship>();

        // Spouse (couple) relationships
        try
        {
            var r = await GetAsync<FsRelationshipsResponse>($"/platform/tree/persons/{personId}/spouses", accessToken, ct);
            results.AddRange(r.Relationships.Select(x => new FamilySearchRelationship(x.Id, x.Type, x.Person1?.ResourceId ?? string.Empty, x.Person2?.ResourceId ?? string.Empty)));
        }
        catch (HttpRequestException ex) when (ex.StatusCode == System.Net.HttpStatusCode.NotFound)
        {
            logger.LogDebug("No spouse relationships for {PersonId}", personId);
        }

        // Child relationships — same childAndParentsRelationships format as /parents
        try
        {
            var r = await GetAsync<FsChildAndParentsResponse>($"/platform/tree/persons/{personId}/children", accessToken, ct);
            foreach (var rel in r.ChildAndParentsRelationships)
            {
                if (rel.Child?.ResourceId is not { } childId) continue;
                // Always set personId as Person1 (parent) so isSubjectPerson1=true → RelationshipType.Child
                results.Add(new FamilySearchRelationship(rel.Id, "http://gedcomx.org/ParentChild", personId, childId));
            }
        }
        catch (HttpRequestException ex) when (ex.StatusCode == System.Net.HttpStatusCode.NotFound)
        {
            logger.LogDebug("No child relationships for {PersonId}", personId);
        }

        // Parent relationships — different response shape
        try
        {
            var r = await GetAsync<FsChildAndParentsResponse>($"/platform/tree/persons/{personId}/parents", accessToken, ct);
            foreach (var rel in r.ChildAndParentsRelationships)
            {
                if (rel.Parent1?.ResourceId is { } p1)
                    results.Add(new FamilySearchRelationship(rel.Id, "http://gedcomx.org/ParentChild", p1, rel.Child?.ResourceId ?? personId));
                if (rel.Parent2?.ResourceId is { } p2)
                    results.Add(new FamilySearchRelationship(rel.Id + "_2", "http://gedcomx.org/ParentChild", p2, rel.Child?.ResourceId ?? personId));
            }
        }
        catch (HttpRequestException ex) when (ex.StatusCode == System.Net.HttpStatusCode.NotFound)
        {
            logger.LogDebug("No parent relationships for {PersonId}", personId);
        }

        return results;
    }

    public async Task<IReadOnlyList<FamilySearchSource>> GetSourcesAsync(string personId, string accessToken, CancellationToken ct = default)
    {
        logger.LogInformation("Fetching sources for {PersonId}", personId);
        try
        {
            var response = await GetAsync<FsSourcesResponse>($"/platform/tree/persons/{personId}/sources", accessToken, ct);
            return response.SourceDescriptions.Select(s => new FamilySearchSource(
                s.Id,
                s.Titles?.FirstOrDefault()?.Value ?? "Untitled Source",
                s.About,
                s.Citations?.FirstOrDefault()?.Value
            )).ToList();
        }
        catch (HttpRequestException ex) when (ex.StatusCode == System.Net.HttpStatusCode.NotFound)
        {
            logger.LogDebug("No sources for {PersonId}", personId);
            return [];
        }
    }

    public async Task<FamilySearchPersonData?> GetAncestorAsync(string personId, string accessToken, int generations, CancellationToken ct = default)
    {
        logger.LogInformation("Fetching ancestry for {PersonId} ({Generations} generations)", personId, generations);
        try
        {
            var response = await GetAsync<FsPersonsResponse>(
                $"/platform/tree/ancestry?person={personId}&generations={generations}", accessToken, ct);
            return response.Persons.FirstOrDefault() is { } p ? MapPerson(p) : null;
        }
        catch (HttpRequestException ex)
        {
            logger.LogWarning(ex, "Failed to fetch ancestry for {PersonId}", personId);
            return null;
        }
    }

    public async Task<IReadOnlyList<FamilySearchPersonData>> SearchPersonsAsync(
        string? givenName, string? surname, string? birthYear, string? birthPlace,
        string accessToken, CancellationToken ct = default)
    {
        if (string.IsNullOrWhiteSpace(givenName) && string.IsNullOrWhiteSpace(surname)) return [];

        // The beta API uses individual q.field parameters instead of the deprecated combined q= parameter
        var qs = new List<string> { "count=5" };
        if (!string.IsNullOrWhiteSpace(givenName))  qs.Add($"q.givenName={Uri.EscapeDataString(givenName)}");
        if (!string.IsNullOrWhiteSpace(surname))    qs.Add($"q.surname={Uri.EscapeDataString(surname)}");
        if (!string.IsNullOrWhiteSpace(birthYear))  qs.Add($"q.birthLikeDate={Uri.EscapeDataString(birthYear)}");

        try
        {
            var url = $"{_opts.BaseUrl}/platform/tree/search?{string.Join("&", qs)}";
            var request = new HttpRequestMessage(HttpMethod.Get, url);
            request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", accessToken);
            request.Headers.Accept.Add(new MediaTypeWithQualityHeaderValue("application/json"));

            var httpResponse = await httpClient.SendAsync(request, ct);
            if (!httpResponse.IsSuccessStatusCode)
            {
                var body = await httpResponse.Content.ReadAsStringAsync(ct);
                logger.LogWarning("FamilySearch search returned {StatusCode} for {GivenName} {Surname}: {Body}",
                    (int)httpResponse.StatusCode, givenName, surname, body);
                return [];
            }

            var json = await httpResponse.Content.ReadAsStringAsync(ct);
            logger.LogInformation("FamilySearch search raw response: {Json}", json.Length > 2000 ? json[..2000] : json);
            var searchResponse = JsonSerializer.Deserialize<FsSearchResponse>(json, JsonOpts);
            if (searchResponse is null) return [];

            return searchResponse.Entries
                .Where(e => e.Content?.Gedcomx?.Persons.Count > 0)
                .Select(e => MapPerson(e.Content!.Gedcomx!.Persons[0]))
                .ToList();
        }
        catch (Exception ex)
        {
            logger.LogWarning(ex, "FamilySearch person search failed for {GivenName} {Surname}", givenName, surname);
            return [];
        }
    }

    private async Task<T> GetAsync<T>(string path, string accessToken, CancellationToken ct)
    {
        var request = new HttpRequestMessage(HttpMethod.Get, $"{_opts.BaseUrl}{path}");
        request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", accessToken);
        request.Headers.Accept.Add(new MediaTypeWithQualityHeaderValue("application/x-gedcomx-v1+json"));

        var response = await httpClient.SendAsync(request, ct);

        if (response.StatusCode == System.Net.HttpStatusCode.NoContent)
            return Activator.CreateInstance<T>();

        if (response.StatusCode == System.Net.HttpStatusCode.Unauthorized)
        {
            var errorBody = await response.Content.ReadAsStringAsync(ct);
            logger.LogWarning("FamilySearch 401 for {Path}: {Body}", path, errorBody);
            throw new UnauthorizedAccessException(
                "Your FamilySearch session has expired. Please go back and reconnect FamilySearch.");
        }

        if (!response.IsSuccessStatusCode)
        {
            var errorBody = await response.Content.ReadAsStringAsync(ct);
            logger.LogError("FamilySearch {StatusCode} for {Path}: {Body}",
                (int)response.StatusCode, path, errorBody);
            response.EnsureSuccessStatusCode();
        }
        var json = await response.Content.ReadAsStringAsync(ct);
        return JsonSerializer.Deserialize<T>(json, JsonOpts)
            ?? throw new InvalidOperationException($"Failed to deserialize {typeof(T).Name}");
    }

    private static FamilySearchPersonData MapPerson(FsPerson p)
    {
        var preferredName = p.Names.FirstOrDefault(n => n.Preferred) ?? p.Names.FirstOrDefault();
        var nameForm = preferredName?.NameForms.FirstOrDefault();
        var fullName = nameForm?.FullText ?? string.Empty;
        var givenName = nameForm?.Parts.FirstOrDefault(pt => pt.Type.EndsWith("Given"))?.Value;
        var surname = nameForm?.Parts.FirstOrDefault(pt => pt.Type.EndsWith("Surname"))?.Value;

        var gender = p.Gender?.Type switch
        {
            var t when t?.EndsWith("Male") == true => GenderType.Male,
            var t when t?.EndsWith("Female") == true => GenderType.Female,
            _ => GenderType.Unknown
        };

        var facts = p.Facts.Select(f => new FamilySearchFact(
            f.Type,
            f.Date?.Original,
            f.Date?.Formal,
            f.Place?.Original,
            f.Value
        )).ToList();

        var birthFact = p.Facts.FirstOrDefault(f => f.Type.EndsWith("Birth"));
        var deathFact = p.Facts.FirstOrDefault(f => f.Type.EndsWith("Death"));

        return new FamilySearchPersonData(
            p.Id,
            fullName,
            givenName,
            surname,
            gender,
            birthFact?.Date?.Original,
            birthFact?.Place?.Original,
            deathFact?.Date?.Original,
            deathFact?.Place?.Original,
            facts,
            [],
            []
        );
    }
}
