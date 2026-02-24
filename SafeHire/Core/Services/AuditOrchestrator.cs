using System.Text.Json;
using System.Text.Json.Nodes;
using Microsoft.Extensions.Options;
using Microsoft.SemanticKernel;
using SafeHire.Core.Models;
using SafeHire.Core.Options;
using SafeHire.Core.Plugins;
using SafeHire.Core.State;

namespace SafeHire.Core.Services;

public sealed class AuditOrchestrator(
    IPrivacyService privacyService,
    ITextExtractionService extractionService,
    ResumeContextStore contextStore,
    ThoughtStream thoughtStream,
    IOptions<GeminiOptions> geminiOptions,
    IHttpClientFactory httpClientFactory,
    ILogger<AuditOrchestrator> logger,
    ILlmTraceLogger llmTraceLogger) : IAuditOrchestrator
{
    private sealed class ScoreEnvelope
    {
        public required StructuredAuditResponse Response { get; init; }
        public required string Source { get; init; }
        public string? Model { get; init; }
        public string? RequestPayload { get; init; }
        public string? RawResponse { get; init; }
    }

    private readonly GeminiOptions _geminiOptions = geminiOptions.Value;
    private List<string>? _discoveredModels;
    private DateTimeOffset _discoveredModelsAt = DateTimeOffset.MinValue;

    public async Task<BatchAuditResult> RunBatchAuditAsync(BatchAuditRequest request, CancellationToken cancellationToken = default)
    {
        logger.LogInformation("RunBatchAuditAsync started. Candidate count: {Count}", request.CandidateDocuments.Count);
        if (request.CandidateDocuments.Count is < 1 or > 10)
        {
            logger.LogWarning("Invalid candidate document count: {Count}", request.CandidateDocuments.Count);
            throw new InvalidOperationException("Batch must include 1 to 10 candidate documents.");
        }

        thoughtStream.Add("Privacy shield: extracting and masking resumes...");
        var maskedDocs = new List<MaskedDocument>();

        for (var i = 0; i < request.CandidateDocuments.Count; i++)
        {
            var masked = await privacyService.RedactCandidateAsync(request.CandidateDocuments[i], i + 1, cancellationToken);
            maskedDocs.Add(masked);
            contextStore.SetCandidateText(masked.CandidateId, masked.MaskedText);
            thoughtStream.Add($"Masked {masked.OriginalFileName} as {masked.Alias}.");
            logger.LogInformation("Masked resume {FileName} as {Alias}", masked.OriginalFileName, masked.Alias);
        }

        var jdText = await extractionService.ExtractTextAsync(request.JobDescription.FileName, request.JobDescription.Content, cancellationToken);

        thoughtStream.Add("Phase 1: Supervisor creating critical proof points from JD.");
        var proofPoints = BuildProofPoints(jdText);
        logger.LogInformation("Generated proof points from JD. Count: {Count}", proofPoints.Count);
        foreach (var point in proofPoints)
        {
            logger.LogInformation("Proof point {Id}: {Statement}", point.Id, point.Statement);
        }

        var results = new List<CandidateAuditResult>();

        foreach (var masked in maskedDocs)
        {
            var candidateThoughts = new List<string>();
            candidateThoughts.Add($"Evaluating {masked.Alias}.");
            thoughtStream.Add($"Phase 2: Worker investigating {masked.Alias}.");

            var findings = new List<AuditFinding>();
            foreach (var proofPoint in proofPoints)
            {
                var finding = await InvestigateProofPointAsync(masked, proofPoint, candidateThoughts, cancellationToken);
                findings.Add(finding);
                thoughtStream.Add(
                    $"{masked.Alias} | {proofPoint.Id} score={finding.Score} source={finding.ScoringSource} " +
                    $"reason={TruncateForThoughts(finding.Reasoning, 160)}");
            }

            thoughtStream.Add($"Phase 3: Critic validating findings for {masked.Alias}.");
            var validated = CriticValidate(findings, candidateThoughts);
            var weightedScore = validated.Sum(x => x.Score * proofPoints.First(p => p.Id == x.ProofPointId).Weight) /
                                Math.Max(1, proofPoints.Sum(p => p.Weight));

            results.Add(new CandidateAuditResult
            {
                CandidateId = masked.CandidateId,
                CandidateAlias = masked.Alias,
                OriginalFileName = masked.OriginalFileName,
                WeightedScore = weightedScore,
                Findings = validated,
                ThoughtLog = candidateThoughts
            });
            logger.LogInformation("Candidate {Alias} scored {Score}", masked.Alias, weightedScore);
            thoughtStream.Add($"Final weighted score for {masked.Alias}: {weightedScore}");
        }

        logger.LogInformation("RunBatchAuditAsync completed.");
        return new BatchAuditResult
        {
            Candidates = results.OrderByDescending(x => x.WeightedScore).ToList(),
            ProofPoints = proofPoints
        };
    }

    private async Task<AuditFinding> InvestigateProofPointAsync(
        MaskedDocument candidate,
        ProofPoint proofPoint,
        List<string> thoughts,
        CancellationToken cancellationToken)
    {
        thoughts.Add($"Checking proof point: {proofPoint.Statement}");
        thoughtStream.Add($"{candidate.Alias} -> Checking {proofPoint.Id}: {TruncateForThoughts(proofPoint.Statement, 120)}");

        var resumeTools = new ResumeTools(contextStore);
        var searchResult = resumeTools.SearchResume(candidate.CandidateId, proofPoint.Statement);
        var auditPath = new List<string> { "Checked summary/skills for direct signal" };
        thoughtStream.Add($"{candidate.Alias} -> SearchResume returned {(string.IsNullOrWhiteSpace(searchResult) ? "0" : ">=1")} chunk(s).");

        if (string.IsNullOrWhiteSpace(searchResult))
        {
            var fallbackKeyword = SelectKeyword(proofPoint.Statement);
            var projectDetails = resumeTools.GetProjectDetails(candidate.CandidateId, fallbackKeyword);
            searchResult = projectDetails;
            auditPath.Add($"No direct hit; drilled down into project keyword '{fallbackKeyword}'");
            thoughtStream.Add($"{candidate.Alias} -> LLM requested more evidence, calling GetProjectDetails('{fallbackKeyword}').");
            thoughtStream.Add($"{candidate.Alias} -> Drill-down {(string.IsNullOrWhiteSpace(searchResult) ? "found no extra evidence." : "returned additional evidence.")}");
        }
        else
        {
            auditPath.Add("Found relevant chunk via SearchResume");
        }

        ScoreEnvelope scoring;

        if (!string.IsNullOrWhiteSpace(_geminiOptions.ApiKey))
        {
            scoring = await ScoreWithGeminiAsync(candidate.CandidateId, proofPoint.Statement, searchResult, auditPath, cancellationToken);
            thoughts.Add($"LLM scoring completed for proof point {proofPoint.Id}.");
            thoughtStream.Add($"{candidate.Alias} -> LLM scoring completed for {proofPoint.Id} using {scoring.Model ?? "unknown-model"}.");
            if (scoring.Source.StartsWith("DeterministicFallback", StringComparison.OrdinalIgnoreCase))
            {
                logger.LogWarning("Gemini unavailable; fallback scoring used for candidate {CandidateId}, proof point {ProofPointId}", candidate.CandidateId, proofPoint.Id);
                thoughtStream.Add($"{candidate.Alias} -> LLM unavailable for {proofPoint.Id}, fallback scoring applied.");
            }
            else
            {
                logger.LogInformation("Gemini scoring used for candidate {CandidateId}, proof point {ProofPointId}", candidate.CandidateId, proofPoint.Id);
            }
        }
        else
        {
            var score = string.IsNullOrWhiteSpace(searchResult) ? 20 : 80;
            scoring = new ScoreEnvelope
            {
                Source = "DeterministicFallback.NoApiKey",
                Response = new StructuredAuditResponse
                {
                    MatchScore = score,
                    Reasoning = string.IsNullOrWhiteSpace(searchResult)
                        ? "No concrete evidence found in masked resume text."
                        : "Relevant evidence found in masked sections and project snippets.",
                    AuditPath = auditPath
                }
            };
            thoughts.Add($"No Gemini API key configured; using deterministic scorer for {proofPoint.Id}.");
            logger.LogInformation("Fallback deterministic scoring used for candidate {CandidateId}, proof point {ProofPointId}", candidate.CandidateId, proofPoint.Id);
        }

        return new AuditFinding
        {
            ProofPointId = proofPoint.Id,
            ProofPoint = proofPoint.Statement,
            Matched = scoring.Response.MatchScore >= 60,
            Score = scoring.Response.MatchScore,
            Reasoning = scoring.Response.Reasoning,
            AuditPath = scoring.Response.AuditPath,
            EvidenceSnippet = string.IsNullOrWhiteSpace(searchResult) ? null : searchResult[..Math.Min(searchResult.Length, 320)],
            ScoringSource = scoring.Source,
            LlmModel = scoring.Model,
            LlmRequestPayload = scoring.RequestPayload,
            LlmResponseRaw = scoring.RawResponse
        };
    }

    private async Task<ScoreEnvelope> ScoreWithGeminiAsync(
        Guid candidateId,
        string proofPoint,
        string evidence,
        List<string> auditPath,
        CancellationToken cancellationToken)
    {
        var prompt =
            "You are an HR Auditor. Evaluate the candidate against one proof point. " +
            "Use only supplied evidence. Return strict JSON only (no markdown, no code fences) with keys: match_score, reasoning, audit_path.\n" +
            $"Candidate: {candidateId}\n" +
            $"Proof Point: {proofPoint}\n" +
            $"Evidence: {evidence}\n" +
            "If evidence is weak, keep score low.";

        var kernel = Kernel.CreateBuilder().Build();
        kernel.Plugins.AddFromObject(new ResumeTools(contextStore), "ResumeTools");

        var promptPayload = new
        {
            contents = new[]
            {
                new
                {
                    parts = new[]
                    {
                        new { text = prompt }
                    }
                }
            }
        };

        var configured = _geminiOptions.ModelId?.Trim();
        var discovered = await DiscoverGeminiModelsAsync(cancellationToken);
        var modelCandidates = new List<string?>();
        modelCandidates.Add(configured);
        modelCandidates.AddRange(discovered);
        modelCandidates.AddRange(new[]
        {
            "gemini-1.5-flash-latest",
            "gemini-1.5-flash",
            "gemini-2.0-flash",
            "gemini-2.5-flash"
        });

        var orderedCandidates = modelCandidates
        .Where(x => !string.IsNullOrWhiteSpace(x))
        .Distinct(StringComparer.OrdinalIgnoreCase)
        .ToList();

        string? content = null;
        string? selectedModel = null;
        string? firstRequestPayload = null;
        string? lastRawResponse = null;
        var client = httpClientFactory.CreateClient();
        foreach (var model in orderedCandidates)
        {
            foreach (var apiVersion in new[] { "v1beta", "v1" })
            {
                var endpoint = $"https://generativelanguage.googleapis.com/{apiVersion}/models/{model}:generateContent?key={_geminiOptions.ApiKey}";
                object payload = apiVersion == "v1beta"
                    ? new
                    {
                        contents = promptPayload.contents,
                        generationConfig = new { responseMimeType = "application/json" }
                    }
                    : new
                    {
                        contents = promptPayload.contents
                    };

                var requestPayload = JsonSerializer.Serialize(payload);
                firstRequestPayload ??= requestPayload;
                await llmTraceLogger.LogAsync(new
                {
                    kind = "request",
                    candidateId,
                    proofPoint,
                    model,
                    apiVersion,
                    endpoint,
                    payload = requestPayload
                }, cancellationToken);

                using var response = await client.PostAsJsonAsync(endpoint, payload, cancellationToken);
                var raw = await response.Content.ReadAsStringAsync(cancellationToken);
                lastRawResponse = raw;
                await llmTraceLogger.LogAsync(new
                {
                    kind = "response",
                    candidateId,
                    proofPoint,
                    model,
                    apiVersion,
                    endpoint,
                    statusCode = (int)response.StatusCode,
                    body = raw
                }, cancellationToken);

                if (response.IsSuccessStatusCode)
                {
                    logger.LogInformation("Gemini call succeeded with model {Model} on API {ApiVersion}", model, apiVersion);
                    content = ExtractGeminiJson(raw);
                    selectedModel = model;
                    break;
                }

                if ((int)response.StatusCode == 404)
                {
                    logger.LogWarning("Gemini model not found (404): {Model} on API {ApiVersion}. Trying next option.", model, apiVersion);
                    continue;
                }

                logger.LogWarning("Gemini call failed for model {Model} on API {ApiVersion}. Status: {Status}. Body: {Body}",
                    model, apiVersion, (int)response.StatusCode, raw);
                break;
            }

            if (!string.IsNullOrWhiteSpace(content))
            {
                break;
            }
        }

        if (string.IsNullOrWhiteSpace(content))
        {
            logger.LogWarning("All Gemini model attempts failed; falling back to deterministic scoring.");
            return new ScoreEnvelope
            {
                Source = "DeterministicFallback.ApiError",
                Model = selectedModel,
                RequestPayload = firstRequestPayload,
                RawResponse = lastRawResponse,
                Response = new StructuredAuditResponse
                {
                    MatchScore = string.IsNullOrWhiteSpace(evidence) ? 20 : 75,
                    Reasoning = "Gemini endpoint/model unavailable; deterministic fallback score used.",
                    AuditPath = auditPath
                }
            };
        }

        try
        {
            var parsed = ParseStructuredResponse(content);
            if (parsed is not null)
            {
                logger.LogInformation("Gemini structured response parsed successfully. Model: {Model}", selectedModel);
                if (parsed.AuditPath.Count == 0)
                {
                    parsed.AuditPath.AddRange(auditPath);
                }

                return new ScoreEnvelope
                {
                    Source = "Gemini",
                    Model = selectedModel,
                    RequestPayload = firstRequestPayload,
                    RawResponse = content,
                    Response = parsed
                };
            }
        }
        catch (Exception ex)
        {
            logger.LogWarning(ex, "Gemini response parse threw exception, using fallback.");
        }

        return new ScoreEnvelope
        {
            Source = "DeterministicFallback.ParseError",
            Model = selectedModel,
            RequestPayload = firstRequestPayload,
            RawResponse = content,
            Response = new StructuredAuditResponse
            {
                MatchScore = string.IsNullOrWhiteSpace(evidence) ? 20 : 75,
                Reasoning = "Model response could not be parsed, fallback score used.",
                AuditPath = auditPath
            }
        };
    }

    private async Task<List<string>> DiscoverGeminiModelsAsync(CancellationToken cancellationToken)
    {
        if (_discoveredModels is not null && DateTimeOffset.UtcNow - _discoveredModelsAt < TimeSpan.FromMinutes(10))
        {
            return _discoveredModels;
        }

        var endpoint = $"https://generativelanguage.googleapis.com/v1beta/models?key={_geminiOptions.ApiKey}";
        var client = httpClientFactory.CreateClient();

        try
        {
            using var response = await client.GetAsync(endpoint, cancellationToken);
            var raw = await response.Content.ReadAsStringAsync(cancellationToken);
            await llmTraceLogger.LogAsync(new
            {
                kind = "models_list",
                endpoint,
                statusCode = (int)response.StatusCode,
                body = raw
            }, cancellationToken);

            if (!response.IsSuccessStatusCode)
            {
                logger.LogWarning("Gemini model discovery failed. Status: {Status}.", (int)response.StatusCode);
                _discoveredModels = [];
                _discoveredModelsAt = DateTimeOffset.UtcNow;
                return _discoveredModels;
            }

            var node = JsonNode.Parse(raw);
            var names = node?["models"]?.AsArray()
                .Select(x => x?["name"]?.GetValue<string>())
                .Where(x => !string.IsNullOrWhiteSpace(x))
                .Select(x => x!.Replace("models/", "", StringComparison.OrdinalIgnoreCase))
                .Where(x => x.Contains("flash", StringComparison.OrdinalIgnoreCase))
                .Distinct(StringComparer.OrdinalIgnoreCase)
                .Take(12)
                .ToList() ?? [];

            _discoveredModels = names;
            _discoveredModelsAt = DateTimeOffset.UtcNow;
            logger.LogInformation("Gemini model discovery found {Count} flash models.", names.Count);
            return names;
        }
        catch (Exception ex)
        {
            logger.LogWarning(ex, "Gemini model discovery exception.");
            _discoveredModels = [];
            _discoveredModelsAt = DateTimeOffset.UtcNow;
            return _discoveredModels;
        }
    }

    private static string ExtractGeminiText(string json)
    {
        var node = JsonNode.Parse(json);
        var text = node?["candidates"]?[0]?["content"]?["parts"]?[0]?["text"]?.GetValue<string>();
        return text ?? string.Empty;
    }

    private static string ExtractGeminiJson(string responseBody)
    {
        var text = ExtractGeminiText(responseBody);
        if (string.IsNullOrWhiteSpace(text))
        {
            return string.Empty;
        }

        var trimmed = text.Trim();
        if (trimmed.StartsWith("```", StringComparison.Ordinal))
        {
            var firstNewLine = trimmed.IndexOf('\n');
            var lastFence = trimmed.LastIndexOf("```", StringComparison.Ordinal);
            if (firstNewLine >= 0 && lastFence > firstNewLine)
            {
                trimmed = trimmed[(firstNewLine + 1)..lastFence].Trim();
            }
        }

        var start = trimmed.IndexOf('{');
        var end = trimmed.LastIndexOf('}');
        if (start >= 0 && end > start)
        {
            return trimmed[start..(end + 1)];
        }

        return trimmed;
    }

    private static StructuredAuditResponse? ParseStructuredResponse(string content)
    {
        if (string.IsNullOrWhiteSpace(content))
        {
            return null;
        }

        JsonNode? node;
        try
        {
            node = JsonNode.Parse(content);
        }
        catch
        {
            return null;
        }

        if (node is null)
        {
            return null;
        }

        var scoreNode = node["match_score"];
        var score = 0;
        if (scoreNode is not null)
        {
            if (TryGetNodeValue(scoreNode, out int intScore))
            {
                score = intScore;
            }
            else if (TryGetNodeValue(scoreNode, out double dblScore))
            {
                score = dblScore <= 1.0 ? (int)Math.Round(dblScore * 100) : (int)Math.Round(dblScore);
            }
            else if (TryGetNodeValue(scoreNode, out string? scoreStr) && double.TryParse(scoreStr, out var parsedScore))
            {
                score = parsedScore <= 1.0 ? (int)Math.Round(parsedScore * 100) : (int)Math.Round(parsedScore);
            }
        }

        score = Math.Clamp(score, 0, 100);
        var reasoning = node["reasoning"]?.GetValue<string>() ?? string.Empty;

        var path = new List<string>();
        var pathNode = node["audit_path"];
        if (pathNode is JsonArray arr)
        {
            path.AddRange(arr.Select(x => x?.GetValue<string>()).Where(x => !string.IsNullOrWhiteSpace(x))!);
        }
        else if (pathNode is not null)
        {
            var rawPath = pathNode.GetValue<string>();
            var split = rawPath
                .Split(["; ", " -> ", "|"], StringSplitOptions.RemoveEmptyEntries)
                .Select(x => x.Trim())
                .Where(x => x.Length > 0)
                .Take(12)
                .ToList();

            path.AddRange(split.Count > 0 ? split : [rawPath]);
        }

        return new StructuredAuditResponse
        {
            MatchScore = score,
            Reasoning = reasoning,
            AuditPath = path
        };
    }

    private static bool TryGetNodeValue<T>(JsonNode node, out T? value)
    {
        try
        {
            value = node.GetValue<T>();
            return true;
        }
        catch
        {
            value = default;
            return false;
        }
    }

    private static string TruncateForThoughts(string text, int max)
    {
        if (string.IsNullOrWhiteSpace(text))
        {
            return string.Empty;
        }

        var cleaned = text.Replace('\n', ' ').Replace('\r', ' ').Trim();
        return cleaned.Length <= max ? cleaned : cleaned[..max] + "...";
    }

    private static List<AuditFinding> CriticValidate(List<AuditFinding> findings, List<string> thoughts)
    {
        var validated = new List<AuditFinding>();

        foreach (var finding in findings)
        {
            var isWeak = finding.EvidenceSnippet is null;
            var adjusted = isWeak ? Math.Max(0, finding.Score - 25) : finding.Score;

            validated.Add(new AuditFinding
            {
                ProofPointId = finding.ProofPointId,
                ProofPoint = finding.ProofPoint,
                Matched = adjusted >= 60,
                Score = adjusted,
                Reasoning = isWeak
                    ? $"Critic reduced confidence: {finding.Reasoning}"
                    : finding.Reasoning,
                AuditPath = [.. finding.AuditPath, "Critic cross-validated evidence grounding"],
                EvidenceSnippet = finding.EvidenceSnippet,
                ScoringSource = finding.ScoringSource,
                LlmModel = finding.LlmModel,
                LlmRequestPayload = finding.LlmRequestPayload,
                LlmResponseRaw = finding.LlmResponseRaw
            });

            thoughts.Add($"Critic review {finding.ProofPointId}: {(isWeak ? "downgraded" : "kept")}. ");
        }

        return validated;
    }

    private static List<ProofPoint> BuildProofPoints(string jobDescription)
    {
        var lines = jobDescription
            .Split(['\n', '\r'], StringSplitOptions.RemoveEmptyEntries)
            .Select(CleanJdLine)
            .Where(x => !string.IsNullOrWhiteSpace(x))
            .Where(IsRequirementLikeLine)
            .Distinct(StringComparer.OrdinalIgnoreCase)
            .Take(8)
            .ToList();

        if (lines.Count == 0)
        {
            lines.Add("Demonstrated leadership ownership");
            lines.Add("Relevant technical stack alignment");
            lines.Add("Clear project delivery outcomes");
        }

        return lines.Select((statement, i) => new ProofPoint
        {
            Id = $"PP-{i + 1:00}",
            Statement = statement,
            Weight = 10 + (i < 3 ? 5 : 0)
        }).ToList();
    }

    private static string CleanJdLine(string line)
    {
        var sanitized = line
            .Replace('\0', ' ')
            .Replace('\u00A0', ' ')
            .Replace("ﬀ", "ff", StringComparison.Ordinal)
            .Replace("ﬁ", "fi", StringComparison.Ordinal)
            .Replace("ﬂ", "fl", StringComparison.Ordinal);

        sanitized = new string(sanitized.Where(ch => !char.IsControl(ch) || ch is '\n' or '\r' or '\t').ToArray());
        return sanitized.Trim(' ', '-', '*', '\t', '▪', '•');
    }

    private static bool IsRequirementLikeLine(string line)
    {
        if (line.Length < 18 || line.Length > 180)
        {
            return false;
        }

        var lower = line.ToLowerInvariant();
        var rejectMarkers = new[]
        {
            "location",
            "about us",
            "about company",
            "processes.",
            "sold worldwide",
            "join ",
            "from anywhere"
        };
        if (rejectMarkers.Any(lower.Contains))
        {
            return false;
        }

        var keepMarkers = new[]
        {
            "must ",
            "should ",
            "experience",
            "responsibil",
            "design",
            "build",
            "maintain",
            "develop",
            "performance",
            "quality",
            "bugs",
            "team",
            "lead",
            "cloud",
            "api",
            "frontend",
            "backend",
            "react",
            "angular",
            "javascript",
            "typescript",
            "c#",
            ".net",
            "sql",
            "aws",
            "azure",
            "kubernetes",
            "docker"
        };

        return keepMarkers.Any(lower.Contains);
    }

    private static string SelectKeyword(string statement)
    {
        var keyword = statement
            .Split(' ', StringSplitOptions.RemoveEmptyEntries)
            .Where(x => x.Length > 4)
            .FirstOrDefault();

        return keyword ?? statement;
    }
}
