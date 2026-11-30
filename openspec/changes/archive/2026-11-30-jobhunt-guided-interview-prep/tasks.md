# Tasks

- [x] 1. Add structured prep fields (`GapBridgesNotes` and `NoLiveAiPolicy` flag) to `JobApplication` with a clean EF Core SQL Server migration (keeping Development SQLite compatible).
- [x] 2. Add `InterviewPrepGuideService` (pure deterministic C#, `$0`) generating default 4-beat pitch prompts, compensation anchor script from `SearchProfile.PayFloor` + posting pay, and starter requirement-to-evidence / gap-bridge rows from `PrepAnalysisService`.
- [x] 3. Upgrade `Views/Applications/Interview.cshtml` with 4-beat 60-second pitch guide + timer, Requirement-to-Evidence & Honest Gap-Bridge editor, Compensation & Logistics Guardrails card, no-live-AI policy toggle, and self-guided timed flashcard rehearsal panel.
- [x] 4. Surface the saved gap bridges, compensation guardrails, and no-live-AI reminder inside the Live Call Cheat Sheet (`?live=true`) and `InterviewPacketService` Markdown/JSON exports.
- [x] 5. Add unit tests (`InterviewPrepGuideServiceTests`) and extend `tests/e2e/smoke.mjs` to exercise the gap-bridge template, policy toggle, flashcard drill, and Live Cheat Sheet banner with zero console errors.
- [x] 6. Run `dotnet test JobHuntHQ.Tests/JobHuntHQ.Tests.csproj --configuration Release`, `openspec validate --all --strict`, and Playwright smoke test before archiving.
