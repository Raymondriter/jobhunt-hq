# Tasks

- [ ] 1. Add a self-contained Playwright smoke test script under `tests/e2e/smoke.mjs` targeting `http://127.0.0.1:5229` with an ephemeral SQLite DB.
- [ ] 2. Assert zero `console.error` / `pageerror` events and verify core flows (register, auto-fill profile, bookmarklet capture, board stage move, email paste to interview, live cheat sheet, dark mode toggle, account purge).
- [ ] 3. Add a non-flaky CI step in `.github/workflows/main_app-jobtracker-riter.yml` that runs the smoke test after `dotnet test` and before `dotnet publish`.
- [ ] 4. Run `openspec validate --strict` and `dotnet test JobHuntHQ.Tests/JobHuntHQ.Tests.csproj --configuration Release` before archiving.
