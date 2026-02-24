using System.Collections.ObjectModel;

namespace SafeHire.Core.State;

public sealed class ThoughtStream
{
    private readonly ILogger<ThoughtStream> _logger;

    public ThoughtStream(ILogger<ThoughtStream> logger)
    {
        _logger = logger;
    }

    public ObservableCollection<string> Thoughts { get; } = [];

    public event Action? Changed;

    public void Add(string thought)
    {
        _logger.LogInformation("Thought: {Thought}", thought);
        Thoughts.Add($"[{DateTimeOffset.Now:HH:mm:ss}] {thought}");
        Changed?.Invoke();
    }

    public void Clear()
    {
        _logger.LogInformation("Thought stream cleared.");
        Thoughts.Clear();
        Changed?.Invoke();
    }
}
