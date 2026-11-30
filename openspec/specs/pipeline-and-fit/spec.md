# pipeline-and-fit Specification

## Purpose
Provide a multi-user job application pipeline (`Saved`, `Applied`, `Screening`, `Interview`, `Offer`, `Rejected`, `Ghosted`, `Withdrawn`) with deterministic fit scoring, resume-vs-posting skill overlap, and fact-locked bring-your-own-AI packets while strictly honoring the never-submit invariant.

## Requirements

### Requirement: Deterministic Fit Check
The system SHALL evaluate each captured posting deterministically against the signed-in user's `SearchProfile` (`SkipCompanies`, `DealBreakers`, `PayFloor`, `MustHaves`, `TargetRoles`) without external AI calls and record both a verdict (`Blocked`, `Poor fit`, `Possible`, `Strong fit`, `Not checked`) and plain-language reasons.

#### Scenario: Skip company or deal-breaker blocks a posting
- **WHEN** a posting's company matches `SkipCompanies` or its text contains a `DealBreakers` keyword
- **THEN** the fit check returns `Blocked` with `Blocked = true` and explains the blocking rule.

#### Scenario: Strong fit when criteria and pay floor align
- **WHEN** a posting matches `TargetRoles`, `MustHaves`, and has `PayMin` at or above `PayFloor` with no blockers
- **THEN** the fit check returns `Strong fit` with a score of at least 3.

### Requirement: Zero-Cost Resume-vs-Posting Skill Match
The system SHALL compare posting text against the user's extracted resume PDF text using boundary-aware skill matching so users see `%` overlap, covered skills, and missing keywords without copy-pasting into an external AI.

#### Scenario: Boundary-safe keyword matching
- **WHEN** posting text contains `"going"` alongside `"C#"` and `"Azure"` and the resume mentions `"C#"` and `"Azure"`
- **THEN** `"C#"` and `"Azure"` appear in `MatchedSkills` and `"Go"` is not falsely detected.

### Requirement: Never-Submit Fact-Locked AI Packets
The system SHALL export self-contained Markdown and JSON packets (`packetVersion: 2`) containing only stored user facts, posting details, standing answers, and resume text, and SHALL NEVER submit an application on the user's behalf.

#### Scenario: Application status transitions on Board
- **WHEN** a user drags or moves a card on `/Board` to `Applied` and `DateApplied` is empty
- **THEN** the system records today's date in `DateApplied` and persists the new status.

### Requirement: Deterministic Pipeline Analytics and Conversion Funnel
The system SHALL compute per-user conversion funnel metrics (Submitted, Responded, Interview/Screening, Offer), 6-week application velocity, and fit-verdict response rates deterministically in C#, render them on `/dashboard` without external CDN dependencies, and expose them via `GET /api/v1/analytics` (`applications:read`).

#### Scenario: Computing funnel conversion rates and weekly velocity
- **WHEN** a user has 10 submitted applications across recent weeks including 2 interviews and 1 offer
- **THEN** `PipelineAnalyticsService.Compute` reports 10 submitted, 30% interview/offer progression, 6 weekly velocity buckets, and deterministic insights without leaking other users' data.
