namespace SafeHire.Core.Models;

public sealed class CandidateAuditResult
{
    public required Guid CandidateId { get; init; }
    public required string CandidateAlias { get; init; }
    public required string OriginalFileName { get; init; }
    public required int WeightedScore { get; init; }
    public required List<AuditFinding> Findings { get; init; }
    public required List<string> ThoughtLog { get; init; }
}
