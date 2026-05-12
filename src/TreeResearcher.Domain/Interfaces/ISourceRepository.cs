using TreeResearcher.Domain.Models;

namespace TreeResearcher.Domain.Interfaces;

public interface ISourceRepository
{
    Task<Source?> GetByExternalIdAsync(string externalId, SourceType type, CancellationToken ct = default);
    Task<Source> CreateAsync(Source source, CancellationToken ct = default);
    Task AddProvenanceLinkAsync(ProvenanceLink link, CancellationToken ct = default);
    Task<IReadOnlyList<ProvenanceLink>> GetProvenanceForFactAsync(Guid factId, CancellationToken ct = default);
}
