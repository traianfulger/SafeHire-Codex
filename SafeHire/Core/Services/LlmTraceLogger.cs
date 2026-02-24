using System.Text.Json;
using System.Threading;

namespace SafeHire.Core.Services;

public sealed class LlmTraceLogger(IHostEnvironment hostEnvironment, ILogger<LlmTraceLogger> logger) : ILlmTraceLogger
{
    private static readonly SemaphoreSlim Gate = new(1, 1);
    private readonly string _logFilePath = Path.Combine(hostEnvironment.ContentRootPath, "logs", "llm-calls.log");

    public async Task LogAsync(object entry, CancellationToken cancellationToken = default)
    {
        var line = JsonSerializer.Serialize(entry);
        var formatted = $"{DateTimeOffset.UtcNow:O} {line}";

        logger.LogInformation("LLM TRACE {Trace}", formatted);

        var dir = Path.GetDirectoryName(_logFilePath)!;
        Directory.CreateDirectory(dir);

        await Gate.WaitAsync(cancellationToken);
        try
        {
            await File.AppendAllTextAsync(_logFilePath, formatted + Environment.NewLine, cancellationToken);
        }
        finally
        {
            Gate.Release();
        }
    }
}
