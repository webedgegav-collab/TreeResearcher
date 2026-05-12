namespace TreeResearcher.Domain.Models;

public class SuggestionCandidate
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public Guid PersonId { get; set; }
    public Person Person { get; set; } = null!;
    public string ExternalId { get; set; } = string.Empty;
    public string ExternalSource { get; set; } = string.Empty;
    public string SuggestedName { get; set; } = string.Empty;
    public RelationshipType SuggestedRelationshipType { get; set; }
    public double ConfidenceScore { get; set; }
    public string? Evidence { get; set; }
    public string? BirthDate { get; set; }
    public string? BirthPlace { get; set; }
    public string? WikiTreeId { get; set; }
    public bool IsReviewed { get; set; }
    public bool? IsAccepted { get; set; }
    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
}
