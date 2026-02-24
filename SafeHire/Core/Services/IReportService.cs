using SafeHire.Core.Models;

namespace SafeHire.Core.Services;

public interface IReportService
{
    Task<byte[]> GenerateBatchReportAsync(BatchAuditResult result, CancellationToken cancellationToken = default);
}
