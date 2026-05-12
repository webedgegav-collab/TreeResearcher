using System.Text.Json;
using System.Text.Json.Serialization;
using Microsoft.Extensions.Logging;
using TreeResearcher.Domain.Interfaces;
using TreeResearcher.Domain.Models;

namespace TreeResearcher.Services.WikiTree;

public class WikiTreeApiClient(HttpClient http, ILogger<WikiTreeApiClient> logger) : IWikiTreeService
{
    private static readonly JsonSerializerOptions JsonOpts = new() { PropertyNameCaseInsensitive = true };

    public async Task<WikiTreePersonData?> GetPersonAsync(string wikiTreeId, CancellationToken ct = default)
    {
        logger.LogInformation("WikiTreeApiClient.GetPersonAsync v2 called for {WikiTreeId}", wikiTreeId);
        try
        {
            var body = $"action=getPerson&key={Uri.EscapeDataString(wikiTreeId)}" +
                       "&fields=Id,Name,FirstName,LastNameAtBirth,BirthDate,BirthLocation,DeathDate,DeathLocation,Gender" +
                       ",Parents,Children,Spouses,Siblings" +
                       "&format=json";

            // Try up to 3 times; 429s get a 30-second back-off (WikiTree's rate-limit window is ~1 min)
            int[] retryDelaysSeconds = [30, 60];
            for (int attempt = 0; attempt <= retryDelaysSeconds.Length; attempt++)
            {
                var formData = new StringContent(body, System.Text.Encoding.UTF8, "application/x-www-form-urlencoded");
                var response = await http.PostAsync("/api.php", formData, ct);
                logger.LogInformation("WikiTree attempt {Attempt} returned {StatusCode}", attempt + 1, (int)response.StatusCode);

                if ((int)response.StatusCode == 429)
                {
                    if (attempt == retryDelaysSeconds.Length)
                    {
                        logger.LogWarning("WikiTree rate-limited for {WikiTreeId} after {Attempts} attempts; giving up", wikiTreeId, attempt + 1);
                        throw new InvalidOperationException(
                            $"WikiTree is rate-limiting requests for {wikiTreeId}. Please wait a minute and try again.");
                    }
                    var wait = response.Headers.RetryAfter?.Delta ?? TimeSpan.FromSeconds(retryDelaysSeconds[attempt]);
                    logger.LogWarning("WikiTree rate-limited for {WikiTreeId} (attempt {Attempt}); retrying after {Delay}s", wikiTreeId, attempt + 1, wait.TotalSeconds);
                    await Task.Delay(wait, ct);
                    continue;
                }

                if (!response.IsSuccessStatusCode)
                {
                    logger.LogWarning("WikiTree API returned {StatusCode} for {WikiTreeId}", response.StatusCode, wikiTreeId);
                    return null;
                }

                var json = await response.Content.ReadAsStringAsync(ct);
                var results = JsonSerializer.Deserialize<List<WikiTreeApiResult>>(json, JsonOpts);

                var result = results?.FirstOrDefault();
                if (result is null || result.Status != 0 || result.Person is null)
                {
                    logger.LogWarning("WikiTree person not found or error for {WikiTreeId}: status={Status}", wikiTreeId, result?.Status);
                    return null;
                }

                var p = result.Person;
                var fullName = BuildFullName(p.FirstName, p.LastNameAtBirth) ?? p.Name ?? wikiTreeId;

                return new WikiTreePersonData(
                    WikiTreeId: p.Name ?? wikiTreeId,
                    FullName: fullName,
                    GivenName: p.FirstName,
                    Surname: p.LastNameAtBirth,
                    Gender: MapGender(p.Gender),
                    BirthDate: NormaliseDate(p.BirthDate),
                    BirthPlace: NullIfEmpty(p.BirthLocation),
                    DeathDate: NormaliseDate(p.DeathDate),
                    DeathPlace: NullIfEmpty(p.DeathLocation),
                    Relatives: BuildRelatives(p)
                );
            }

            return null; // unreachable
        }
        catch (Exception ex)
        {
            logger.LogError(ex, "Failed to fetch WikiTree person {WikiTreeId}", wikiTreeId);
            return null;
        }
    }

    private static IReadOnlyList<WikiTreeRelative> BuildRelatives(WikiTreeApiPerson p)
    {
        var list = new List<WikiTreeRelative>();

        foreach (var (_, m) in p.Parents ?? [])
            if (m.Name is not null) list.Add(MapMember(m, RelationshipType.Parent));

        foreach (var (_, m) in p.Children ?? [])
            if (m.Name is not null) list.Add(MapMember(m, RelationshipType.Child));

        foreach (var (_, m) in p.Siblings ?? [])
            if (m.Name is not null) list.Add(MapMember(m, RelationshipType.Sibling));

        foreach (var s in p.Spouses ?? [])
            if (s.Name is not null) list.Add(MapSpouse(s));

        return list;
    }

    private static WikiTreeRelative MapMember(WikiTreeFamilyMember m, RelationshipType type) =>
        new(
            WikiTreeId: m.Name!,
            FullName: BuildFullName(m.FirstName, m.LastNameAtBirth) ?? m.Name!,
            GivenName: m.FirstName,
            Surname: m.LastNameAtBirth,
            Gender: MapGender(m.Gender),
            BirthDate: NormaliseDate(m.BirthDate),
            BirthPlace: NullIfEmpty(m.BirthLocation),
            DeathDate: NormaliseDate(m.DeathDate),
            DeathPlace: NullIfEmpty(m.DeathLocation),
            RelationType: type
        );

    private static WikiTreeRelative MapSpouse(WikiTreeSpouse s) =>
        new(
            WikiTreeId: s.Name!,
            FullName: BuildFullName(s.FirstName, s.LastNameAtBirth) ?? s.Name!,
            GivenName: s.FirstName,
            Surname: s.LastNameAtBirth,
            Gender: MapGender(s.Gender),
            BirthDate: NormaliseDate(s.BirthDate),
            BirthPlace: NullIfEmpty(s.BirthLocation),
            DeathDate: NormaliseDate(s.DeathDate),
            DeathPlace: NullIfEmpty(s.DeathLocation),
            RelationType: RelationshipType.Spouse
        );

    private static string? BuildFullName(string? first, string? last)
    {
        var name = string.Join(" ", new[] { first, last }.Where(s => !string.IsNullOrWhiteSpace(s)));
        return string.IsNullOrWhiteSpace(name) ? null : name;
    }

    private static GenderType MapGender(string? g) => (g ?? string.Empty).ToLowerInvariant() switch
    {
        "male" or "m" => GenderType.Male,
        "female" or "f" => GenderType.Female,
        _ => GenderType.Unknown
    };

    private static string? NullIfEmpty(string? s) =>
        string.IsNullOrWhiteSpace(s) ? null : s;

    // WikiTree stores dates as "YYYY-MM-DD"; strip unknown parts (00)
    private static string? NormaliseDate(string? date)
    {
        if (string.IsNullOrWhiteSpace(date) || date == "0000-00-00") return null;
        var parts = date.Split('-');
        var meaningful = parts.TakeWhile(p => p != "00" && p != "0000").ToArray();
        return meaningful.Length == 0 ? null : string.Join("-", meaningful);
    }
}

internal class WikiTreeApiResult
{
    [JsonPropertyName("status")]
    public int Status { get; set; }

    [JsonPropertyName("person")]
    public WikiTreeApiPerson? Person { get; set; }
}

internal class WikiTreeApiPerson
{
    [JsonPropertyName("Name")] public string? Name { get; set; }
    [JsonPropertyName("FirstName")] public string? FirstName { get; set; }
    [JsonPropertyName("LastNameAtBirth")] public string? LastNameAtBirth { get; set; }
    [JsonPropertyName("BirthDate")] public string? BirthDate { get; set; }
    [JsonPropertyName("BirthLocation")] public string? BirthLocation { get; set; }
    [JsonPropertyName("DeathDate")] public string? DeathDate { get; set; }
    [JsonPropertyName("DeathLocation")] public string? DeathLocation { get; set; }
    [JsonPropertyName("Gender")] public string? Gender { get; set; }

    // WikiTree returns [] (empty array) instead of {} when there are no entries — the
    // custom converters accept either form so we don't blow up on those profiles.
    [JsonPropertyName("Parents")]
    [JsonConverter(typeof(FamilyMemberDictConverter))]
    public Dictionary<string, WikiTreeFamilyMember>? Parents { get; set; }

    [JsonPropertyName("Children")]
    [JsonConverter(typeof(FamilyMemberDictConverter))]
    public Dictionary<string, WikiTreeFamilyMember>? Children { get; set; }

    [JsonPropertyName("Siblings")]
    [JsonConverter(typeof(FamilyMemberDictConverter))]
    public Dictionary<string, WikiTreeFamilyMember>? Siblings { get; set; }

    [JsonPropertyName("Spouses")]
    [JsonConverter(typeof(SpouseListConverter))]
    public List<WikiTreeSpouse>? Spouses { get; set; }
}

internal class WikiTreeFamilyMember
{
    [JsonPropertyName("Name")] public string? Name { get; set; }
    [JsonPropertyName("FirstName")] public string? FirstName { get; set; }
    [JsonPropertyName("LastNameAtBirth")] public string? LastNameAtBirth { get; set; }
    [JsonPropertyName("BirthDate")] public string? BirthDate { get; set; }
    [JsonPropertyName("BirthLocation")] public string? BirthLocation { get; set; }
    [JsonPropertyName("DeathDate")] public string? DeathDate { get; set; }
    [JsonPropertyName("DeathLocation")] public string? DeathLocation { get; set; }
    [JsonPropertyName("Gender")] public string? Gender { get; set; }
}

internal class WikiTreeSpouse
{
    [JsonPropertyName("Name")] public string? Name { get; set; }
    [JsonPropertyName("FirstName")] public string? FirstName { get; set; }
    [JsonPropertyName("LastNameAtBirth")] public string? LastNameAtBirth { get; set; }
    [JsonPropertyName("BirthDate")] public string? BirthDate { get; set; }
    [JsonPropertyName("BirthLocation")] public string? BirthLocation { get; set; }
    [JsonPropertyName("DeathDate")] public string? DeathDate { get; set; }
    [JsonPropertyName("DeathLocation")] public string? DeathLocation { get; set; }
    [JsonPropertyName("Gender")] public string? Gender { get; set; }
}

/// <summary>
/// WikiTree returns [] (empty JSON array) instead of {} when Parents/Children/Siblings is empty.
/// This converter accepts either form: array → null, object → normal dictionary deserialization.
/// </summary>
internal class FamilyMemberDictConverter : JsonConverter<Dictionary<string, WikiTreeFamilyMember>?>
{
    public override Dictionary<string, WikiTreeFamilyMember>? Read(
        ref Utf8JsonReader reader, Type typeToConvert, JsonSerializerOptions options)
    {
        if (reader.TokenType == JsonTokenType.StartArray)
        {
            using var _ = JsonDocument.ParseValue(ref reader); // consume the array token
            return null;
        }
        if (reader.TokenType == JsonTokenType.Null) return null;
        using var doc = JsonDocument.ParseValue(ref reader);
        return doc.RootElement.Deserialize<Dictionary<string, WikiTreeFamilyMember>>(options);
    }

    public override void Write(Utf8JsonWriter writer,
        Dictionary<string, WikiTreeFamilyMember>? value, JsonSerializerOptions options)
        => JsonSerializer.Serialize(writer, value, options);
}

/// <summary>
/// WikiTree returns {} (empty object) instead of [] when Spouses is empty.
/// This converter accepts either form: object → null, array → normal list deserialization.
/// </summary>
internal class SpouseListConverter : JsonConverter<List<WikiTreeSpouse>?>
{
    public override List<WikiTreeSpouse>? Read(
        ref Utf8JsonReader reader, Type typeToConvert, JsonSerializerOptions options)
    {
        if (reader.TokenType == JsonTokenType.StartObject)
        {
            using var _ = JsonDocument.ParseValue(ref reader); // consume the object token
            return null;
        }
        if (reader.TokenType == JsonTokenType.Null) return null;
        using var doc = JsonDocument.ParseValue(ref reader);
        return doc.RootElement.Deserialize<List<WikiTreeSpouse>>(options);
    }

    public override void Write(Utf8JsonWriter writer,
        List<WikiTreeSpouse>? value, JsonSerializerOptions options)
        => JsonSerializer.Serialize(writer, value, options);
}
