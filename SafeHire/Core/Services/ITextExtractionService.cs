namespace SafeHire.Core.Services;

public interface ITextExtractionService
{
    Task<string> ExtractTextAsync(string fileName, byte[] content, CancellationToken cancellationToken = default);
}
