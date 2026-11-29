## ADDED Requirements

### Requirement: Playwright Browser Smoke Suite in CI
GitHub Actions SHALL execute a headless Chromium Playwright smoke test against a local Kestrel instance before publishing to Azure, asserting zero console/page errors across registration, auto-fill profile, bookmarklet capture, board stage transition, pasted-email interview promotion, live cheat sheet, dark mode toggle, and account purge.

#### Scenario: Blocking deploy on client-side regression
- **WHEN** a commit introduces an uncaught browser JavaScript error or breaks any core user flow
- **THEN** the Playwright smoke step fails the CI workflow before `dotnet publish` runs.
