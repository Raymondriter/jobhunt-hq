# JobHuntHQ.Functions

The serverless half of JobMise (M3): a timer-triggered Azure Function that
optionally emails each user their daily digest. **Primary free-tier delivery is
the in-app dashboard** (`DigestReminderService` on `/dashboard`), computed on
page load with no ACS and no extra Azure resources.

## What it does

**DailyDigest** — timer cron `0 0 12,13 * * *` (12:00 and 13:00 UTC). Linux
Consumption does not honor `WEBSITE_TIME_ZONE`, so the Function fires at both
UTC slots that can be 8:00 AM Eastern and continues only when
`America/New_York` local hour is 8 (EDT → 12:00 UTC, EST → 13:00 UTC).

Window (JOBHUNT-4 / PRODUCT.md):

- Open applications whose next action is **overdue** or due within **48 hours**
  (closed statuses Rejected / Ghosted / Withdrawn excluded)
- Incomplete interview rounds scheduled from today through that same 48-hour
  look-ahead

### Email (optional, off by default)

ACS Email sending is gated by `DigestEmailEnabled` (default **off**). When off,
the Function returns successfully without requiring `AcsEmailConnectionString`
or `DigestFromAddress` — no errors, no failed runs. Email code remains in place
for a later paid opt-in.

When email is enabled and ACS is configured:

- Subject covers follow-ups and/or interviews in the 48-hour window (JobMise branding)
- Plain-text and simple HTML bodies list company, role, next action, and due
  date, with overdue items flagged **OVERDUE**
- If nothing is due, nothing is sent. One user's send failure is logged and
  does not stop the others

Data access is raw `Microsoft.Data.SqlClient` with a single fixed,
parameterless query — this is a read-only leaf service, so there is no EF
Core here by design.

## Passwordless, like the rest of the app

There are no passwords or keys in code or config:

- **SQL** — the connection string specifies Active Directory Managed
  Identity authentication; SqlClient acquires the token itself using the
  Function app's managed identity (`AZURE_CLIENT_ID` selects the
  user-assigned identity). The database contains a matching user created
  `FROM EXTERNAL PROVIDER`.
- **Email** — the ACS connection string is the one secret-shaped value, and
  in Azure it is supplied as a **Key Vault reference** app setting, never a
  literal value in the repo or in plain app configuration. Not required while
  `DigestEmailEnabled` is off.

## App settings (Azure) / local.settings.json (local)

| Setting | Purpose |
|---|---|
| `DefaultConnection` | Azure SQL connection string (managed-identity auth, no password). Needed only when email is enabled. |
| `DigestEmailEnabled` | `true` / `1` to send ACS email; anything else (including unset) keeps email **off**. |
| `AcsEmailConnectionString` | Azure Communication Services connection string. Optional while email is off. In Azure this is a Key Vault reference. |
| `DigestFromAddress` | The verified ACS sender address. Optional while email is off. |
| `AZURE_CLIENT_ID` | Client id of the user-assigned managed identity (SQL token acquisition). |
| `APPLICATIONINSIGHTS_CONNECTION_STRING` | App Insights telemetry for the worker process. |
| `AzureWebJobsStorage` | Standard Functions host storage connection. |

The committed `local.settings.json` contains placeholders only — real
values live exclusively in Azure app settings. Do not provision ACS for the
free pilot; leave `DigestEmailEnabled` unset or `false`.

## Deployment

This project deploys to its **own Function app**, separately from the web
app. Its GitHub Actions workflow is created through that Function app's
**Deployment Center** in the Azure portal (same pattern as the web app),
building only this folder. The web app's workflow builds only the web
project at the repo root, so the two never interfere.
