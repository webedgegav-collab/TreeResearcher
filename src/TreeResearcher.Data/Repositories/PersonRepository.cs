using Microsoft.EntityFrameworkCore;
using TreeResearcher.Domain.Interfaces;
using TreeResearcher.Domain.Models;

namespace TreeResearcher.Data.Repositories;

public class PersonRepository(TreeResearcherDbContext db) : IPersonRepository
{
    public async Task<Person?> GetByIdAsync(Guid id, CancellationToken ct = default)
        => await db.Persons
            .Include(p => p.Facts).ThenInclude(f => f.ProvenanceLinks).ThenInclude(pl => pl.Source)
            .Include(p => p.RelationshipsAsSubject).ThenInclude(r => r.RelatedPerson)
            .Include(p => p.Suggestions)
            .FirstOrDefaultAsync(p => p.Id == id, ct);

    public async Task<Person?> GetByFamilySearchIdAsync(string familySearchId, CancellationToken ct = default)
        => await db.Persons
            .Include(p => p.Facts)
            .FirstOrDefaultAsync(p => p.FamilySearchId == familySearchId, ct);

    public async Task<Person?> GetByWikiTreeIdAsync(string wikiTreeId, CancellationToken ct = default)
        => await db.Persons
            .Include(p => p.Facts)
            .FirstOrDefaultAsync(p => p.WikiTreeId == wikiTreeId, ct);

    public async Task<Person> CreateAsync(Person person, CancellationToken ct = default)
    {
        // Guard against column length violations for long names / places
        person.FullName    = Truncate(person.FullName,    500);
        person.GivenName   = Truncate(person.GivenName,   250);
        person.Surname     = Truncate(person.Surname,     250);
        person.BirthPlace  = Truncate(person.BirthPlace,  500);
        person.DeathPlace  = Truncate(person.DeathPlace,  500);
        person.BirthDate   = Truncate(person.BirthDate,   100);
        person.DeathDate   = Truncate(person.DeathDate,   100);

        db.Persons.Add(person);
        try
        {
            await db.SaveChangesAsync(ct);
            return person;
        }
        catch
        {
            db.Entry(person).State = EntityState.Detached;
            throw;
        }
    }

    public async Task<Person> UpdateAsync(Person person, CancellationToken ct = default)
    {
        person.UpdatedAt = DateTime.UtcNow;
        db.Persons.Update(person);
        await db.SaveChangesAsync(ct);
        return person;
    }

    public async Task<IReadOnlyList<PersonFact>> GetFactsAsync(Guid personId, CancellationToken ct = default)
        => await db.PersonFacts
            .Include(f => f.ProvenanceLinks).ThenInclude(pl => pl.Source)
            .Where(f => f.PersonId == personId)
            .ToListAsync(ct);

    public async Task<IReadOnlyList<PersonRelationship>> GetRelationshipsAsync(Guid personId, CancellationToken ct = default)
        => await db.PersonRelationships
            .Include(r => r.RelatedPerson)
            .Where(r => r.PersonId == personId)
            .ToListAsync(ct);

    public async Task<IReadOnlyList<SuggestionCandidate>> GetSuggestionsAsync(Guid personId, CancellationToken ct = default)
        => await db.SuggestionCandidates
            .Where(s => s.PersonId == personId)
            .OrderByDescending(s => s.ConfidenceScore)
            .ToListAsync(ct);

    public async Task AddFactAsync(PersonFact fact, CancellationToken ct = default)
    {
        // Value can be a long biographical note from FamilySearch — truncate to column limit
        fact.Value  = Truncate(fact.Value,  1000);
        fact.Date   = Truncate(fact.Date,    100);
        fact.Place  = Truncate(fact.Place,   500);

        db.PersonFacts.Add(fact);
        try
        {
            await db.SaveChangesAsync(ct);
        }
        catch
        {
            db.Entry(fact).State = EntityState.Detached;
            throw;
        }
    }

    public async Task AddRelationshipAsync(PersonRelationship relationship, CancellationToken ct = default)
    {
        db.PersonRelationships.Add(relationship);
        try
        {
            await db.SaveChangesAsync(ct);
        }
        catch
        {
            db.Entry(relationship).State = EntityState.Detached;
            throw;
        }
    }

    public async Task DeleteRelationshipsAsync(Guid personId, CancellationToken ct = default)
    {
        await db.PersonRelationships
            .Where(r => r.PersonId == personId)
            .ExecuteDeleteAsync(ct);
    }

    public async Task AddSuggestionAsync(SuggestionCandidate suggestion, CancellationToken ct = default)
    {
        db.SuggestionCandidates.Add(suggestion);
        await db.SaveChangesAsync(ct);
    }

    public async Task DeleteSuggestionsAsync(Guid personId, CancellationToken ct = default)
    {
        await db.SuggestionCandidates
            .Where(s => s.PersonId == personId)
            .ExecuteDeleteAsync(ct);
    }

    private static string? Truncate(string? value, int maxLength)
        => value is null || value.Length <= maxLength ? value : value[..maxLength];
}
