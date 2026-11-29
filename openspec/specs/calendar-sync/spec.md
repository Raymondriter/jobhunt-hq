# calendar-sync Specification

## Purpose
Allow any user to add individual interview rounds to Google Calendar in one click or subscribe Google, Apple, or Outlook Calendar to a live, revocable read-only `.ics` feed at `$0/month` without Google Calendar OAuth verification.

## Requirements

### Requirement: One-Click Google Calendar Template Link
The system SHALL generate a pre-filled Google Calendar event URL (`BuildGoogleCalendarUrl`) for every scheduled interview round with IANA timezone mapping (`ctz`), duration, meeting link, interviewer, and prep workspace URL.

#### Scenario: Mapping Eastern Time labels to IANA timezone
- **WHEN** a scheduled round has `TimeZoneLabel = "EST"` or `"EST (America/New_York)"`
- **THEN** the generated Google Calendar link includes `ctz=America%2FNew_York`.

### Requirement: Subscribable Read-Only iCalendar Feed
The system SHALL expose `GET /calendar/feed/{key}.ics` authenticated exclusively by a non-revoked `ApiToken` carrying the `calendar:read` scope, emitting upcoming/completed interview rounds (with a 30-minute `VALARM` reminder on incomplete rounds) and open application follow-up due dates while excluding closed statuses (`Rejected`, `Ghosted`, `Withdrawn`).

#### Scenario: Rejecting non-calendar or revoked tokens
- **WHEN** a client requests `/calendar/feed/{key}.ics` with a revoked token or a token lacking `calendar:read`
- **THEN** the endpoint returns `404 Not Found`.
