using System.Text.Json.Serialization;

namespace SafeHire.Core.Models;

public sealed class StructuredAuditResponse
{
    [JsonPropertyName("match_score")]
    public int MatchScore { get; init; }

    [JsonPropertyName("reasoning")]
    public string Reasoning { get; init; } = string.Empty;

    [JsonPropertyName("audit_path")]
    public List<string> AuditPath { get; init; } = [];
}
