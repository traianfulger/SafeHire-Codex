# SafeHire Main Flow Diagram

```mermaid
flowchart TD
    A["Upload: 1-10 Resumes + 1 JD"] --> B["UI Validation (count/size/type)"]
    B --> C["Text Extraction Service (PDF/DOCX/TXT)"]
    C --> D["Privacy Shield (Regex Redaction)"]
    D --> E["Masked Resume + Candidate Alias"]
    D --> F["Secure PII Map (In-Memory)"]

    E --> G["ResumeContextStore"]
    C --> H["JD Text"]

    H --> I["Supervisor: Build Proof Points"]
    I --> J["Worker Loop Per Candidate x Proof Point"]

    J --> K["Tool: SearchResume(query)"]
    K --> L{"Evidence found?"}
    L -- "No" --> M["Tool: GetProjectDetails(keyword)"]
    L -- "Yes" --> N["Context Compaction (top chunks)"]
    M --> N

    N --> O{"Gemini API Key configured?"}
    O -- "Yes" --> P["LLM Call: generateContent (v1beta/v1, model retries)"]
    O -- "No" --> Q["Deterministic Scoring Fallback"]
    P --> R{"LLM call success?"}
    R -- "No" --> Q
    R -- "Yes" --> S["Parse Strict JSON: match_score/reasoning/audit_path"]
    Q --> T["Critic Cross-Validation"]
    S --> T

    T --> U["Weighted Candidate Score"]
    U --> V["Ranking Grid + Audit Paths + Thought Log (UI)"]
    U --> W["QuestPDF Report Export"]

    P --> X["LLM Trace Logger"]
    X --> Y["Console Logs"]
    X --> Z["logs/llm-calls.log"]
```
