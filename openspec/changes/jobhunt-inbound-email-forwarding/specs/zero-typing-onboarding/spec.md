## ADDED Requirements

### Requirement: Signed Inbound Email Forwarding Webhook
The system SHALL expose `POST /api/v1/inbound/email` authenticated by a shared webhook secret and a per-user `inbound:email` token, parsing forwarded ATS confirmations, rejections, and interview invitations via `EmailParserService` idempotently without downgrading active interviews or requiring Google Gmail OAuth.

#### Scenario: Forwarding an ATS confirmation email via Cloudflare Email Routing
- **WHEN** Cloudflare Email Routing posts a signed forwarded Workable or Lever email for a user's `inbound:email` token
- **THEN** JobHunt HQ upserts the matching application, harvests echoed standing answers, and returns `200 OK` without duplicating on replay.

#### Scenario: Rejecting unsigned or invalid-token webhook payloads
- **WHEN** a request to `POST /api/v1/inbound/email` has an invalid webhook secret or revoked token
- **THEN** the endpoint returns `401 Unauthorized` without modifying any records.
