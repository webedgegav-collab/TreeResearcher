using TreeResearcher.Domain.Models;

namespace TreeResearcher.Domain.Interfaces;

public interface IPersonRepository
{
    Task<Person?> GetByIdAsync(Guid id, CancellationToken ct = default);
    Task<Person?> GetByFamilySearchIdAsync(string familySearchId, CancellationToken ct = default);
    Task<Person?> GetByWikiTreeIdAsync(string wikiTreeId, CancellationToken ct = default);
    Task<Person> CreateAsync(Person person, CancellationToken ct = default);
    Task<Person> UpdateAsync(Person person, CancellationToken ct = default);
    Task<IReadOnlyList<PersonFact>> GetFactsAsync(Guid personId, CancellationToken ct = default);
    Task<IReadOnlyList<PersonRelationship>> GetRelationshipsAsync(Guid personId, CancellationToken ct = default);
    Task<IReadOnlyList<SuggestionCandidate>> GetSuggestionsAsync(Guid personId, CancellationToken ct = default);
    Task AddFactAsync(PersonFact fact, CancellationToken ct = default);
    Task AddRelationshipAsync(PersonRelationship relationship, CancellationToken ct = default);
    Task DeleteRelationshipsAsync(Guid personId, CancellationToken ct = default);
    Task AddSuggestionAsync(SuggestionCandidate suggestion, CancellationToken ct = default);
    Task DeleteSuggestionsAsync(Guid personId, CancellationToken ct = default);
}
