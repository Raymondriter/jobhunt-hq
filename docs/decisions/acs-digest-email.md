# Decision Note — Optional Daily Digest Email via Azure Communication Services (ACS)

**Status:** Scaffolding complete and deployed; **disabled by default (`DigestEmailEnabled=false`)** so spend stays **\$0/mo**.  
**Decision Owner:** Raymond Riter  
**Primary Free Path (Live Today):** In-app Dashboard reminders (`DigestReminderService`, 48-hour window + overdue items, \$0/mo).

---

## 1. What Azure Communication Services (ACS) Email Is

Azure Communication Services Email is Microsoft's managed transactional email sender. In JobMise, `JobHuntHQ.Functions/DailyDigestFunction.cs` already implements the full optional email path:
- Runs on a timer (`0 0 12,13 * * *`) and executes only at **8:00 AM `America/New_York`** (DST-safe via `DigestWindow.IsEasternEightAm`).
- Queries overdue follow-ups + follow-ups/interviews due within **48 hours** using a single `SqlConnection` with Azure SQL Serverless `AutoPause` retry logic (`40613`, `-2`, etc.).
- Renders HTML-encoded + plain-text digests via `DailyDigestFormatter.Format(...)` (covered by unit tests in `JobHuntHQ.Tests/Unit/DailyDigestTests.cs` and `VerificationFixesTests.cs`).
- **Safe when off:** When `DigestEmailEnabled` is `false` (or ACS settings are blank), the Function logs cleanly and succeeds with zero errors and zero spend.

---

## 2. Cost Shape (Why This Needs Your Go/No-Go)

- **Azure Communication Services Email pricing:** Pay-as-you-go — **\$0.00025 per email** (~2.5 cents per 100 emails) + negligible outbound data transfer.
- **For 1–10 pilot users (~30–300 emails/month):** Effectively **< \$0.10/month** (well inside your \$5 budget alert), **but** provisioning ACS creates a metered paid resource on the subscription.
- **Sender domain options:**
  - **Azure-managed domain (`DoNotReply@<guid>.azurecomm.net`):** \$0 extra, fastest to wire (~5 minutes).
  - **Custom domain (`digest@jobmise.com`):** \$0 extra via DNS TXT/CNAME records (SPF + DKIM) on Cloudflare, looks far more trustworthy in Gmail/Outlook.

---

## 3. Exact Configuration Already Scaffolded

In `JobHuntHQ.Functions/local.settings.json` and `DailyDigestFunction.cs`, only **three App Settings** on `func-jobtracker-riter` are needed to flip email on:

| App Setting Name | Default | Value When Enabled |
|---|---|---|
| `DigestEmailEnabled` | `"false"` | `"true"` |
| `AcsEmailConnectionString` | `""` | ACS connection string (or Key Vault reference `@Microsoft.KeyVault(...)`) |
| `DigestFromAddress` | `""` | Verified sender address (e.g. `DoNotReply@jobmise.com` or Azure-managed domain) |

---

## 4. What You Click If/When You Decide to Turn It On

1. **Azure Portal → Create a resource → Communication Services** (West US 2 / United States, same resource group as `func-jobtracker-riter`).
2. **Create a resource → Email Communication Services** → Provision either a Free Azure-managed domain or add custom domain `jobmise.com` (copy SPF/DKIM records into Cloudflare DNS).
3. **Link the Email domain** inside your Communication Services resource (`Email → Domains → Connect domain`).
4. **Copy the ACS Connection String** (`Settings → Keys`) and store it in **Key Vault** (or directly in `func-jobtracker-riter → Environment variables`).
5. **Set the 3 App Settings** on `func-jobtracker-riter`: `DigestEmailEnabled=true`, `AcsEmailConnectionString`, `DigestFromAddress`.
6. **Verify:** Trigger one test run (or wait for 8:00 AM ET) and confirm receipt in Gmail.

**Recommendation:** Keep `DigestEmailEnabled=false` (\$0 in-app Dashboard reminders) until you either want morning emails yourself or onboard pilot users who ask for email nudges.
