namespace SafeHire.Core.Services;

public interface ILlmTraceLogger
{
    Task LogAsync(object entry, CancellationToken cancellationToken = default);
}
