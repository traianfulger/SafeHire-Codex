namespace SafeHire.Core.Models;

public sealed class CandidateInfo
{
    public required Guid CandidateId { get; init; }
    public required string Alias { get; init; }
    public required string OriginalFileName { get; init; }
    public string? FullName { get; set; }
    public string? Email { get; set; }
    public string? Phone { get; set; }
    public string? Address { get; set; }
}
