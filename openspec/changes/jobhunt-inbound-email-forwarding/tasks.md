# Tasks

- [x] 1. Add `inbound:email` scope to `ApiToken` and a one-click "Create forwarding address" card on `/Profile`.
- [x] 2. Add `POST /api/v1/inbound/email` in `ApiV1Controller` verifying HMAC/shared secret + per-user token and delegating to `EmailParserService`.
- [x] 3. Add a reference Cloudflare Email Worker under `docs/cloudflare-email-worker.js` and setup instructions.
- [x] 4. Add unit + `WebApplicationFactory` integration tests covering invalid signatures, tenant isolation, idempotent replay, and interview promotion.
- [x] 5. Run `openspec validate --strict` and `dotnet test JobHuntHQ.Tests/JobHuntHQ.Tests.csproj --configuration Release` before archiving.
