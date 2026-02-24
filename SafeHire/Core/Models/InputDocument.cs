namespace SafeHire.Core.Models;

public sealed class InputDocument
{
    public required string FileName { get; init; }
    public required byte[] Content { get; init; }
}
