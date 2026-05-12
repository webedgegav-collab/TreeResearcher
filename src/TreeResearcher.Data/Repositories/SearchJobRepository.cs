using Microsoft.EntityFrameworkCore;
using TreeResearcher.Domain.Interfaces;
using TreeResearcher.Domain.Models;

namespace TreeResearcher.Data.Repositories;

public class SearchJobRepository(TreeResearcherDbContext db) : ISearchJobRepository
{
    public async Task<SearchJob?> GetByIdAsync(Guid id, CancellationToken ct = default)
        => await db.SearchJobs.FindAsync([id], ct);

    public async Task<SearchJob> CreateAsync(SearchJob job, CancellationToken ct = default)
    {
        db.SearchJobs.Add(job);
        await db.SaveChangesAsync(ct);
        return job;
    }

    public async Task<SearchJob> UpdateAsync(SearchJob job, CancellationToken ct = default)
    {
        db.SearchJobs.Update(job);
        await db.SaveChangesAsync(ct);
        return job;
    }

    public async Task<IReadOnlyList<SearchJob>> GetRecentJobsAsync(int count = 20, CancellationToken ct = default)
        => await db.SearchJobs
            .OrderByDescending(j => j.CreatedAt)
            .Take(count)
            .ToListAsync(ct);
}
