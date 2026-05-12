namespace TreeResearcher.Domain.Models;

public class PersonRelationship
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public Guid PersonId { get; set; }
    public Person Person { get; set; } = null!;
    public Guid RelatedPersonId { get; set; }
    public Person RelatedPerson { get; set; } = null!;
    public RelationshipType RelationshipType { get; set; }
    public double ConfidenceScore { get; set; }
    public string? FamilySearchRelationshipId { get; set; }
    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
}
