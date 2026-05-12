namespace TreeResearcher.Domain.Models;

public class Person
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public string? FamilySearchId { get; set; }
    public string? WikiTreeId { get; set; }
    public string FullName { get; set; } = string.Empty;
    public string? GivenName { get; set; }
    public string? Surname { get; set; }
    public GenderType Gender { get; set; }
    public string? BirthDate { get; set; }
    public string? BirthPlace { get; set; }
    public string? DeathDate { get; set; }
    public string? DeathPlace { get; set; }
    public double OverallConfidenceScore { get; set; }
    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
    public DateTime UpdatedAt { get; set; } = DateTime.UtcNow;

    public ICollection<PersonFact> Facts { get; set; } = [];
    public ICollection<PersonRelationship> RelationshipsAsSubject { get; set; } = [];
    public ICollection<PersonRelationship> RelationshipsAsObject { get; set; } = [];
    public ICollection<SuggestionCandidate> Suggestions { get; set; } = [];
    public ICollection<SearchJob> SearchJobs { get; set; } = [];
}
