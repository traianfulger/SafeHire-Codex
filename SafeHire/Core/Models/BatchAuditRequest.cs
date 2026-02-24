namespace SafeHire.Core.Models;

public sealed class BatchAuditRequest
{
    public required List<InputDocument> CandidateDocuments { get; init; }
    public required InputDocument JobDescription { get; init; }
}
