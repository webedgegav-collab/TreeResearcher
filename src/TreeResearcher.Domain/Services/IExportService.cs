using TreeResearcher.Domain.Models;

namespace TreeResearcher.Domain.Services;

public interface IExportService
{
    Task<byte[]> ExportGedcomAsync(Guid personId, CancellationToken ct = default);
    Task<byte[]> ExportCsvAsync(Guid personId, CancellationToken ct = default);
    Task<byte[]> ExportPdfAsync(Guid personId, CancellationToken ct = default);
}
