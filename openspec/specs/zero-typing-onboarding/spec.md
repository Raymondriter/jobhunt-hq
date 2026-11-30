# zero-typing-onboarding Specification

## Purpose
Enable new users to populate their search profile and build a tracked pipeline with minimal manual typing at `$0/month` server cost via resume PDF extraction, LinkedIn bookmarklet capture, GitHub handle import, bulk URL capture, and pasted ATS emails.

## Requirements

### Requirement: Smart Browser Bookmarklet
The system SHALL provide a zero-install browser bookmarklet that detects whether the user is viewing their own LinkedIn profile (`linkedin.com/in/...`) or a job posting and routes pre-filled fields to `/Profile/ImportFromPage` or `/Applications/AddPosting` without auto-saving.

#### Scenario: Capturing a job posting via bookmarklet
- **WHEN** a user clicks the bookmarklet on a job posting page
- **THEN** `/Applications/AddPosting` opens pre-filled with URL, company, role title, location, and description for review before saving.

#### Scenario: Capturing a LinkedIn profile via bookmarklet
- **WHEN** a user clicks the bookmarklet on `linkedin.com/in/...`
- **THEN** `/Profile/ImportFromPage` extracts headline, location, and skills and pre-fills `/Profile/Edit` for 1-click confirmation.

### Requirement: One-Click Profile Auto-Fill Sources
The system SHALL allow users to populate `TargetRoles`, `MustHaves`, `RemotePreference`, and `StandingAnswers` from an uploaded resume PDF (`POST /Profile/AutoFillFromResume`), a public GitHub username (`POST /Profile/ImportFromGitHub`), or their own saved/applied jobs (`POST /Profile/AutoFillFromApplications`).

#### Scenario: Auto-filling from resume PDF
- **WHEN** a user with an uploaded resume PDF triggers `AutoFillFromResume`
- **THEN** extracted technical skills and suggested role titles merge into their `SearchProfile` without erasing existing custom entries.

### Requirement: Paste-Any-Job-Email Quick Updater
The system SHALL deterministically parse pasted confirmation, rejection, and interview invitation emails (Workday, Lever, Ashby, Workable, Greenhouse, NEOGOV, Teams/Zoom) via `POST /Import/ParseEmail`, update or create the matching application without downgrading active interviews, and passively harvest echoed Q&A pairs into `StandingAnswers`.

#### Scenario: Pasting a Microsoft Teams interview invite
- **WHEN** a user pastes a confirmed interview email containing date, time, duration, and Teams URL
- **THEN** the application is created or promoted to `Interview`, an `InterviewRound` is scheduled, and the user is redirected to `/Applications/Interview/{id}`.

### Requirement: Signed Inbound Email Forwarding Webhook
The system SHALL expose `POST /api/v1/inbound/email` authenticated by a shared webhook secret and a per-user `inbound:email` token, parsing forwarded ATS confirmations, rejections, and interview invitations via `EmailParserService` idempotently without downgrading active interviews or requiring Google Gmail OAuth.

#### Scenario: Forwarding an ATS confirmation email via Cloudflare Email Routing
- **WHEN** Cloudflare Email Routing posts a signed forwarded Workable or Lever email for a user's `inbound:email` token
- **THEN** JobHunt HQ upserts the matching application, harvests echoed standing answers, and returns `200 OK` without duplicating on replay.

#### Scenario: Rejecting unsigned or invalid-token webhook payloads
- **WHEN** a request to `POST /api/v1/inbound/email` has an invalid webhook secret or revoked token
- **THEN** the endpoint returns `401 Unauthorized` without modifying any records.
