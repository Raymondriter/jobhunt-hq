# interview-command-center Specification

## Purpose
Give candidates a structured multi-round interview workspace, reusable STAR Story Bank, distraction-free Live Call Cheat Sheet (`?live=true`), and fact-locked Interview AI Packets grounded strictly in real experience.

## Requirements

### Requirement: Multi-Round Interview Tracking
The system SHALL store zero or more `InterviewRound` records per `JobApplication` (round number, type, scheduled local date/time, timezone label, duration, meeting URL, interviewers, prep notes, questions to ask, debrief notes, and completion state).

#### Scenario: Promoting an application to Interview
- **WHEN** a user triggers `PromoteToInterview` on an application
- **THEN** its status updates to `Interview`, `DateApplied` defaults to today if unset, and the user lands on `/Applications/Interview/{id}`.

### Requirement: Auto-Ranked STAR Story Bank
The system SHALL store reusable `StoryBankItem` records per user and automatically rank stories by tag and keyword overlap against the current role's posting text and title.

#### Scenario: Opening an interview workspace with matching stories
- **WHEN** a user opens `/Applications/Interview/{id}`
- **THEN** stories whose tags overlap the posting's skills float to the top of the Story Bank list.

### Requirement: Live Call Cheat Sheet HUD
The system SHALL render a compact, print-friendly second-monitor view when `?live=true` is passed to `/Applications/Interview/{id}`, surfacing compensation anchors, focused round logistics, elevator pitch, and matched STAR cues.

#### Scenario: Switching to live cheat sheet mode
- **WHEN** a user navigates to `/Applications/Interview/{id}?live=true`
- **THEN** the workspace renders the distraction-free Live Call Cheat Sheet HUD.

### Requirement: Guided 4-Beat Spoken Pitch and Rehearsal Timer
The system SHALL provide a structured 4-beat 60-second pitch guide (Current Base, Core Ownership, Standout Proof, Why This Company) and a client-side 60-second rehearsal timer on `/Applications/Interview/{id}` without requiring external AI or third-party scripts.

#### Scenario: Rehearsing a 60-second pitch inside the workspace
- **WHEN** a candidate opens the pitch rehearsal timer on `/Applications/Interview/{id}` and starts the countdown
- **THEN** the timer counts down 60 seconds with clear pacing feedback and zero CSP or console errors.

### Requirement: Requirement-to-Evidence and Honest Gap-Bridge Map
The system SHALL generate a starter requirement-to-evidence and honest gap-bridge table from `PrepAnalysisService` matched and missing skills, allow the user to save their real evidence and transferable-experience bridges per application, and include them in both the Live Call Cheat Sheet (`?live=true`) and Interview AI Packet.

#### Scenario: Saving an honest gap bridge for a missing skill
- **WHEN** a candidate records an honest transferable-experience bridge for a posting skill not present on their resume and saves
- **THEN** the saved bridge persists on their account only and appears in `?live=true` and `GET /api/v1/applications/{id}/interview-packet`.

### Requirement: Compensation Guardrails, Policy Checklist, and Timed Flashcard Drill
The system SHALL compute a customizable compensation-anchor script from `SearchProfile.PayFloor` and posting pay fields, display a pre-call readiness checklist including an employer no-live-AI policy reminder, and provide a self-paced timed flashcard drill (90-second STAR timer) cycling through pitch, gap bridges, and top-ranked STAR stories.

#### Scenario: Computing compensation guardrails without fabricating numbers
- **WHEN** a candidate has a saved `PayFloor` and opens an interview workspace for a posting with no listed salary range
- **THEN** the guardrails card prompts them to ask for the employer's budgeted band first and anchors cleanly above their own `PayFloor`.
