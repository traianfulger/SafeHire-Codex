# SafeHire High-Level Design (HLD)

## 1. Purpose
SafeHire enables resume-vs-JD auditing while protecting personally identifiable information (PII). It separates identity from capability by masking candidate data before any LLM scoring.

## 2. Design Goals
- Keep candidate identity private during AI analysis.
- Provide transparent, auditable scoring with evidence paths.
- Support batch processing (1-10 resumes + 1 job description).
- Continue operating even when LLM endpoint/model is unavailable.

## 3. System Context
- Frontend/Host: Blazor Web App (Interactive Server)
- Orchestration: C# service layer + Semantic Kernel tool plugin pattern
- Privacy: Deterministic regex masking service
- Text extraction: iText7 (PDF), OpenXML (DOCX), UTF-8 fallback
- Reporting: QuestPDF
- Optional LLM: Gemini `generateContent` API
- Observability: Console logs + persistent LLM trace file

## 4. Main Components
- `Home.razor`
  - File upload UI
  - Run audit trigger
  - Ranking grid + audit paths + thought log
- `AuditOrchestrator`
  - Supervisor/Worker/Critic phases
  - LLM scoring and fallback logic
- `PrivacyService`
  - Redacts email/phone/address/name
  - Stores secure candidate mapping in memory
- `ResumeContextStore`
  - Local searchable masked text store
  - Project-detail drill-down store
- `TextExtractionService`
  - Extracts text from PDF/DOCX/TXT
  - Page-level fault tolerance for problematic PDFs
- `ReportService`
  - Generates downloadable PDF report
- `LlmTraceLogger`
  - Writes full LLM request/response logs to console and file

## 5. End-to-End Flow
1. User uploads candidate resumes and one JD.
2. UI validates size/count and reads file bytes.
3. Orchestrator runs privacy shield for each resume.
4. Orchestrator extracts JD text and builds proof points.
5. Worker loop evaluates each proof point per candidate:
   - Search masked resume text (`SearchResume`)
   - If weak/no hit, drill down (`GetProjectDetails`)
6. Scoring:
   - If Gemini key exists: call Gemini with compact evidence context.
   - If Gemini fails/unavailable: deterministic fallback scoring.
7. Critic pass adjusts weak findings to reduce hallucination risk.
8. Weighted score is computed and candidates are ranked.
9. UI displays ranking + detailed audit paths + thought stream.
10. Optional PDF report export.

## 6. Privacy Hiding (Deterministic Privacy Shield)
### 6.1 What is masked
- Email
- Phone
- Address
- Candidate display name (best-effort first-line name guess)

### 6.2 How masking works
- Regex-based replacement with deterministic placeholders, e.g.:
  - `{{EMAIL_01}}`
  - `{{PHONE_01}}`
  - `{{ADDRESS_01}}`
  - `{{CANDIDATE_01}}`
- Secure in-memory mapping:
  - `ConcurrentDictionary<Guid, CandidateInfo>`
  - Keyed by `CandidateId`

### 6.3 Privacy boundary
Only masked professional text and candidate IDs flow into audit/scoring. Original PII remains local in memory.

## 7. LLM Calling Strategy
### 7.1 Request pattern
Per proof point, SafeHire builds a compact prompt with:
- Candidate ID
- Proof point statement
- Evidence chunks from local tools
- Strict JSON output expectation (`match_score`, `reasoning`, `audit_path`)

### 7.2 Model resolution and retries
- Discovers available models via `GET /v1beta/models`.
- Tries candidate models across both API versions:
  - `v1beta`
  - `v1`
- Handles 404 model-not-found gracefully.

### 7.3 Fallback behavior
If all model attempts fail, SafeHire continues with deterministic scoring and logs fallback reason.

## 8. Observability and Logs
### 8.1 Console logs
- Upload, validation, read progress
- Extraction/masking/orchestration milestones
- Search/drill-down behavior
- LLM request/response traces (full payload and body)

### 8.2 Persistent trace file
- Path: `/Users/admin/Documents/SafeHire-Codex/SafeHire/logs/llm-calls.log`
- Format: JSON-lines with timestamp prefix
- Contains:
  - request payload
  - endpoint + model + API version
  - response status/body
  - model discovery response

## 9. Failure Modes and Handling
- Oversized file -> clear UI error + warning log
- PDF page extraction exception -> skip failed page, continue if any text extracted
- Gemini endpoint/model errors -> retry alternatives, then fallback scoring
- Parsing non-JSON LLM output -> parse fallback scoring

## 10. Architecture Diagram
```mermaid
flowchart LR
    U["User (HR)"] --> UI["Blazor UI\nHome.razor"]
    UI --> ORCH["AuditOrchestrator\nSupervisor/Worker/Critic"]

    UI --> EX["TextExtractionService\nPDF/DOCX/TXT"]
    ORCH --> EX

    ORCH --> PRIV["PrivacyService\nRegex Masking + Alias"]
    PRIV --> MAP["PII Map (In-Memory)\nConcurrentDictionary<Guid, CandidateInfo>"]
    PRIV --> STORE["ResumeContextStore\nMasked Candidate Text + Projects"]

    ORCH --> TOOLS["Resume Tools\nSearchResume / GetProjectDetails"]
    TOOLS --> STORE

    ORCH --> LLM["Gemini API\n(generateContent)"]
    LLM --> ORCH

    ORCH --> SCORE["Weighted Scoring + Critic Validation"]
    SCORE --> UI
    SCORE --> PDF["ReportService\nQuestPDF"]

    ORCH --> TRACE["LlmTraceLogger\nConsole + logs/llm-calls.log"]
```

## 11. Audit Sequence Diagram
```mermaid
sequenceDiagram
    participant HR as User
    participant UI as Blazor UI
    participant O as AuditOrchestrator
    participant P as PrivacyService
    participant X as TextExtraction
    participant S as ResumeContextStore
    participant G as Gemini API
    participant T as LlmTraceLogger

    HR->>UI: Upload resumes + JD
    UI->>O: RunBatchAudit(request)

    loop Each candidate resume
        O->>P: RedactCandidateAsync
        P->>X: ExtractText(resume)
        X-->>P: Raw text
        P-->>O: MaskedDocument + CandidateId
        O->>S: SetCandidateText(masked text)
    end

    O->>X: ExtractText(JD)
    X-->>O: JD text
    O->>O: Build proof points

    loop Each candidate x proof point
        O->>S: SearchResume(query)
        alt weak/no hit
            O->>S: GetProjectDetails(keyword)
        end

        alt Gemini key configured
            O->>T: Log request payload
            O->>G: generateContent
            G-->>O: response
            O->>T: Log response body
        else Gemini unavailable
            O->>O: Deterministic fallback score
        end

        O->>O: Critic cross-validation
    end

    O-->>UI: Ranked results + findings
    UI-->>HR: Grid + audit path + thought log
```
