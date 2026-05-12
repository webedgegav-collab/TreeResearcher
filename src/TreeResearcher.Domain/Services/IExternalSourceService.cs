using TreeResearcher.Domain.Models;

namespace TreeResearcher.Domain.Services;

public record ExternalRecord(
    string ExternalId,
    string Source,
    string Title,
    string? Url,
    string? Name,
    string? BirthDate,
    string? BirthPlace,
    string? DeathDate,
    string? DeathPlace,
    string? Description,
    double SourceTrustLevel,
    string? WikiTreeId = null
);

public interface IExternalSourceService
{
    string SourceName { get; }
    Task<IReadOnlyList<ExternalRecord>> SearchAsync(string name, string? birthYear, string? birthPlace, CancellationToken ct = default);
}
