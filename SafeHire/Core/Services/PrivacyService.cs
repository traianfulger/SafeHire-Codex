using System.Collections.Concurrent;
using System.Text.RegularExpressions;
using SafeHire.Core.Models;

namespace SafeHire.Core.Services;

public sealed partial class PrivacyService(ITextExtractionService extractionService, ILogger<PrivacyService> logger) : IPrivacyService
{
    private readonly ConcurrentDictionary<Guid, CandidateInfo> _candidateStore = new();

    public async Task<MaskedDocument> RedactCandidateAsync(InputDocument source, int candidateIndex, CancellationToken cancellationToken = default)
    {
        logger.LogInformation("Starting privacy redaction for {FileName}, candidate index {Index}", source.FileName, candidateIndex);
        var candidateId = Guid.NewGuid();
        var alias = $"{{{{CANDIDATE_{candidateIndex:00}}}}}";

        var rawText = await extractionService.ExtractTextAsync(source.FileName, source.Content, cancellationToken);

        var redactionMap = new Dictionary<string, string>();
        var masked = rawText;

        masked = ApplyMask(masked, EmailRegex(), "EMAIL", redactionMap);
        masked = ApplyMask(masked, PhoneRegex(), "PHONE", redactionMap);
        masked = ApplyMask(masked, AddressRegex(), "ADDRESS", redactionMap);

        var candidateInfo = new CandidateInfo
        {
            CandidateId = candidateId,
            Alias = alias,
            OriginalFileName = source.FileName,
            FullName = GuessName(rawText),
            Email = redactionMap.Where(x => x.Key.StartsWith("EMAIL_")).Select(x => x.Value).FirstOrDefault(),
            Phone = redactionMap.Where(x => x.Key.StartsWith("PHONE_")).Select(x => x.Value).FirstOrDefault(),
            Address = redactionMap.Where(x => x.Key.StartsWith("ADDRESS_")).Select(x => x.Value).FirstOrDefault()
        };

        _candidateStore[candidateId] = candidateInfo;

        if (!string.IsNullOrWhiteSpace(candidateInfo.FullName))
        {
            masked = masked.Replace(candidateInfo.FullName, alias, StringComparison.OrdinalIgnoreCase);
        }

        logger.LogInformation(
            "Redaction complete for {Alias}. Email masks: {Emails}, Phone masks: {Phones}, Address masks: {Addresses}",
            alias,
            redactionMap.Keys.Count(k => k.StartsWith("{{EMAIL_", StringComparison.Ordinal)),
            redactionMap.Keys.Count(k => k.StartsWith("{{PHONE_", StringComparison.Ordinal)),
            redactionMap.Keys.Count(k => k.StartsWith("{{ADDRESS_", StringComparison.Ordinal)));

        return new MaskedDocument
        {
            CandidateId = candidateId,
            Alias = alias,
            OriginalFileName = source.FileName,
            MaskedText = masked,
            RedactionMap = redactionMap
        };
    }

    public CandidateInfo? ResolveCandidate(Guid candidateId)
    {
        _candidateStore.TryGetValue(candidateId, out var info);
        logger.LogInformation("ResolveCandidate called for {CandidateId}. Found: {Found}", candidateId, info is not null);
        return info;
    }

    private static string ApplyMask(string input, Regex regex, string label, Dictionary<string, string> redactionMap)
    {
        var count = 0;

        return regex.Replace(input, m =>
        {
            count++;
            var token = $"{{{{{label}_{count:00}}}}}";
            redactionMap[token] = m.Value;
            return token;
        });
    }

    private static string? GuessName(string text)
    {
        var firstLine = text
            .Split(new[] { '\r', '\n' }, StringSplitOptions.RemoveEmptyEntries)
            .Select(x => x.Trim())
            .FirstOrDefault();

        if (string.IsNullOrWhiteSpace(firstLine) || firstLine.Length > 60)
        {
            return null;
        }

        return firstLine;
    }

    [GeneratedRegex(@"(?i)\b[A-Z0-9._%+-]+@[A-Z0-9.-]+\.[A-Z]{2,}\b", RegexOptions.Compiled)]
    private static partial Regex EmailRegex();

    [GeneratedRegex(@"(?<!\d)(?:\+?1[-.\s]?)?(?:\(?\d{3}\)?[-.\s]?)\d{3}[-.\s]?\d{4}(?!\d)", RegexOptions.Compiled)]
    private static partial Regex PhoneRegex();

    [GeneratedRegex(@"\b\d{1,6}\s+[A-Za-z0-9.\-\s]+(?:Street|St|Avenue|Ave|Road|Rd|Lane|Ln|Drive|Dr|Blvd|Boulevard|Way|Court|Ct)\b", RegexOptions.Compiled | RegexOptions.IgnoreCase)]
    private static partial Regex AddressRegex();
}
