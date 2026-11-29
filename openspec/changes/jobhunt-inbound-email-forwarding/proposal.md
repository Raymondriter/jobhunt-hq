# Proposal: Inbound Email Auto-Forwarding Webhook (Cloudflare Email Routing)

## Why
Outside users cannot connect Gmail OAuth without JobHunt HQ paying for Google's annual CASA Tier 2 security audit. Giving each user a private forwarding address (`track+<token>@<custom-domain>`) backed by free Cloudflare Email Routing lets users set one Gmail forwarding rule and automatically sync all ATS confirmations, rejections, and interview invites forever at `$0/month` operational cost.

## What Changes
- Add a signed inbound webhook endpoint (`POST /api/v1/inbound/email`) guarded by a shared webhook secret + per-user `inbound:email` token prefix.
- Pipe parsed subject/from/body directly into `EmailParserService` + idempotent upsert logic (never downgrading active Interviews/Offers, passively harvesting Standing Answers).
- Document the 1-file Cloudflare Email Worker setup and add full integration + replay tests in `JobHuntHQ.Tests`.

## Out of Scope
- Buying a custom domain automatically (requires owner decision) or implementing Google CASA Gmail OAuth.
