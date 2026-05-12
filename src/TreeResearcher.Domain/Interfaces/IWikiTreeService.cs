using TreeResearcher.Domain.Models;

namespace TreeResearcher.Domain.Interfaces;

public interface IWikiTreeService
{
    Task<WikiTreePersonData?> GetPersonAsync(string wikiTreeId, CancellationToken ct = default);
}
