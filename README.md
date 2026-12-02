# JobHunt HQ

[![Build, Test & Deploy Web App](https://github.com/Raymondriter/jobhunt-hq/actions/workflows/main_app-jobtracker-riter.yml/badge.svg)](https://github.com/Raymondriter/jobhunt-hq/actions/workflows/main_app-jobtracker-riter.yml)

**Track every application. Prepare with your own AI. Apply as yourself.**

JobHunt HQ is a production-hardened, multi-user ASP.NET Core (.NET 10 LTS) web application and bring-your-own-AI command center built from scratch on Azure's **\$0/month free tiers**.

- **Live App & 60-Second Walkthrough Video:** https://app-jobtracker-riter-h9gph8h2bgd4ddbm.westus2-01.azurewebsites.net/#live-demo
- **REST API Docs & OpenAPI 3.0.3 Spec:** [`/api/docs`](https://app-jobtracker-riter-h9gph8h2bgd4ddbm.westus2-01.azurewebsites.net/api/docs) · [`/api/v1/openapi.json`](https://app-jobtracker-riter-h9gph8h2bgd4ddbm.westus2-01.azurewebsites.net/api/v1/openapi.json) · [`/llms.txt`](https://app-jobtracker-riter-h9gph8h2bgd4ddbm.westus2-01.azurewebsites.net/llms.txt)

---

## Core Product Promise — The Never-Submit Rule

JobHunt HQ **never** submits an application for you, **never** logs into job boards or employer ATS portals as you, and **never** invents experience. It captures, scores, analyzes, visualizes, and exports fact-locked preparation packets — you review and press submit yourself. Its `/api/v1` surface has **no submit endpoint, ever**.

---

## Key Capabilities

### 1. Pipeline, Fit Checking & Analytics (`/dashboard`, `/Applications`, `/Board`)
- **Full Status Pipeline:** `Saved → Applied → Screening → Interview → Offer` plus closed states (`Rejected`, `Ghosted`, `Withdrawn`), interactive drag-and-drop Kanban board, search/status/fit/follow-up filters, and **bulk triage actions** on `/Applications`.
- **Deterministic Fit Check (`FitCheckService`):** Transparent rule-based scoring (`Blocked`, `Poor fit`, `Possible`, `Strong fit`) checking skip companies, deal-breakers, pay floor, must-have keywords, and target roles with plain-language reasons.
- **Instant Resume-vs-Posting Skill Match (`PrepAnalysisService`):** Pure C# boundary-aware overlap analysis comparing posting text against your uploaded resume PDF (`%` match, covered skills, missing keywords, and 1-click standing answer cards — **\$0 server cost**, no external LLM required).
- **Conversion Funnel & 6-Week Pace (`PipelineAnalyticsService`):** Pure CSS conversion funnel (`Submitted → Any response → Screen/Interview → Offer`), 6-week application velocity chart, and factual insights — zero external CDN scripts.

### 2. Zero-Typing Onboarding & Ingestion (`/Profile`, `/Import`, `/Resumes`)
- **Smart Browser Bookmarklet (`+ Save to JobHunt HQ`):** Drag-to-bookmarks capture with JSON-LD `JobPosting` extraction on LinkedIn, Greenhouse, Lever, Ashby, Workday, and Indeed — plus **1-click LinkedIn profile auto-import** (`linkedin.com/in/…`) directly inside the user's own browser.
- **1-Click Profile Auto-Fill:** Populate `TargetRoles`, `MustHaves`, and `StandingAnswers` from an uploaded Resume PDF, a public **GitHub username**, or your own saved/applied jobs ("learn along the way").
- **Paste Any Job Email & Inbound Webhook:** Deterministic ATS email parser (`EmailParserService`) supporting Workday, Lever, Ashby, Workable, Greenhouse, NEOGOV, and Microsoft Teams/Zoom invites — passively harvests echoed Workable Q&A answers into `StandingAnswers`, plus a signed `POST /api/v1/inbound/email` webhook with a reference [Cloudflare Email Worker](docs/cloudflare-email-worker.js) (`$0/mo`, avoiding Google CASA Gmail OAuth).
- **Bulk URL Capture & Idempotent CSV Import:** Batch-fetch up to 15 posting URLs (SSRF-guarded) or re-import CSVs with zero duplicates.

### 3. Interview Command Center & Calendar Sync (`/Interviews`, `/Applications/Interview/{id}`)
- **Multi-Round Tracking & Auto-Ranked STAR Story Bank:** Track rounds, interviewers, meeting links, prep notes, questions to ask, and debriefs; reusable STAR stories automatically rank by skill overlap with the current role.
- **Live Call Cheat Sheet (`?live=true`):** Compact second-monitor & print-ready HUD with compensation anchors, elevator pitch, and STAR cues.
- **1-Click Google Calendar & Subscribable `.ics` Feed:** Pre-filled Google Calendar links (`ctz` timezone mapping) on every round plus a revocable, read-only `/calendar/feed/{key}.ics` subscription with 30-minute `VALARM` reminders.

### 4. Bring-Your-Own-AI Packets & REST API v1 (`/api/v1`)
- **Fact-Locked AI Packets (`packetVersion: 2`):** Self-contained Markdown & JSON Application and Interview packets with resume PDF text extraction (`UglyToad.PdfPig`), ATS guides, and strict anti-hallucination instructions.
- **Personal Scoped `jhq_` Bearer Tokens:** Stored exclusively as SHA-256 hashes with least-privilege scopes (`profile:read/write`, `applications:read/write`, `postings:write`, `fitcheck:run`, `packets:generate`, `calendar:read`, `inbound:email`) and idempotent sync endpoints (`/api/v1/sync/outcome`, `/sync/batch`, `/sync/workspace`) for external agents like Muse.

---

## Security, Reliability & Quality Gates

- **Passwordless Cloud Auth:** Azure SQL (`Active Directory Managed Identity`), Azure Blob Storage (`DefaultAzureCredential`), and Key Vault references — zero stored SQL or storage keys in code.
- **HTTP Hardening:** `Content-Security-Policy`, `X-Content-Type-Options: nosniff`, `X-Frame-Options: DENY`, `Referrer-Policy`, `Permissions-Policy`, `X-Correlation-Id` tracing, `/healthz` (zero-DB liveness), `/readyz` (DB readiness), and branded `404`/`503` pages.
- **SSRF Protection & Tenant Isolation:** `PostingFetchService` blocks loopback, RFC 1918, cloud metadata (`169.254.169.254`), non-HTTP schemes, and unsafe redirects; every database query is scoped to `UserId`; `UserDataPurgeService` guarantees orphan-free account deletion across all tables and blobs.
- **WCAG 2.1 AA & Dark Mode:** Skip-to-content link, `:focus-visible` outlines, and system-aware Dark Mode toggle.
- **Mandatory CI Quality Gate (`.github/workflows/main_app-jobtracker-riter.yml`):** Every push to `main` must pass:
  1. `dotnet build JobHuntHQ.csproj --configuration Release` (0 warnings, 0 errors)
  2. `dotnet test JobHuntHQ.Tests/JobHuntHQ.Tests.csproj --configuration Release` (**26 unit, SSRF, purge, IDOR, idempotency, and `WebApplicationFactory` integration tests**)
  3. **Playwright E2E Chromium smoke test** (`tests/e2e/smoke.mjs`) asserting **0 console/page errors** across the full end-to-end user journey before publishing to Azure. The script's first gate polls `/healthz` then `/readyz` for up to **120s** (`E2E_COLD_START_TIMEOUT_MS`) so Azure F1 cold starts / SQL Serverless resume do not flake; later steps keep the short page timeout.
- **Spec-Driven Development:** Living capability specifications live in [`openspec/specs/`](openspec/specs/) and validate cleanly with `openspec validate --all --strict`.

---

## Architecture & \$0/Month Free-Tier Stack

| Component | Azure / Platform Service | Cost Guardrail |
|---|---|---|
| **Web App** | Azure App Service Linux (`F1` Free) | \$0/mo (hard-capped free tier) |
| **Database** | Azure SQL Database Serverless (Free Offer) | \$0/mo (`AutoPause` on idle & free-allowance exhaustion + EF Core `EnableRetryOnFailure`) |
| **Resume PDFs** | Azure Blob Storage (private `resumes` container) | 10 MB/file, 50 MB/user quota; local disk fallback in `Development` |
| **Daily Digest** | In-app dashboard (free) + optional Functions email | 8:00 AM ET timer (`12,13` UTC); ACS email off by default |
| **Secrets & Telemetry** | Azure Key Vault + Application Insights | Managed Identity auth; 0.05 GB/day Log Analytics cap |
| **CI/CD & Testing** | GitHub Actions (public repo) | \$0/mo (unlimited standard Linux runners) |

---

## Run Locally (macOS, Linux, Windows)

Requires the **.NET 10 SDK**. In `Development`, JobHunt HQ automatically uses a zero-setup local SQLite database (`App_Data/jobhunthq-dev.db`) and local resume storage (`App_Data/resumes`).

```bash
# Run the web app locally
dotnet run --project JobHuntHQ.csproj --launch-profile http

# Run the automated xUnit + WebApplicationFactory test suite
dotnet test JobHuntHQ.Tests/JobHuntHQ.Tests.csproj --configuration Release

# Playwright Chromium smoke (against local Kestrel, or set E2E_BASE_URL for a remote host)
cd tests/e2e && npm install && npx playwright install chromium
E2E_BASE_URL=http://127.0.0.1:5229 npm run smoke
```

### Smoke test timeouts (Azure F1 cold starts)

`tests/e2e/smoke.mjs` polls **`/healthz`** (process liveness) then **`/readyz`** (DB readiness) before any Playwright navigation. That gate tolerates Azure App Service **F1** idle unload and **Azure SQL Serverless** auto-resume:

| Variable | Default | Purpose |
|---|---|---|
| `E2E_BASE_URL` | `http://127.0.0.1:5229` | Target host |
| `E2E_COLD_START_TIMEOUT_MS` | `120000` | Shared budget for the first `/healthz` (+ `/readyz`) poll with backoff |
| `E2E_HEALTH_ATTEMPT_TIMEOUT_MS` | `10000` | Per-attempt fetch timeout while waiting |
| `E2E_PAGE_TIMEOUT_MS` | `25000` | Normal Playwright timeout for all later steps |

CI (`.github/workflows/main_app-jobtracker-riter.yml`) sets the same cold-start budget explicitly. No Always On / paid plan required.
