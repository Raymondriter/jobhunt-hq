# JobMise — Operator Runbook

**Last updated:** December 3, 2026  
**Live Azure Origin:** `https://app-jobtracker-riter-h9gph8h2bgd4ddbm.westus2-01.azurewebsites.net`  
**Custom Domain (Cloudflare):** `https://jobmise.com` (registered Dec 3, 2026 on Cloudflare Registrar, account `369120f99fb63310d88af05aef8d1d06`)  
**Hosting Budget Guardrail:** **\$0/month** target against \$5 Azure budget alert (Azure App Service `F1` Free + Azure SQL Serverless Free Offer + Azure Functions Consumption).

---

## 1. Architecture & Custom Domain / Worker Layout

Because **Azure App Service `F1` Free** does not support native custom-domain bindings, `jobmise.com` fronts the Azure app via a **\$0/month Cloudflare Worker reverse proxy** (`docs/cloudflare-custom-domain-worker.js`, 100,000 free requests/day):

```text
Browser (https://jobmise.com/*)
   │  TLS terminated by Cloudflare (Universal SSL, $0)
   ▼
Cloudflare Worker (docs/cloudflare-custom-domain-worker.js)
   • Routes: jobmise.com/* and www.jobmise.com/* (301 -> jobmise.com)
   • Rewrites Host / Origin / Referer -> Azure origin
   • Sets X-Forwarded-Host: jobmise.com, X-Forwarded-Proto: https
   • Rewrites Location & Set-Cookie Domain headers back to jobmise.com
   ▼
Azure App Service Linux F1 (app-jobtracker-riter, West US 2)
   ├── Azure SQL Serverless Free Offer (sql-jobtracker-riter, West US 3, Entra Managed Identity)
   ├── Azure Blob Storage (stjobtrackeriter: private `resumes` & `recordings` containers)
   └── Azure Functions Consumption (func-jobtracker-riter: optional M3 DailyDigest)
```

### Cloudflare DNS & Worker Routes Required
- Proxied `A` records (`192.0.2.1`, orange cloud ON) for `@` (`jobmise.com`) and `www`.
- Worker routes: `jobmise.com/*` and `www.jobmise.com/*`.
- **Verification checklist after Worker deploy:**
  1. `curl -I https://jobmise.com/healthz` returns `200 OK` with valid TLS.
  2. Browser visiting `https://www.jobmise.com` redirects (`301`) to `https://jobmise.com`.
  3. Register / Login / Logout completes cleanly while staying on `https://jobmise.com` (no bounce to `azurewebsites.net`).

---

## 2. Deployment & Rollback

### Standard Deploy (Branch + PR Only — Never Direct Push or Force-Push to `main`)
1. Develop on a feature branch; run tests locally:
   ```bash
   dotnet test JobHuntHQ.Tests/JobHuntHQ.Tests.csproj --configuration Release
   ```
2. Open a PR against `main`. The **PR quality gate** (`.github/workflows/pr-quality-gate.yml`) runs build, tests, and the Coverlet coverage floor check (`scripts/check_coverage.py` against `coverage-threshold.json`).
3. Merge the PR into `main`. Two GitHub Actions workflows trigger automatically via **Microsoft Entra ID OIDC**:
   - **Web App:** `.github/workflows/main_app-jobtracker-riter.yml` (builds, runs xUnit tests + Playwright E2E smoke gate, publishes, deploys to `app-jobtracker-riter`).
   - **Function App:** `.github/workflows/main_func-jobtracker-riter.yml` (builds and deploys `JobHuntHQ.Functions` to `func-jobtracker-riter`).

### Rollback Procedure
- **Preferred (Git revert):**
  1. Create a revert branch: `git checkout -b revert/<bad-sha> main && git revert <bad-sha>`
  2. Open a PR, confirm CI passes, and merge to `main` — GitHub Actions automatically redeploys the reverted build.
- **Emergency (GitHub Actions re-run):**
  1. Open the last known-good run of `main_app-jobtracker-riter.yml` in GitHub Actions and click **Re-run all jobs** (note: F1 Free does not have deployment slots, so re-deploying replaces the live container in place).
- **Database migrations:** EF Core migrations run forward-only on startup (`Program.cs`). Keep all schema changes additive and backward-compatible so a code rollback never breaks against a newer schema.

---

## 3. Where Secrets & Configuration Live (Names Only — Never Values)

| Location | Setting / Secret Names | Purpose |
|---|---|---|
| **GitHub Actions Secrets** | `AZUREAPPSERVICE_CLIENTID_*`, `AZUREAPPSERVICE_TENANTID_*`, `AZUREAPPSERVICE_SUBSCRIPTIONID_*` | Passwordless OIDC login to Azure for Web App & Function App deploys (bound to `Raymondriter/jobhunt-hq` — **do not rename the repo** without updating Entra ID federated credentials first!) |
| **Azure App Service (`app-jobtracker-riter`)** | `ConnectionStrings__DefaultConnection`, `APPLICATIONINSIGHTS_CONNECTION_STRING`, `BlobStorage__ServiceUri`, `BlobStorage__ContainerName`, `BlobStorage__RecordingsContainerName`, `FeatureFlags__McpBridgeEnabled` | Managed Identity SQL & Blob connectivity, telemetry, and optional MCP bridge flag (`false` by default) |
| **Azure Function App (`func-jobtracker-riter`)** | `DefaultConnection`, `DigestEmailEnabled`, `AcsEmailConnectionString`, `DigestFromAddress` | Managed Identity SQL query + optional ACS email delivery (`DigestEmailEnabled=false` by default) |
| **Azure Key Vault** | Referenced via Managed Identity / Key Vault references | Secret storage for any future metered keys (e.g., ACS email connection string) |
| **Local Developer Machine (gitignored)** | `.env` (`JHQ_TOKEN` — mode `0600`), `App_Data/` | Local API v1 test token & local SQLite dev DB (`Development` mode only) |

---

## 4. Azure F1 Free Cold-Start & SQL Serverless AutoPause Caveats

- **App Service F1 Free (`Always On` unavailable):** After ~20 minutes of inactivity or after every zip deploy, the Linux container unloads. The first HTTP request triggers container startup (~10–25 seconds).
- **Azure SQL Serverless Free Offer (`AutoPause`):** After idle timeout, the database pauses to preserve the free monthly vCore-second allowance (100,000 vCore-sec/mo). The first DB query after pause takes **20–60 seconds** while Azure SQL resumes.
- **How the app handles it:**
  - `/healthz` does **not** touch the database (fast liveness check once Kestrel is listening).
  - `/readyz` checks database connectivity.
  - EF Core is configured with `EnableRetryOnFailure` and `DailyDigestFunction` retries transient `SqlException` (`40613`, `-2`, etc.) with exponential backoff.
  - Playwright CI smoke (`tests/e2e/smoke.mjs`) includes cold-start tolerance.
- **Operator tip:** If an immediate post-deploy `curl` to `/healthz` times out at 15–20s, wait 30–60s for the F1 container recycle + startup migration check to finish, then re-probe.
