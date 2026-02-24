# SafeHire Private Agentic Auditor

SafeHire is a Blazor-based private HR auditing system that separates personal identity from professional capability using a deterministic privacy shield plus an agentic RAG audit loop.

## Implemented Stack
- Host: Blazor Web App (Interactive Server)
- Agent orchestration: Microsoft Semantic Kernel
- Privacy engine: Regex deterministic masking in C#
- Intelligence: Gemini 1.5 Flash integration (optional key)
- PDF/DocX ingestion: iText7 + OpenXML
- Reporting: QuestPDF

## Key Features
- Batch ingestion: `1-10` resumes + `1` JD
- Deterministic privacy masking:
  - email
  - phone
  - address
  - alias injection (`{{CANDIDATE_01}}`)
- Hierarchical audit phases:
  - Supervisor planning (proof points)
  - Worker investigation (SearchResume + GetProjectDetails)
  - Critic cross-validation
- Interactive outputs:
  - Weighted ranking grid
  - Streaming thought log
  - Transparent audit path details
- Exportable offline PDF report

## Docs
- HLD: `/Users/admin/Documents/SafeHire-Codex/SafeHire/docs/HLD.md`
- Architecture diagram: `/Users/admin/Documents/SafeHire-Codex/SafeHire/docs/ARCHITECTURE.md`
- How to use: `/Users/admin/Documents/SafeHire-Codex/SafeHire/docs/USAGE.md`
