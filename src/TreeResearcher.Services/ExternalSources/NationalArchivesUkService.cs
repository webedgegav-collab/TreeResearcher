using System.Text.Json;
using Microsoft.Extensions.Logging;
using TreeResearcher.Domain.Services;

namespace TreeResearcher.Services.ExternalSources;

/// <summary>
/// Searches the UK National Archives Discovery catalogue.
/// Free, no authentication required.
/// https://discovery.nationalarchives.gov.uk/API/
/// </summary>
public class NationalArchivesUkService(HttpClient httpClient, ILogger<NationalArchivesUkService> logger)
    : IExternalSourceService
{
    private const string BaseUrl = "https://discovery.nationalarchives.gov.uk/API/search/records";
    public string SourceName => "NationalArchivesUk";

    public async Task<IReadOnlyList<ExternalRecord>> SearchAsync(
        string name, string? birthYear, string? birthPlace, CancellationToken ct = default)
    {
        var url = $"{BaseUrl}?sps.searchQuery={Uri.EscapeDataString(name)}&sps.resultsPageSize=10";

        try
        {
            logger.LogInformation("Searching National Archives UK for: {Name}", name);
            var response = await httpClient.GetAsync(url, ct);
            response.EnsureSuccessStatusCode();

            var json = await response.Content.ReadAsStringAsync(ct);
            return ParseResults(json);
        }
        catch (Exception ex)
        {
            logger.LogWarning(ex, "National Archives UK search failed for {Name}", name);
            return [];
        }
    }

    private static IReadOnlyList<ExternalRecord> ParseResults(string json)
    {
        using var doc = JsonDocument.Parse(json);
        if (!doc.RootElement.TryGetProperty("hits", out var hits)) return [];
        if (!hits.TryGetProperty("hits", out var hitItems)) return [];

        var results = new List<ExternalRecord>();
        foreach (var hit in hitItems.EnumerateArray())
        {
            if (!hit.TryGetProperty("_source", out var source)) continue;

            var reference = source.TryGetProperty("reference", out var refProp) ? refProp.GetString() : null;
            var title = source.TryGetProperty("title", out var titleProp) ? titleProp.GetString() : null;
            var description = source.TryGetProperty("description", out var descProp) ? descProp.GetString() : null;
            var startDate = source.TryGetProperty("numStartDate", out var startProp) ? startProp.ToString() : null;
            var endDate = source.TryGetProperty("numEndDate", out var endProp) ? endProp.ToString() : null;

            var id = reference ?? Guid.NewGuid().ToString();
            var url = reference is not null
                ? $"https://discovery.nationalarchives.gov.uk/details/r/{Uri.EscapeDataString(reference)}"
                : null;

            results.Add(new ExternalRecord(
                ExternalId: id,
                Source: "NationalArchivesUk",
                Title: title ?? "UK National Archives Record",
                Url: url,
                Name: null,
                BirthDate: startDate,
                BirthPlace: null,
                DeathDate: endDate,
                DeathPlace: null,
                Description: description,
                SourceTrustLevel: 0.78
            ));
        }

        return results;
    }
}
