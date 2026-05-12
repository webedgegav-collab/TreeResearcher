using TreeResearcher.Domain.Models;

namespace TreeResearcher.Domain.Services;

public record FamilySearchPersonData(
    string Id,
    string FullName,
    string? GivenName,
    string? Surname,
    GenderType Gender,
    string? BirthDate,
    string? BirthPlace,
    string? DeathDate,
    string? DeathPlace,
    IReadOnlyList<FamilySearchFact> Facts,
    IReadOnlyList<FamilySearchRelationship> Relationships,
    IReadOnlyList<FamilySearchSource> Sources
);

public record FamilySearchFact(
    string Type,
    string? Date,
    string? DateFormal,
    string? Place,
    string? Value
);

public record FamilySearchRelationship(
    string Id,
    string Type,
    string Person1Id,
    string Person2Id
);

public record FamilySearchSource(
    string? Id,
    string Title,
    string? Url,
    string? Citation
);

public interface IFamilySearchService
{
    (string AuthorizationUrl, string CodeVerifier) GetAuthorizationUrl(string state, string redirectUri);
    Task<string> ExchangeCodeForTokenAsync(string code, string redirectUri, string codeVerifier, CancellationToken ct = default);
    Task<FamilySearchPersonData> GetPersonAsync(string personId, string accessToken, CancellationToken ct = default);
    Task<IReadOnlyList<FamilySearchRelationship>> GetRelationshipsAsync(string personId, string accessToken, CancellationToken ct = default);
    Task<IReadOnlyList<FamilySearchSource>> GetSourcesAsync(string personId, string accessToken, CancellationToken ct = default);
    Task<FamilySearchPersonData?> GetAncestorAsync(string personId, string accessToken, int generations, CancellationToken ct = default);
    Task<IReadOnlyList<FamilySearchPersonData>> SearchPersonsAsync(string? givenName, string? surname, string? birthYear, string? birthPlace, string accessToken, CancellationToken ct = default);
}
