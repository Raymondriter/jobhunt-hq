# Blockers Requiring Raymond's Action or Decision

Each item below needs Raymond (a credential, purchase, approval, or product decision). Agents should log blockers here and immediately move to the next queue item rather than waiting idle.

---

1. **GitHub repository rename (`Raymondriter/jobhunt-hq` → `Raymondriter/jobmise`)**
   - **Ask:** In Azure Portal (Microsoft Entra ID → App registrations), add OIDC federated credentials for `repo:Raymondriter/jobmise:ref:refs/heads/main` on both deploy app registrations (`app-jobtracker-riter` and `func-jobtracker-riter`) before approving `gh repo rename jobmise`.
   - **Unblocks:** Renaming the public GitHub repository to `jobmise` without breaking both Azure GitHub Actions deploy pipelines (`AADSTS700213`).

2. **ACS Digest Email decision (Item 5)**
   - **Ask:** Review `docs/decisions/acs-digest-email.md` and decide whether to keep `DigestEmailEnabled=false` (\$0 in-app dashboard reminders) or provision Azure Communication Services Email and set `DigestEmailEnabled=true`, `AcsEmailConnectionString`, and `DigestFromAddress` on `func-jobtracker-riter`.
   - **Unblocks:** Witnessed live delivery of M3 daily digest emails.

3. **Enable `JOBHUNT-5` MCP Bridge in production (Item 3)**
   - **Ask:** Decide whether to flip `FeatureFlags__McpBridgeEnabled=true` in Azure App Service (`app-jobtracker-riter`) so MCP clients can connect to `POST /mcp` (already merged to `main` via PR #19, off by default).
   - **Unblocks:** Live MCP tool access (`list_applications`, `get_application`) for Claude Desktop, Claude Code, Cursor, Codex, Antigravity, and Muse.

4. **`JOBHUNT-18` Email Import product choices (Item 4)**
   - **Ask:** Answer the 3 open questions in `docs/designs/jobhunt-18-email-import.md` §6 (Cloudflare Email Routing alias format on `jobmise.com`, unparseable email behavior, and rejection auto-close vs. confirmation).
   - **Unblocks:** Moving `JOBHUNT-18` from design doc into implementation.

5. **Azure App Service `B1` upgrade (Future — stay \$0 for now)**
   - **Ask:** Decide only if/when pilot traffic outgrows `F1` Free's 60 CPU-min/day cap or cold-start latency (~ \$13/mo for `B1`).
   - **Unblocks:** Native Azure custom-domain TLS (removing the Cloudflare Worker proxy) and `Always On` zero-cold-start responsiveness.
