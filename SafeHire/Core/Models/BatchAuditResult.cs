namespace SafeHire.Core.Models;

public sealed class BatchAuditResult
{
    public required List<CandidateAuditResult> Candidates { get; init; }
    public required List<ProofPoint> ProofPoints { get; init; }
}
