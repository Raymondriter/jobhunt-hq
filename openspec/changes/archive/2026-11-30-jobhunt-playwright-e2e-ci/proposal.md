# Proposal: Playwright End-to-End Browser Smoke Tests in CI

## Why
`JobHuntHQ.Tests` currently validates unit logic, SSRF/purge security, and HTTP API integration via `WebApplicationFactory`, but does not yet run a real browser pass in GitHub Actions to catch Razor JS/DOM regressions, Dark Mode toggle issues, or broken client-side interactions before Azure deploy.

## What Changes
- Add a lightweight Playwright smoke test script running against a local Kestrel instance (Development SQLite) inside `.github/workflows/main_app-jobtracker-riter.yml`.
- Verify zero console/page errors across Register → Upload Resume → Auto-Fill Profile → Bookmarklet AddPosting → Prepare Skill Match → Board Move → Email Paste → Interview Workspace → Live Cheat Sheet → Account Purge.
- Keep cost strictly `$0/month` using public GitHub Actions runners.

## Out of Scope
- Testing against live Azure production or using real user credentials/data.
