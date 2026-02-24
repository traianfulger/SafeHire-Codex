namespace SafeHire.Core.State;

public sealed class ResumeContextStore(ILogger<ResumeContextStore> logger)
{
    private readonly Dictionary<Guid, string> _candidateText = new();
    private readonly Dictionary<Guid, Dictionary<string, string>> _projectIndex = new();

    public void SetCandidateText(Guid candidateId, string maskedText)
    {
        _candidateText[candidateId] = maskedText;
        _projectIndex[candidateId] = BuildProjectIndex(maskedText);
        logger.LogInformation("Context stored for candidate {CandidateId}. Text chars: {Length}, project sections: {Projects}",
            candidateId, maskedText.Length, _projectIndex[candidateId].Count);
    }

    public string GetCandidateText(Guid candidateId)
    {
        return _candidateText.TryGetValue(candidateId, out var text) ? text : string.Empty;
    }

    public string Search(Guid candidateId, string query)
    {
        logger.LogInformation("SearchResume called. Candidate: {CandidateId}, query: {Query}", candidateId, query);
        var text = GetCandidateText(candidateId);
        if (string.IsNullOrWhiteSpace(text))
        {
            logger.LogWarning("SearchResume returned empty because no candidate text exists for {CandidateId}", candidateId);
            return string.Empty;
        }

        var tokens = ExtractTokens(query);
        var chunks = text
            .Split(["\n\n"], StringSplitOptions.RemoveEmptyEntries)
            .Select(x => x.Trim())
            .Select(chunk => new
            {
                Chunk = chunk,
                Score = tokens.Count(token => chunk.Contains(token, StringComparison.OrdinalIgnoreCase))
            })
            .Where(x => x.Score > 0)
            .OrderByDescending(x => x.Score)
            .Take(5)
            .Select(x => x.Chunk)
            .ToList();

        var result = chunks.Count == 0 ? string.Empty : string.Join("\n---\n", chunks);
        logger.LogInformation("SearchResume completed. Candidate: {CandidateId}, tokens: {TokenCount}, hits: {Hits}",
            candidateId, tokens.Count, chunks.Count);
        return result;
    }

    public string GetProjectDetails(Guid candidateId, string projectKeyword)
    {
        logger.LogInformation("GetProjectDetails called. Candidate: {CandidateId}, keyword: {Keyword}", candidateId, projectKeyword);
        if (!_projectIndex.TryGetValue(candidateId, out var projects))
        {
            logger.LogWarning("GetProjectDetails has no project index for candidate {CandidateId}", candidateId);
            return string.Empty;
        }

        foreach (var (name, body) in projects)
        {
            if (name.Contains(projectKeyword, StringComparison.OrdinalIgnoreCase))
            {
                logger.LogInformation("GetProjectDetails matched project {ProjectName} for candidate {CandidateId}", name, candidateId);
                return body;
            }
        }

        logger.LogInformation("GetProjectDetails found no match for candidate {CandidateId}", candidateId);
        return string.Empty;
    }

    private static Dictionary<string, string> BuildProjectIndex(string text)
    {
        var sections = text.Split(["Project", "PROJECT", "Experience", "EXPERIENCE"], StringSplitOptions.RemoveEmptyEntries);
        var map = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);

        foreach (var section in sections)
        {
            var lines = section.Split(['\n', '\r'], StringSplitOptions.RemoveEmptyEntries)
                .Select(x => x.Trim())
                .ToList();
            if (lines.Count == 0)
            {
                continue;
            }

            var title = lines[0].Length > 50 ? lines[0][..50] : lines[0];
            map[title] = string.Join(Environment.NewLine, lines.Take(12));
        }

        return map;
    }

    private static List<string> ExtractTokens(string query)
    {
        return query
            .Split([' ', ',', '.', ';', ':', '/', '(', ')', '[', ']', '-', '–', '_', '\t'], StringSplitOptions.RemoveEmptyEntries)
            .Select(x => x.Trim())
            .Where(x => x.Length >= 4)
            .Select(x => x.ToLowerInvariant())
            .Distinct()
            .ToList();
    }
}
