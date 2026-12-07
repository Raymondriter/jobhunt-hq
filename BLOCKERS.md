# Blockers Requiring Raymond's Action or Decision

**Last Updated:** December 6, 2026 (`main` = `87cb29b`, 116/116 tests passing, CI quality gate green)  
Each item below requires Raymond (a credential, verification, purchase, or explicit approval). Agents must not bypass these or take external/public actions without Raymond's go-ahead.

---

## 1. Production API Token (`jhq_…`) Rotation & Scope Confirmation
- **Status:** Open — blocks live production DB verification & reconciliation.
- **Context:** An earlier `jhq_…` token stored in the local gitignored `.env` previously appeared in a file comment and was flagged for rotation; rotation has not been confirmed.
- **Ask:** Sign in to `https://jobmise.com/Profile` → **Personal API tokens**, revoke the old token (if not already rotated), and generate a fresh `jhq_…` token with `applications:read` and `applications:write` scopes if you want agents to reconcile your live pipeline. Never paste the token in public files or commits.
- **Unblocks:** Verifying live production application counts and running any idempotent workspace sync.

## 2. Live Application-Count Mismatch (37 vs. 44 vs. 51 vs. 58)
- **Status:** Open — disputed across handoff records; needs live verification once Item #1 is resolved.
- **Context:**
  - `COMPANY-HANDOFF-TO-DOGE.md` notes Ziggy's record of **37** applications in the live DB, with **58** submitted (14 rejected / 44 active) in Ziggy's Dec 1 tracker.
  - `PRIOR-LANES-CONTEXT.md` records earlier production syncs bringing the live account to **44** and later **51** applications.
- **Ask:** Confirm the live count via `GET https://jobmise.com/api/v1/applications` (or on `https://jobmise.com/Applications`) and approve reconciling any missing applications (#38–58) using the idempotent, never-downgrade sync endpoint.
- **Unblocks:** Single source of truth between Ziggy's tracker and live `jobmise.com`.

## 3. Standing Hold — No Public Posting Anywhere (Including Reddit)
- **Status:** Active hold by Raymond (Dec 6, 2026).
- **Rule:** Do **not** post publicly about JobMise anywhere — including LinkedIn, Reddit (`r/ClaudeAI`, `r/cursor`, `r/SideProject`, `r/ExperiencedDevs`), Hacker News (*Show HN*), or external communities — until Raymond gives an explicit go. Keep JobMise strictly separated from his day job for now.
- **Note:** The Tue Dec 8 Google Calendar block has been updated to `[HOLD — No Public Posting] Private Review & Indexing Check`.

## 4. Resend Outbound Email Key (`Resend__ApiKey`) for Password Reset & Digest
- **Status:** Code merged & live (`PR #37`, `Services/ResendEmailSender.cs`), safely disabled until configured.
- **Ask:** When ready for self-serve password resets (`noreply@jobmise.com`) and optional `DailyDigestFunction` emails at \$0/mo (3,000 emails/mo free tier), create a Resend account, verify `jobmise.com` DNS on Cloudflare, and set `Resend__ApiKey` in Azure App Service (`app-jobtracker-riter`).
- **Unblocks:** Self-serve `ForgotPassword` email delivery and opt-in daily digest emails (replaces the earlier ACS decision in `docs/decisions/acs-digest-email.md`).

## 5. GitHub Repository Rename (`Raymondriter/jobhunt-hq` → `Raymondriter/jobmise`)
- **Status:** Held — do not rename until Entra OIDC is updated.
- **Ask:** In Azure Portal (Microsoft Entra ID → App registrations), add OIDC federated credentials for `repo:Raymondriter/jobmise:ref:refs/heads/main` on both deploy app registrations (`app-jobtracker-riter` and `func-jobtracker-riter`) before approving `gh repo rename jobmise`.
- **Unblocks:** Renaming the GitHub repo to `jobmise` without breaking Azure OIDC deploys (`AADSTS700213`).

## 6. Jira Backlog Import (`JOBHUNT`)
- **Status:** Blocked in sandbox (`twg` hit `CONNECT failed 400` on `rpr2998.atlassian.net`).
- **Ask:** Import the 8 staged Phase 1–3 roadmap tickets from `docs/jira-business-roadmap.csv` in Jira (**Filters → View all issues → `...` → Import issues from CSV**), or run `twg` outside the proxy.
- **Unblocks:** Tracking business-plan milestones inside `JOBHUNT`.

## 7. Future Paid Upgrades (Hold at \$0/mo Until Approved)
- **Azure App Service `B1` (`~$13/mo`):** Only if/when traffic outgrows `F1` Free's 60 CPU-min/day cap.
- **Chrome Web Store Developer Fee (`$5` one-time):** Manifest V3 extension is ready in `chrome-extension/`; submit only when Raymond approves.
- **Stripe Checkout (`$29` 90-Day Search Pass):** Deferred until Raymond decides to monetize.

---

### Recently Resolved (Closed)
- ~~Enable `JOBHUNT-5` MCP Bridge in production~~ → **Resolved (`PR #26`, `PR #28`, `PR #32`, `PR #34`):** Live at `POST https://jobmise.com/mcp` (6 read-only tools) and published on the Official MCP Registry (`com.jobmise/jobmise-mcp` v0.3.0).
- ~~`JOBHUNT-18` Cloudflare Inbound Email Forwarding~~ → **Resolved (`PR #28`):** Live on `jobmise.com` via Cloudflare Email Routing (`track+<token>@jobmise.com`, \$0/mo).
