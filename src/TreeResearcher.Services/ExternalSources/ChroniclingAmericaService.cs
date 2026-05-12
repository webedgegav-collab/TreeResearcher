using System.Text.Json;
using Microsoft.Extensions.Logging;
using TreeResearcher.Domain.Services;

namespace TreeResearcher.Services.ExternalSources;

/// <summary>
/// Searches the Library of Congress Chronicling America newspaper archive.
/// Free, no authentication required. Public domain content.
/// API: https://www.loc.gov/apis/additional-apis/chronicling-america-api/
/// </summary>
public class ChroniclingAmericaService(HttpClient httpClient, ILogger<ChroniclingAmericaService> logger) : IExternalSourceService
{
    private const string BaseUrl = "https://chroniclingamerica.loc.gov";
    public string SourceName => "ChroniclingAmerica";

    public async Task<IReadOnlyList<ExternalRecord>> SearchAsync(
        string name, string? birthYear, string? deathPlace, CancellationToken ct = default)
    {
        // Search for name mentions in digitized newspapers
        var searchUrl = $"{BaseUrl}/search/pages/results/?proxtext={Uri.EscapeDataString(name)}&format=json&rows=10";

        // Narrow by date range if birth year known
        if (birthYear is not null && int.TryParse(birthYear, out var year))
        {
            searchUrl += $"&date1={year - 5}&date2={year + 80}&dateFilterType=range";
        }

        try
        {
            logger.LogInformation("Searching Chronicling America for: {Name}", name);
            var response = await httpClient.GetAsync(searchUrl, ct);
            response.EnsureSuccessStatusCode();

            var json = await response.Content.ReadAsStringAsync(ct);
            return ParseResults(json, name);
        }
        catch (Exception ex)
        {
            logger.LogWarning(ex, "Chronicling America search failed for {Name}", name);
            return [];
        }
    }

    private static IReadOnlyList<ExternalRecord> ParseResults(string json, string searchName)
    {
        using var doc = JsonDocument.Parse(json);
        if (!doc.RootElement.TryGetProperty("items", out var items))
            return [];

        var results = new List<ExternalRecord>();
        foreach (var item in items.EnumerateArray())
        {
            var id = item.TryGetProperty("id", out var idProp) ? idProp.GetString() : null;
            var title = item.TryGetProperty("title", out var titleProp) ? titleProp.GetString() : null;
            var date = item.TryGetProperty("date", out var dateProp) ? dateProp.GetString() : null;
            var url = item.TryGetProperty("url", out var urlProp) ? urlProp.GetString() : null;

            if (id is null) continue;

            results.Add(new ExternalRecord(
                ExternalId: id,
                Source: "ChroniclingAmerica",
                Title: title ?? "Newspaper Article",
                Url: url is not null ? $"https://chroniclingamerica.loc.gov{url}" : null,
                Name: searchName,
                BirthDate: null,
                BirthPlace: null,
                DeathDate: date,
                DeathPlace: null,
                Description: $"Newspaper mention dated {date}",
                SourceTrustLevel: 0.55
            ));
        }

        return results;
    }
}
