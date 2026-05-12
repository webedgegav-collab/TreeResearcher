namespace TreeResearcher.Domain.Models;

public class Source
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public string? ExternalId { get; set; }
    public SourceType SourceType { get; set; }
    public string Title { get; set; } = string.Empty;
    public string? Url { get; set; }
    public string? Publisher { get; set; }
    public string? PublishedDate { get; set; }
    public double TrustLevel { get; set; }
    public string? RawData { get; set; }
    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;

    public ICollection<ProvenanceLink> ProvenanceLinks { get; set; } = [];
}
