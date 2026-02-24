namespace SafeHire.Core.Models;

public sealed class ProofPoint
{
    public required string Id { get; init; }
    public required string Statement { get; init; }
    public int Weight { get; init; } = 10;
}
