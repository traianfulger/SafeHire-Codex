namespace SafeHire.Core.Models;

public sealed class MaskedDocument
{
    public required Guid CandidateId { get; init; }
    public required string Alias { get; init; }
    public required string OriginalFileName { get; init; }
    public required string MaskedText { get; init; }
    public required IReadOnlyDictionary<string, string> RedactionMap { get; init; }
}
