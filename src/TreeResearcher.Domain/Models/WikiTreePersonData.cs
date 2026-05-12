namespace TreeResearcher.Domain.Models;

public record WikiTreePersonData(
    string WikiTreeId,
    string FullName,
    string? GivenName,
    string? Surname,
    GenderType Gender,
    string? BirthDate,
    string? BirthPlace,
    string? DeathDate,
    string? DeathPlace,
    IReadOnlyList<WikiTreeRelative> Relatives
);

public record WikiTreeRelative(
    string WikiTreeId,
    string FullName,
    string? GivenName,
    string? Surname,
    GenderType Gender,
    string? BirthDate,
    string? BirthPlace,
    string? DeathDate,
    string? DeathPlace,
    RelationshipType RelationType
);
