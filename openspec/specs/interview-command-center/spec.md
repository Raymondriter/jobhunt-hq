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
