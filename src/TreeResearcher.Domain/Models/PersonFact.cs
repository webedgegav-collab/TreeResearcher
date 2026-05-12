namespace TreeResearcher.Domain.Models;

public class PersonFact
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public Guid PersonId { get; set; }
    public Person Person { get; set; } = null!;
    public FactType FactType { get; set; }
    public string? Value { get; set; }
    public string? Date { get; set; }
    public string? DateFormal { get; set; }
    public string? Place { get; set; }
    public double ConfidenceScore { get; set; }
    public string? ConfidenceExplanation { get; set; }
    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;

    public ICollection<ProvenanceLink> ProvenanceLinks { get; set; } = [];
}
