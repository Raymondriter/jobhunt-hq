# security-and-testing Specification

## Purpose
Guarantee enterprise-grade HTTP security headers, SSRF protection, strict multi-tenant isolation, orphan-free account deletion, observability probes, and a mandatory automated CI test gate on every push to `main`.

## Requirements

### Requirement: Enterprise HTTP Security Headers and Health Probes
The system SHALL attach `X-Correlation-Id`, `X-Content-Type-Options: nosniff`, `X-Frame-Options: DENY`, `Referrer-Policy`, `Permissions-Policy`, and `Content-Security-Policy` to every response, serve `/healthz` without touching the database, serve `/readyz` to verify DB connectivity, and render branded 404/503 status pages.

#### Scenario: Liveness probe succeeds with security headers
- **WHEN** a client requests `GET /healthz`
- **THEN** the response returns `200 OK` with JSON status and all required security headers.

### Requirement: SSRF Guard on Posting URL Fetcher
The system SHALL reject non-HTTP(S) schemes, embedded URL credentials, loopback, RFC 1918 private networks, link-local / cloud metadata (`169.254.169.254`), and unsafe redirect hops in `PostingFetchService`.

#### Scenario: Blocking cloud metadata and loopback URLs
- **WHEN** `PostingFetchService.FetchAsync` is called with `http://169.254.169.254/metadata/instance` or `http://127.0.0.1:8080/`
- **THEN** the fetch fails safely without issuing an outbound request.

### Requirement: Orphan-Free Account Purge and CI Quality Gate
The system SHALL delete all `UserId`-keyed rows and stored resume blobs via `UserDataPurgeService` on account closure without affecting other users, and GitHub Actions SHALL run `dotnet test JobHuntHQ.Tests/JobHuntHQ.Tests.csproj --configuration Release` before publishing to Azure.

#### Scenario: Purging one user preserves other tenants
- **WHEN** `UserDataPurgeService.PurgeUserDataAsync` runs for User A
- **THEN** all of User A's rows and blobs are removed and User B's rows and blobs remain intact.

### Requirement: Playwright Browser Smoke Suite in CI
GitHub Actions SHALL execute a headless Chromium Playwright smoke test against a local Kestrel instance before publishing to Azure, asserting zero console/page errors across registration, auto-fill profile, bookmarklet capture, board stage transition, pasted-email interview promotion, live cheat sheet, dark mode toggle, and account purge.

#### Scenario: Blocking deploy on client-side regression
- **WHEN** a commit introduces an uncaught browser JavaScript error or breaks any core user flow
- **THEN** the Playwright smoke step fails the CI workflow before `dotnet publish` runs.
