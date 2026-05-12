using TreeResearcher.Domain.Models;

namespace TreeResearcher.Domain.Interfaces;

public interface ISearchJobRepository
{
    Task<SearchJob?> GetByIdAsync(Guid id, CancellationToken ct = default);
    Task<SearchJob> CreateAsync(SearchJob job, CancellationToken ct = default);
    Task<SearchJob> UpdateAsync(SearchJob job, CancellationToken ct = default);
    Task<IReadOnlyList<SearchJob>> GetRecentJobsAsync(int count = 20, CancellationToken ct = default);
}
