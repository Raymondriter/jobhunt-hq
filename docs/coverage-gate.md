# Coverage gate

CI fails when line or branch coverage falls below the floors in `coverage-threshold.json`.

- **Tooling (all free/OSS):** `coverlet.collector` (xUnit test project) + `coverage.runsettings` + `scripts/check_coverage.py` (stdlib Python). No Codecov or other hosted service.
- **Scope:** hand-written code in `JobHuntHQ` and `JobHuntHQ.Functions`. Razor views (`*.cshtml`), EF `Migrations/`, `obj/` and generated files are excluded.
- **Where it runs:** `pr-quality-gate.yml` on every PR to `main`, and the build job of `main_app-jobtracker-riter.yml` before deploy. Result and least-covered files are in the job summary; the Cobertura XML is a workflow artifact.
- **Run locally:**
  ```bash
  dotnet test JobHuntHQ.Tests/JobHuntHQ.Tests.csproj -c Release --settings coverage.runsettings --results-directory ./TestResults
  python3 scripts/check_coverage.py "$(find TestResults -name coverage.cobertura.xml | head -n 1)"
  ```

## Baseline (41eb233 + coverage-gate, re-measured 2026-12-02)

After merging Interview Vault (`41eb233`) into this branch. Two local coverlet runs were identical.

| | Measured | Floor |
|---|---|---|
| Line | 30.24% (1670/5522) | 29.7% |
| Branch | 23.92% (626/2616) | 23.4% |

Previous floor (c290693, 2026-12-01): line 29.54% / 29.0%, branch 23.17% / 22.0%. Floors only go up.

## Ratchet plan

1. Floors never go down. Any PR that raises measured coverage by 2+ points bumps the floors to just below the new value (the script prints a hint when the gap is 3+ points).
2. Milestones: 40% line / 30% branch, then 50% / 40%, then 60% / 50%.
3. Priority areas (0% today): `Controllers/ApplicationsController`, `ProfileController`, `ImportController`, `ResumesController`, `InterviewsController`, `BoardController`, `Services/AtsInfo`. Then `AiPacketService` (~1%) and `HomeController` (~8%). Controller integration tests via `WebApplicationFactory` (already used in `JobHuntHQ.Tests/Integration`) are the cheapest path.
4. Once controllers reach ~50%, consider per-file floors for security-critical code (`ApiV1Controller`, `UserDataPurgeService`, `PostingFetchService`).
5. The Playwright E2E smoke test exercises many controllers but is not counted in coverage; do not rely on it for the floor.
