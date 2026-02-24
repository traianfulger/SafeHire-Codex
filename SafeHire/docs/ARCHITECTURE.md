# SafeHire Architecture (Hierarchical Agentic RAG + Privacy Shield)

```mermaid
flowchart LR
    A["Batch Upload\n1-10 Resumes + 1 JD"] --> B["Text Extraction\nPDF/DOCX/TXT"]
    B --> C["Deterministic Privacy Shield\nRegex PII Redaction"]
    C --> D["Masked Resume Store\nCandidate_ID + Alias"]
    C --> E["Secure Mapping Store\nConcurrentDictionary<Guid, CandidateInfo>"]

    F["Supervisor Agent\nBuild Critical Proof Points from JD"] --> G["Worker Agent Loop\nReAct + Tool Calls"]
    D --> G

    G --> H["Tool: SearchResume(query)"]
    G --> I["Tool: GetProjectDetails(projectKeyword)"]
    H --> J["Context Compaction\nOnly relevant chunks"]
    I --> J

    J --> K["Gemini 1.5 Flash\nStructured JSON Output"]
    K --> L["Critic Agent\nCross-Validation / Hallucination Check"]
    L --> M["Weighted Candidate Scores"]

    M --> N["Interactive Blazor UI\nRanking Grid + Streaming Thought Log + Audit Path"]
    M --> O["QuestPDF Report Service\nOffline PDF"]
```

## Security Boundary
- Only masked professional text and `Candidate_ID` are sent to LLM calls.
- Original PII stays local in `PrivacyService` memory map (`ConcurrentDictionary<Guid, CandidateInfo>`).
