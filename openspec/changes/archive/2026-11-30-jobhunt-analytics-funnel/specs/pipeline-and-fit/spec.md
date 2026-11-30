## ADDED Requirements

### Requirement: Deterministic Pipeline Analytics and Conversion Funnel
The system SHALL compute per-user conversion funnel metrics (Submitted, Responded, Interview/Screening, Offer), 6-week application velocity, and fit-verdict response rates deterministically in C#, render them on `/dashboard` without external CDN dependencies, and expose them via `GET /api/v1/analytics` (`applications:read`).

#### Scenario: Computing funnel conversion rates and weekly velocity
- **WHEN** a user has 10 submitted applications across recent weeks including 2 interviews and 1 offer
- **THEN** `PipelineAnalyticsService.Compute` reports 10 submitted, 30% interview/offer progression, 6 weekly velocity buckets, and deterministic insights without leaking other users' data.
