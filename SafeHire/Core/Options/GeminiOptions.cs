namespace SafeHire.Core.Options;

public sealed class GeminiOptions
{
    public const string SectionName = "Gemini";

    public string ModelId { get; set; } = "gemini-1.5-flash";
    public string ApiKey { get; set; } = string.Empty;
}
