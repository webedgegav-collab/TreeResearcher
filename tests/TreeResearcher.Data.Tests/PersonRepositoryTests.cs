using FluentAssertions;
using Microsoft.EntityFrameworkCore;
using TreeResearcher.Data;
using TreeResearcher.Data.Repositories;
using TreeResearcher.Domain.Models;
using Xunit;

namespace TreeResearcher.Data.Tests;

/// <summary>
/// Tests for PersonRepository using EF Core InMemory provider.
/// Note: ExecuteDeleteAsync is not supported by InMemory — those operations
/// are tested via the wrapper methods that add/query data.
/// </summary>
public class PersonRepositoryTests
{
    private static (TreeResearcherDbContext db, PersonRepository repo) CreateInMemory()
    {
        var options = new DbContextOptionsBuilder<TreeResearcherDbContext>()
            .UseInMemoryDatabase(Guid.NewGuid().ToString())
            .Options;
        var db = new TreeResearcherDbContext(options);
        return (db, new PersonRepository(db));
    }

    private static Person MakePerson(string? fullName = "John Smith",
        string? fsId = null, string? wikiTreeId = null)
        => new()
        {
            FullName = fullName ?? string.Empty,
            GivenName = "John",
            Surname = "Smith",
            FamilySearchId = fsId,
            WikiTreeId = wikiTreeId,
            Gender = GenderType.Male
        };

    // ── Truncation: CreateAsync ───────────────────────────────────────────────

    [Fact]
    public async Task CreateAsync_TruncatesFullNameLongerThan500()
    {
        var (db, repo) = CreateInMemory();
        var person = MakePerson(fullName: new string('A', 600));

        var saved = await repo.CreateAsync(person);

        saved.FullName.Should().HaveLength(500);
        db.Dispose();
    }

    [Fact]
    public async Task CreateAsync_TruncatesBirthPlaceLongerThan500()
    {
        var (db, repo) = CreateInMemory();
        var person = MakePerson();
        person.BirthPlace = new string('B', 600);

        var saved = await repo.CreateAsync(person);

        saved.BirthPlace.Should().HaveLength(500);
        db.Dispose();
    }

    [Fact]
    public async Task CreateAsync_ShortValues_AreNotTruncated()
    {
        var (db, repo) = CreateInMemory();
        var person = MakePerson(fullName: "Thomas Dixon");
        person.BirthPlace = "County Cork, Ireland";

        var saved = await repo.CreateAsync(person);

        saved.FullName.Should().Be("Thomas Dixon");
        saved.BirthPlace.Should().Be("County Cork, Ireland");
        db.Dispose();
    }

    // ── Truncation: AddFactAsync ──────────────────────────────────────────────

    [Fact]
    public async Task AddFactAsync_TruncatesValueLongerThan1000()
    {
        var (db, repo) = CreateInMemory();
        var person = await repo.CreateAsync(MakePerson(fsId: "AABB-CCC"));

        var fact = new PersonFact
        {
            PersonId = person.Id,
            FactType = FactType.Other,
            Value = new string('X', 1500),
            ConfidenceScore = 0.8
        };

        await repo.AddFactAsync(fact);

        fact.Value.Should().HaveLength(1000);
        db.Dispose();
    }

    [Fact]
    public async Task AddFactAsync_TruncatesPlaceLongerThan500()
    {
        var (db, repo) = CreateInMemory();
        var person = await repo.CreateAsync(MakePerson(fsId: "DDEE-FFF"));

        var fact = new PersonFact
        {
            PersonId = person.Id,
            FactType = FactType.Birth,
            Place = new string('P', 600),
            ConfidenceScore = 0.8
        };

        await repo.AddFactAsync(fact);

        fact.Place.Should().HaveLength(500);
        db.Dispose();
    }

    // ── GetByWikiTreeIdAsync ──────────────────────────────────────────────────

    [Fact]
    public async Task GetByWikiTreeIdAsync_KnownId_ReturnsPerson()
    {
        var (db, repo) = CreateInMemory();
        await repo.CreateAsync(MakePerson(wikiTreeId: "Dixon-123"));

        var found = await repo.GetByWikiTreeIdAsync("Dixon-123");

        found.Should().NotBeNull();
        found!.WikiTreeId.Should().Be("Dixon-123");
        db.Dispose();
    }

    [Fact]
    public async Task GetByWikiTreeIdAsync_UnknownId_ReturnsNull()
    {
        var (db, repo) = CreateInMemory();

        var found = await repo.GetByWikiTreeIdAsync("Nobody-999");

        found.Should().BeNull();
        db.Dispose();
    }

    // ── GetByFamilySearchIdAsync ──────────────────────────────────────────────

    [Fact]
    public async Task GetByFamilySearchIdAsync_KnownId_ReturnsPerson()
    {
        var (db, repo) = CreateInMemory();
        await repo.CreateAsync(MakePerson(fsId: "KWQM-VCX"));

        var found = await repo.GetByFamilySearchIdAsync("KWQM-VCX");

        found.Should().NotBeNull();
        found!.FamilySearchId.Should().Be("KWQM-VCX");
        db.Dispose();
    }

    // ── AddRelationshipAsync ──────────────────────────────────────────────────

    [Fact]
    public async Task AddRelationshipAsync_StoresRelationship()
    {
        var (db, repo) = CreateInMemory();
        var subject = await repo.CreateAsync(MakePerson(fullName: "Thomas Dixon", wikiTreeId: "Dixon-123"));
        var related = await repo.CreateAsync(MakePerson(fullName: "William Dixon", wikiTreeId: "Dixon-50"));

        await repo.AddRelationshipAsync(new PersonRelationship
        {
            PersonId = subject.Id,
            RelatedPersonId = related.Id,
            RelationshipType = RelationshipType.Parent,
            ConfidenceScore = 0.90
        });

        var relationships = await repo.GetRelationshipsAsync(subject.Id);
        relationships.Should().HaveCount(1);
        relationships[0].RelationshipType.Should().Be(RelationshipType.Parent);
        db.Dispose();
    }

    // ── AddSuggestionAsync ────────────────────────────────────────────────────

    [Fact]
    public async Task AddSuggestionAsync_StoresSuggestion()
    {
        var (db, repo) = CreateInMemory();
        var person = await repo.CreateAsync(MakePerson(wikiTreeId: "Dixon-123"));

        await repo.AddSuggestionAsync(new SuggestionCandidate
        {
            PersonId = person.Id,
            ExternalId = "Q123456",
            ExternalSource = "Wikidata",
            SuggestedName = "Thomas Dixon",
            ConfidenceScore = 0.88,
            SuggestedRelationshipType = RelationshipType.Other
        });

        var suggestions = await repo.GetSuggestionsAsync(person.Id);
        suggestions.Should().HaveCount(1);
        suggestions[0].ExternalSource.Should().Be("Wikidata");
        suggestions[0].ConfidenceScore.Should().Be(0.88);
        db.Dispose();
    }
}
