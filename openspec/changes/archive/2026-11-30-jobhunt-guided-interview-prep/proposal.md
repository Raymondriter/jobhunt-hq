# Proposal: Guided Interview Prep Process & Self-Paced Rehearsal Mode

## Why
The current Interview Workspace (`/Applications/Interview/{id}`) provides freeform textboxes for pitch and company research, round scheduling, and an AI packet export, but leaves new users staring at blank fields when preparing for a real screen. Turning our proven, fact-locked 6-step interview prep process (4-beat 60-second spoken pitch, requirement-to-evidence & honest gap-bridge map, compensation & logistics guardrails, employer no-live-AI policy checklist, and timed flashcard rehearsal) into a guided workflow lets *any* user run a structured, realistic prep session right inside JobHunt HQ at `$0/month` — with or without an external AI.

## What Changes
- **4-Beat 60-Second Pitch Builder & Timer:** Structured prompts (Current Base, Core Technical Ownership, Standout Proof, Why This Company) plus a client-side 60-second spoken rehearsal timer (CSP-safe, zero external libraries).
- **Requirement-to-Evidence & Honest Gap-Bridge Map:** Extends `PrepAnalysisService` matched/missing skills into an editable evidence & honest-bridge matrix saved on the application and rendered in the Live Call Cheat Sheet and Interview AI Packet.
- **Compensation & Logistics Guardrails:** Auto-generates a calm, customizable salary-band script and logistics card from `SearchProfile` (`PayFloor`, `RemotePreference`, `StandingAnswers`) and the posting's pay range.
- **Pre-Call Readiness & Employer Policy Checklist:** Built-in checklist (mic/camera, Teams/Zoom link, `.ics` added, top 3 questions selected, and an explicit **"Close all AI tools before joining (no-live-AI policy)"** toggle).
- **Self-Guided Timed Flashcard Rehearsal (`$0`, no LLM required):** Interactive 1-question-at-a-time drill mode cycling through the 60-second pitch, each gap bridge, and top-ranked STAR stories with a 90-second STAR timer and self-critique checklist.

## Out of Scope
- Server-hosted LLM mock interviews or audio/video recording/transcription (keeps cost at `$0/month` and respects employer no-live-AI policies).
- Auto-joining calls or scraping interviewer LinkedIn profiles server-side.
