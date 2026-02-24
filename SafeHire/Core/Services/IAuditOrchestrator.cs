using SafeHire.Core.Models;

namespace SafeHire.Core.Services;

public interface IAuditOrchestrator
{
    Task<BatchAuditResult> RunBatchAuditAsync(BatchAuditRequest request, CancellationToken cancellationToken = default);
}
