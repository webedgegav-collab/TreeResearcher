using System.Text.Json;
using Microsoft.Extensions.Logging;
using TreeResearcher.Domain.Services;

namespace TreeResearcher.Services.ExternalSources;

/// <summary>
/// Searches Irish Genealogy civil registration records (irishgenealogy.ie).
/// Covers births (1864+), marriages (1845+), and deaths (1871+) for the island of Ireland.
/// Free, no authentication required.
/// </summary>
public class IrishGenealogyService(HttpClient httpClient, ILogger<IrishGenealogyService> logger)
    : IExternalSourceService
{
    private const string BaseUrl = "https://www.irishgenealogy.ie";
    public string SourceName => "IrishGenealogy";

    public async Task<IReadOnlyList<ExternalRecord>> SearchAsync(
        string name, string? birthYear, string? birthPlace, CancellationToken ct = default)
    {
        var parts = name.Trim().Split(' ', 2);
        var forename = parts.Length > 1 ? parts[0] : string.Empty;
        var surname = parts.Length > 1 ? parts[1] : parts[0];

        var queryParams = $"g_s_n={Uri.EscapeDataString(surname)}&g_f_n={Uri.EscapeDataString(forename)}";
        if (birthYear is not null)
            queryParams += $"&g_year={Uri.EscapeDataString(birthYear)}";

        var url = $"{BaseUrl}/en/api/search?{queryParams}";

        try
        {
            logger.LogInformation("Searching Irish Genealogy for: {Name}", name);

            var request = new HttpRequestMessage(HttpMethod.Get, url);
            request.Headers.Accept.ParseAdd("application/json");

            var response = await httpClient.SendAsync(request, ct);
            response.EnsureSuccessStatusCode();

            var json = await response.Content.ReadAsStringAsync(ct);
            return ParseResults(json);
        }
        catch (Exception ex)
        {
            logger.LogWarning(ex, "Irish Genealogy search failed for {Name}", name);
            return [];
        }
    }

    private static IReadOnlyList<ExternalRecord> ParseResults(string json)
    {
        using var doc = JsonDocument.Parse(json);

        // Results may be at root array or under a "results" property
        JsonElement items;
        if (doc.RootElement.ValueKind == JsonValueKind.Array)
        {
            items = doc.RootElement;
        }
        else if (doc.RootElement.TryGetProperty("results", out var resultsProp))
        {
            items = resultsProp;
        }
        else
        {
            return [];
        }

        var results = new List<ExternalRecord>();
        foreach (var item in items.EnumerateArray())
        {
            var id = item.TryGetProperty("id", out var idProp) ? idProp.ToString() : null;
            var fullName = item.TryGetProperty("name", out var nameProp) ? nameProp.GetString() : null;
            var recordType = item.TryGetProperty("type", out var typeProp) ? typeProp.GetString() : null;
            var year = item.TryGetProperty("year", out var yearProp) ? yearProp.ToString() : null;
            var county = item.TryGetProperty("county", out var countyProp) ? countyProp.GetString() : null;
            var recordUrl = item.TryGetProperty("url", out var urlProp) ? urlProp.GetString() : null;

            if (id is null && fullName is null) continue;

            var entryId = id ?? Guid.NewGuid().ToString();
            var title = $"{fullName ?? "Unknown"} — Irish {recordType ?? "Civil"} Record {year}";
            var description = county is not null ? $"County: {county}" : null;

            // Determine if this is a birth, marriage, or death record
            var isBirth = recordType?.Contains("Birth", StringComparison.OrdinalIgnoreCase) ?? false;
            var isDeath = recordType?.Contains("Death", StringComparison.OrdinalIgnoreCase) ?? false;

            results.Add(new ExternalRecord(
                ExternalId: entryId,
                Source: "IrishGenealogy",
                Title: title,
                Url: recordUrl,
                Name: fullName,
                BirthDate: isBirth ? year : null,
                BirthPlace: isBirth ? county : null,
                DeathDate: isDeath ? year : null,
                DeathPlace: isDeath ? county : null,
                Description: description,
                SourceTrustLevel: 0.80
            ));
        }

        return results;
    }
}
