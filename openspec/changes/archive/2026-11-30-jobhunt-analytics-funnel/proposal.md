# Proposal: Interactive Search Analytics & Conversion Funnel

## Why
Users running a 50–100+ application search need immediate visibility into their conversion funnel (Submitted → Responded → Interview → Offer), weekly application velocity, and which fit verdicts actually earn responses — without paying for external BI tools or breaking our strict CSP.

## What Changes
- Add `PipelineAnalyticsService` computing funnel conversion rates, 6-week application velocity, fit-verdict response breakdown, and factual pipeline insights deterministically in C# (`$0/mo`).
- Render a clean, responsive, Dark-Mode-compatible analytics card on `/dashboard` using pure HTML/CSS bars (zero external JS/CDN dependencies).
- Expose `GET /api/v1/analytics` (`applications:read`) and document it in `/api/v1/openapi.json`.
- Add unit + integration tests in `JobHuntHQ.Tests`.
