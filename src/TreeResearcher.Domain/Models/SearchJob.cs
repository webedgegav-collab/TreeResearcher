namespace TreeResearcher.Domain.Models;

public class SearchJob
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public string? FamilySearchPersonId { get; set; }
    public string? WikiTreeId { get; set; }
    public string IdentifierType { get; set; } = "FamilySearch";
    public SearchJobStatus Status { get; set; } = SearchJobStatus.Pending;
    public int ProgressPercent { get; set; }
    public string? ProgressMessage { get; set; }
    public Guid? ResultPersonId { get; set; }
    public Person? ResultPerson { get; set; }
    public string? ErrorMessage { get; set; }
    public string? FamilySearchAccessToken { get; set; }
    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
    public DateTime? StartedAt { get; set; }
    public DateTime? CompletedAt { get; set; }
}
