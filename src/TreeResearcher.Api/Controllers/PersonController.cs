using Microsoft.AspNetCore.Mvc;
using TreeResearcher.Domain.Interfaces;
using TreeResearcher.Domain.Models;

namespace TreeResearcher.Api.Controllers;

[ApiController]
[Route("api/[controller]")]
[Produces("application/json")]
public class PersonController(
    IPersonRepository personRepository,
    ILogger<PersonController> logger) : ControllerBase
{
    /// <summary>Get aggregated person record with provenance.</summary>
    [HttpGet("{id:guid}")]
    [ProducesResponseType(typeof(PersonDetailResponse), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<IActionResult> GetPerson(Guid id, CancellationToken ct)
    {
        var person = await personRepository.GetByIdAsync(id, ct);
        if (person is null) return NotFound();

        return Ok(MapPersonDetail(person));
    }

    /// <summary>Get suggested relatives not in FamilySearch.</summary>
    [HttpGet("{id:guid}/suggestions")]
    [ProducesResponseType(typeof(IReadOnlyList<SuggestionResponse>), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<IActionResult> GetSuggestions(Guid id, CancellationToken ct)
    {
        var suggestions = await personRepository.GetSuggestionsAsync(id, ct);
        var result = suggestions.Select(s => new SuggestionResponse(
            s.Id, s.SuggestedName, s.SuggestedRelationshipType.ToString(),
            s.ConfidenceScore, s.ExternalSource, s.ExternalId,
            s.BirthDate, s.BirthPlace, s.Evidence, s.IsReviewed, s.IsAccepted,
            s.WikiTreeId
        )).ToList();

        return Ok(result);
    }

    /// <summary>Get family relationships for a person.</summary>
    [HttpGet("{id:guid}/relationships")]
    [ProducesResponseType(typeof(IReadOnlyList<RelationshipResponse>), StatusCodes.Status200OK)]
    public async Task<IActionResult> GetRelationships(Guid id, CancellationToken ct)
    {
        var rels = await personRepository.GetRelationshipsAsync(id, ct);
        var result = rels.Select(r => new RelationshipResponse(
            r.Id, r.RelationshipType.ToString(), r.ConfidenceScore,
            r.RelatedPerson?.Id ?? Guid.Empty, r.RelatedPerson?.FullName ?? string.Empty,
            r.RelatedPerson?.FamilySearchId, r.RelatedPerson?.BirthDate, r.RelatedPerson?.DeathDate)).ToList();

        return Ok(result);
    }

    private static PersonDetailResponse MapPersonDetail(Person person)
    {
        var facts = person.Facts.Select(f => new FactResponse(
            f.Id, f.FactType.ToString(), f.Date, f.Place, f.Value,
            f.ConfidenceScore, f.ConfidenceExplanation,
            f.ProvenanceLinks.Select(pl => new ProvenanceResponse(
                pl.Id, pl.Source.Title, pl.Source.SourceType.ToString(),
                pl.Source.Url, pl.Source.TrustLevel, pl.ConfidenceScore, pl.Notes
            )).ToList()
        )).ToList();

        return new PersonDetailResponse(
            person.Id, person.FamilySearchId, person.WikiTreeId, person.FullName,
            person.GivenName, person.Surname, person.Gender.ToString(),
            person.BirthDate, person.BirthPlace,
            person.DeathDate, person.DeathPlace,
            person.OverallConfidenceScore, facts,
            person.CreatedAt, person.UpdatedAt);
    }
}

public record PersonDetailResponse(
    Guid Id,
    string? FamilySearchId,
    string? WikiTreeId,
    string FullName,
    string? GivenName,
    string? Surname,
    string Gender,
    string? BirthDate,
    string? BirthPlace,
    string? DeathDate,
    string? DeathPlace,
    double OverallConfidenceScore,
    IReadOnlyList<FactResponse> Facts,
    DateTime CreatedAt,
    DateTime UpdatedAt);

public record FactResponse(
    Guid Id,
    string FactType,
    string? Date,
    string? Place,
    string? Value,
    double ConfidenceScore,
    string? ConfidenceExplanation,
    IReadOnlyList<ProvenanceResponse> Sources);

public record ProvenanceResponse(
    Guid Id,
    string SourceTitle,
    string SourceType,
    string? Url,
    double TrustLevel,
    double ConfidenceScore,
    string? Notes);

public record SuggestionResponse(
    Guid Id,
    string SuggestedName,
    string RelationshipType,
    double ConfidenceScore,
    string ExternalSource,
    string ExternalId,
    string? BirthDate,
    string? BirthPlace,
    string? Evidence,
    bool IsReviewed,
    bool? IsAccepted,
    string? WikiTreeId = null);

public record RelationshipResponse(
    Guid Id,
    string RelationshipType,
    double ConfidenceScore,
    Guid RelatedPersonId,
    string RelatedPersonName,
    string? FamilySearchId,
    string? BirthDate,
    string? DeathDate);
