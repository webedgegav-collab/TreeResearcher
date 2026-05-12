using System.Net.Http.Headers;
using System.Text.Json;
using System.Web;
using Microsoft.Extensions.Logging;
using TreeResearcher.Domain.Services;

namespace TreeResearcher.Services.ExternalSources;

/// <summary>
/// Queries Wikidata for genealogy data on notable persons.
/// Two-step approach: wbsearchentities (fuzzy) → SPARQL VALUES (details).
/// Free, no authentication required. CC0 licensed data.
/// </summary>
public class WikidataService(HttpClient httpClient, ILogger<WikidataService> logger) : IExternalSourceService
{
    private const string SparqlEndpoint = "https://query.wikidata.org/sparql";
    private const string ApiEndpoint = "https://www.wikidata.org/w/api.php";
    public string SourceName => "Wikidata";

    public async Task<IReadOnlyList<ExternalRecord>> SearchAsync(
        string name, string? birthYear, string? birthPlace, CancellationToken ct = default)
    {
        // Step 1 — fuzzy entity search: find candidate QIDs by name + aliases
        var qids = await SearchEntitiesAsync(name, ct);

        // Also try a simplified form (strip titles/numerals) in case FamilySearch stored a decorated name
        var simplified = SimplifyName(name);
        if (simplified != name && simplified.Length > 3)
        {
            var extra = await SearchEntitiesAsync(simplified, ct);
            qids = qids.Union(extra).Distinct().Take(20).ToList();
        }

        if (qids.Count == 0)
        {
            logger.LogInformation("Wikidata entity search returned no candidates for {Name}", name);
            return [];
        }

        logger.LogInformation("Wikidata found {Count} candidates for {Name}: {Qids}",
            qids.Count, name, string.Join(", ", qids.Take(5)));

        // Step 2 — SPARQL for birth/death dates + WikiTree ID on those specific QIDs
        return await FetchPersonDetailsAsync(qids, ct);
    }

    // ── step 1: entity search ─────────────────────────────────────────────────

    private async Task<List<string>> SearchEntitiesAsync(string name, CancellationToken ct)
    {
        var url = $"{ApiEndpoint}?action=wbsearchentities" +
                  $"&search={Uri.EscapeDataString(name)}" +
                  $"&language=en&type=item&limit=20&format=json&props=";

        try
        {
            var request = new HttpRequestMessage(HttpMethod.Get, url);
            request.Headers.Accept.Add(new MediaTypeWithQualityHeaderValue("application/json"));
            request.Headers.UserAgent.ParseAdd("TreeResearcher/1.0 (genealogy research; contact@example.com)");

            var response = await httpClient.SendAsync(request, ct);
            if (!response.IsSuccessStatusCode) return [];

            var json = await response.Content.ReadAsStringAsync(ct);
            using var doc = JsonDocument.Parse(json);

            return doc.RootElement
                .GetProperty("search")
                .EnumerateArray()
                .Select(e => e.TryGetProperty("id", out var id) ? id.GetString() : null)
                .Where(id => id is not null && id.StartsWith("Q"))
                .Take(20)
                .ToList()!;
        }
        catch (Exception ex)
        {
            logger.LogWarning(ex, "Wikidata wbsearchentities failed for {Name}", name);
            return [];
        }
    }

    // ── step 2: SPARQL for person details ────────────────────────────────────

    private async Task<IReadOnlyList<ExternalRecord>> FetchPersonDetailsAsync(
        IReadOnlyList<string> qids, CancellationToken ct)
    {
        var values = string.Join(" ", qids.Select(q => $"wd:{q}"));

        var sparql = $$"""
            SELECT DISTINCT ?person ?personLabel ?birthDate ?deathDate ?birthPlaceLabel ?description ?wikiTreeId WHERE {
              VALUES ?person { {{values}} }
              ?person wdt:P31 wd:Q5 .
              OPTIONAL { ?person wdt:P569 ?birthDate. }
              OPTIONAL { ?person wdt:P570 ?deathDate. }
              OPTIONAL { ?person wdt:P19 ?birthPlace. }
              OPTIONAL { ?person schema:description ?description. FILTER(LANG(?description) = "en") }
              OPTIONAL { ?person wdt:P2949 ?wikiTreeId. }
              SERVICE wikibase:label { bd:serviceParam wikibase:language "[AUTO_LANGUAGE],en". }
            }
            LIMIT 20
            """;

        var url = $"{SparqlEndpoint}?query={HttpUtility.UrlEncode(sparql)}&format=json";

        try
        {
            var request = new HttpRequestMessage(HttpMethod.Get, url);
            request.Headers.Accept.Add(new MediaTypeWithQualityHeaderValue("application/sparql-results+json"));
            request.Headers.UserAgent.ParseAdd("TreeResearcher/1.0 (genealogy research; contact@example.com)");

            var response = await httpClient.SendAsync(request, ct);
            response.EnsureSuccessStatusCode();

            var json = await response.Content.ReadAsStringAsync(ct);
            var results = ParseResults(json);
            logger.LogInformation("Wikidata SPARQL returned {Count} person records from {QidCount} candidates",
                results.Count, qids.Count);
            return results;
        }
        catch (Exception ex)
        {
            logger.LogWarning(ex, "Wikidata SPARQL details query failed for {Count} candidates", qids.Count);
            return [];
        }
    }

    // ── result parsing ────────────────────────────────────────────────────────

    private static IReadOnlyList<ExternalRecord> ParseResults(string json)
    {
        using var doc = JsonDocument.Parse(json);
        var bindings = doc.RootElement
            .GetProperty("results")
            .GetProperty("bindings")
            .EnumerateArray();

        // A single QID can produce multiple SPARQL rows when it has several birth date
        // statements (different precisions) or multiple English descriptions. Deduplicate
        // by QID, keeping whichever row has the most data (non-null fields preferred).
        var byId = new Dictionary<string, ExternalRecord>();
        foreach (var binding in bindings)
        {
            var personUri = binding.TryGetProperty("person", out var p) ? p.GetProperty("value").GetString() : null;
            var label = binding.TryGetProperty("personLabel", out var l) ? l.GetProperty("value").GetString() : null;
            var birthDate = binding.TryGetProperty("birthDate", out var bd) ? bd.GetProperty("value").GetString() : null;
            var deathDate = binding.TryGetProperty("deathDate", out var dd) ? dd.GetProperty("value").GetString() : null;
            var birthPlace = binding.TryGetProperty("birthPlaceLabel", out var bp) ? bp.GetProperty("value").GetString() : null;
            var description = binding.TryGetProperty("description", out var desc) ? desc.GetProperty("value").GetString() : null;
            var wikiTreeId = binding.TryGetProperty("wikiTreeId", out var wt) ? wt.GetProperty("value").GetString() : null;

            if (personUri is null || label is null) continue;

            var wikidataId = personUri.Split('/').LastOrDefault() ?? personUri;
            var record = new ExternalRecord(
                ExternalId: wikidataId,
                Source: "Wikidata",
                Title: $"{label} — Wikidata",
                Url: $"https://www.wikidata.org/wiki/{wikidataId}",
                Name: label,
                BirthDate: TrimDate(birthDate),
                BirthPlace: birthPlace,
                DeathDate: TrimDate(deathDate),
                DeathPlace: null,
                Description: description,
                SourceTrustLevel: 0.70,
                WikiTreeId: wikiTreeId
            );

            if (!byId.TryGetValue(wikidataId, out var existing))
            {
                byId[wikidataId] = record;
            }
            else
            {
                // Merge: prefer rows that add non-null fields the existing entry lacks
                byId[wikidataId] = existing with
                {
                    BirthDate = existing.BirthDate ?? record.BirthDate,
                    DeathDate = existing.DeathDate ?? record.DeathDate,
                    BirthPlace = existing.BirthPlace ?? record.BirthPlace,
                    Description = existing.Description ?? record.Description,
                    WikiTreeId = existing.WikiTreeId ?? record.WikiTreeId
                };
            }
        }

        return [.. byId.Values];
    }

    // ── helpers ───────────────────────────────────────────────────────────────

    /// <summary>
    /// Strips Roman numerals, ordinals, and noble titles from names so that
    /// "John Arundel, 6th Earl of Arundel" → "John Arundel" for a better search hit.
    /// </summary>
    private static string SimplifyName(string name)
    {
        // Drop everything from a comma onward (", 6th Earl of..." etc.)
        var commaIdx = name.IndexOf(',');
        var base_ = commaIdx > 0 ? name[..commaIdx].Trim() : name;

        // Keep only alphabetic words longer than 1 character
        var words = base_
            .Split(' ', StringSplitOptions.RemoveEmptyEntries)
            .Where(w => w.All(char.IsLetter) && w.Length > 1)
            .ToList();

        return words.Count >= 2 ? string.Join(" ", words) : base_;
    }

    // Wikidata returns full XSD datetimes like "1858-01-01T00:00:00Z" — extract just the date part
    private static string? TrimDate(string? date)
    {
        if (date is null) return null;
        var tIdx = date.IndexOf('T');
        var d = tIdx > 0 ? date[..tIdx] : date;
        // Strip meaningless -01-01 padding (Wikidata uses Jan 1 when only year is known)
        if (d.EndsWith("-01-01")) return d[..4];
        if (d.Length > 4 && d[4] == '-' && d.EndsWith("-01")) return d[..7];
        return d;
    }
}
