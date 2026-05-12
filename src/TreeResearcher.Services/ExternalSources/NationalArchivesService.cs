using System.Text.Json;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using TreeResearcher.Domain.Services;

namespace TreeResearcher.Services.ExternalSources;

public class NationalArchivesOptions
{
    public string ApiKey { get; set; } = string.Empty;
}

/// <summary>
/// Searches the U.S. National Archives catalog API.
/// Requires a free API key from catalog.archives.gov.
/// 10,000 queries/month on free tier.
/// </summary>
public class NationalArchivesService(
    HttpClient httpClient,
    IOptions<NationalArchivesOptions> options,
    ILogger<NationalArchivesService> logger) : IExternalSourceService
{
    private const string BaseUrl = "https://catalog.archives.gov/api/v2";
    public string SourceName => "NationalArchives";

    public async Task<IReadOnlyList<ExternalRecord>> SearchAsync(
        string name, string? birthYear, string? birthPlace, CancellationToken ct = default)
    {
        if (string.IsNullOrEmpty(options.Value.ApiKey))
        {
            logger.LogInformation("National Archives API key not configured; skipping");
            return [];
        }

        // api_key is the correct query parameter name for catalog.archives.gov v2
        var url = $"{BaseUrl}/records/search?q={Uri.EscapeDataString(name)}&rows=10&api_key={options.Value.ApiKey}";

        try
        {
            logger.LogInformation("Searching National Archives for: {Name}", name);
            var response = await httpClient.GetAsync(url, ct);
            response.EnsureSuccessStatusCode();

            var contentType = response.Content.Headers.ContentType?.MediaType ?? "";
            if (!contentType.Contains("json"))
            {
                logger.LogWarning("National Archives returned non-JSON response ({ContentType}) for {Name}; API key may be invalid", contentType, name);
                return [];
            }

            var json = await response.Content.ReadAsStringAsync(ct);
            return ParseResults(json);
        }
        catch (Exception ex)
        {
            logger.LogWarning(ex, "National Archives search failed for {Name}", name);
            return [];
        }
    }

    private static IReadOnlyList<ExternalRecord> ParseResults(string json)
    {
        using var doc = JsonDocument.Parse(json);
        if (!doc.RootElement.TryGetProperty("body", out var body)) return [];
        if (!body.TryGetProperty("hits", out var hits)) return [];
        if (!hits.TryGetProperty("hits", out var hitItems)) return [];

        var results = new List<ExternalRecord>();
        foreach (var hit in hitItems.EnumerateArray())
        {
            var source = hit.TryGetProperty("_source", out var s) ? s : (JsonElement?)null;
            if (source is null) continue;

            var naId = hit.TryGetProperty("_id", out var idProp) ? idProp.GetString() : null;
            var title = source.Value.TryGetProperty("title", out var titleProp) ? titleProp.GetString() : null;
            var url = naId is not null ? $"https://catalog.archives.gov/id/{naId}" : null;

            results.Add(new ExternalRecord(
                ExternalId: naId ?? string.Empty,
                Source: "NationalArchives",
                Title: title ?? "National Archives Record",
                Url: url,
                Name: title,
                BirthDate: null,
                BirthPlace: null,
                DeathDate: null,
                DeathPlace: null,
                Description: null,
                SourceTrustLevel: 0.75
            ));
        }

        return results;
    }
}
