using System.Net.Http.Headers;
using System.Text.Json;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using TreeResearcher.Domain.Services;

namespace TreeResearcher.Services.ExternalSources;

public class FindMyPastOptions
{
    public string ApiKey { get; set; } = string.Empty;
    public string BaseUrl { get; set; } = "https://api.findmypast.com";
}

/// <summary>
/// Searches FindMyPast for British and Irish genealogy records including parish registers,
/// census records, and vital records indexes.
/// Requires a paid API key from findmypast.co.uk.
/// </summary>
public class FindMyPastService(
    HttpClient httpClient,
    IOptions<FindMyPastOptions> options,
    ILogger<FindMyPastService> logger) : IExternalSourceService
{
    public string SourceName => "FindMyPast";

    public async Task<IReadOnlyList<ExternalRecord>> SearchAsync(
        string name, string? birthYear, string? birthPlace, CancellationToken ct = default)
    {
        if (string.IsNullOrEmpty(options.Value.ApiKey))
        {
            logger.LogInformation("FindMyPast API key not configured; skipping");
            return [];
        }

        var queryParams = $"name={Uri.EscapeDataString(name)}";
        if (birthYear is not null) queryParams += $"&birthYear={Uri.EscapeDataString(birthYear)}";
        if (birthPlace is not null) queryParams += $"&birthPlace={Uri.EscapeDataString(birthPlace)}";

        var url = $"{options.Value.BaseUrl}/search/records?{queryParams}";

        try
        {
            logger.LogInformation("Searching FindMyPast for: {Name}", name);

            var request = new HttpRequestMessage(HttpMethod.Get, url);
            request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", options.Value.ApiKey);
            request.Headers.Accept.Add(new MediaTypeWithQualityHeaderValue("application/json"));

            var response = await httpClient.SendAsync(request, ct);
            response.EnsureSuccessStatusCode();

            var json = await response.Content.ReadAsStringAsync(ct);
            return ParseResults(json);
        }
        catch (Exception ex)
        {
            logger.LogWarning(ex, "FindMyPast search failed for {Name}", name);
            return [];
        }
    }

    private static IReadOnlyList<ExternalRecord> ParseResults(string json)
    {
        using var doc = JsonDocument.Parse(json);

        JsonElement records;
        if (doc.RootElement.ValueKind == JsonValueKind.Array)
        {
            records = doc.RootElement;
        }
        else if (doc.RootElement.TryGetProperty("records", out var recordsProp))
        {
            records = recordsProp;
        }
        else
        {
            return [];
        }

        var results = new List<ExternalRecord>();
        foreach (var record in records.EnumerateArray())
        {
            var id = record.TryGetProperty("id", out var idProp) ? idProp.ToString() : null;
            var name = record.TryGetProperty("name", out var nameProp) ? nameProp.GetString() : null;
            var title = record.TryGetProperty("title", out var titleProp) ? titleProp.GetString() : null;
            var birthDate = record.TryGetProperty("birthDate", out var bdProp) ? bdProp.GetString() : null;
            var birthPlace = record.TryGetProperty("birthPlace", out var bpProp) ? bpProp.GetString() : null;
            var deathDate = record.TryGetProperty("deathDate", out var ddProp) ? ddProp.GetString() : null;
            var deathPlace = record.TryGetProperty("deathPlace", out var dpProp) ? dpProp.GetString() : null;
            var recordUrl = record.TryGetProperty("url", out var urlProp) ? urlProp.GetString() : null;
            var collection = record.TryGetProperty("collection", out var colProp) ? colProp.GetString() : null;

            if (id is null && name is null) continue;

            var entryId = id ?? Guid.NewGuid().ToString();

            results.Add(new ExternalRecord(
                ExternalId: entryId,
                Source: "FindMyPast",
                Title: title ?? $"{name ?? "Unknown"} — FindMyPast",
                Url: recordUrl,
                Name: name,
                BirthDate: birthDate,
                BirthPlace: birthPlace,
                DeathDate: deathDate,
                DeathPlace: deathPlace,
                Description: collection,
                SourceTrustLevel: 0.72
            ));
        }

        return results;
    }
}
