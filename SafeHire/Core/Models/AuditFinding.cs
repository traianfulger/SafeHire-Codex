namespace SafeHire.Core.Models;

public sealed class AuditFinding
{
    public required string ProofPointId { get; init; }
    public required string ProofPoint { get; init; }
    public required bool Matched { get; init; }
    public required int Score { get; init; }
    public required string Reasoning { get; init; }
    public required List<string> AuditPath { get; init; }
    public string? EvidenceSnippet { get; init; }
    public string? ScoringSource { get; init; }
    public string? LlmModel { get; init; }
    public string? LlmRequestPayload { get; init; }
    public string? LlmResponseRaw { get; init; }
}
