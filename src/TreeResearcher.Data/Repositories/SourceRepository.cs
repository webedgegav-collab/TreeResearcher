using Microsoft.EntityFrameworkCore;
using TreeResearcher.Domain.Interfaces;
using TreeResearcher.Domain.Models;

namespace TreeResearcher.Data.Repositories;

public class SourceRepository(TreeResearcherDbContext db) : ISourceRepository
{
    public async Task<Source?> GetByExternalIdAsync(string externalId, SourceType type, CancellationToken ct = default)
        => await db.Sources.FirstOrDefaultAsync(s => s.ExternalId == externalId && s.SourceType == type, ct);

    public async Task<Source> CreateAsync(Source source, CancellationToken ct = default)
    {
        db.Sources.Add(source);
        await db.SaveChangesAsync(ct);
        return source;
    }

    public async Task AddProvenanceLinkAsync(ProvenanceLink link, CancellationToken ct = default)
    {
        db.ProvenanceLinks.Add(link);
        await db.SaveChangesAsync(ct);
    }

    public async Task<IReadOnlyList<ProvenanceLink>> GetProvenanceForFactAsync(Guid factId, CancellationToken ct = default)
        => await db.ProvenanceLinks
            .Include(pl => pl.Source)
            .Where(pl => pl.FactId == factId)
            .ToListAsync(ct);
}
