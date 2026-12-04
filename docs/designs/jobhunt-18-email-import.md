# JOBHUNT-18 — Import Applications from Email (Design Doc)

**Status:** Design only (no mailbox access, no OAuth credentials, \$0 spend)  
**Related existing building blocks:** `Services/EmailParserService.cs`, `POST /api/v1/inbound/email` (`inbound:email` scope), `docs/cloudflare-email-worker.js`, `/Import` paste-email UI

---

## 1. Problem Statement

Job seekers receive application confirmations, rejections, and interview invites via email across dozens of ATS vendors (Greenhouse, Lever, Ashby, Workday, Workable, NEOGOV, Teams/Zoom). Manually copying these into JobMise creates friction and stale pipeline boards.

We want an effortless, privacy-preserving way for users to turn those emails into tracked JobMise records **without** violating our \$0 cost guardrail or the never-submit boundary.

---

## 2. Architecture Options: Forwarding Address vs. Mailbox Connect

| Dimension | Option A: Dedicated Forwarding Address *(Recommended)* | Option B: Direct Mailbox Connect (Gmail / Outlook OAuth) |
|---|---|---|
| **Cost** | **\$0/mo** via Cloudflare Email Routing on `jobmise.com` + `docs/cloudflare-email-worker.js` | **Paid** — Google requires an annual **CASA Tier 2 security audit** (~\$500–\$1,500+/yr) for public apps requesting restricted `gmail.readonly` scopes |
| **Privacy & Least Privilege** | User only forwards job emails they choose (or sets a narrow Gmail filter) — JobMise never sees personal/banking/medical mail | Grants JobMise read access to the user's entire inbox |
| **User Setup** | Forward an email to a per-user alias (e.g. `track+<token>@jobmise.com`) or add a 1-rule Gmail filter | OAuth consent flow + token refresh storage + revocation handling |
| **Reliability** | Push-based (instant webhook delivery to `POST /api/v1/inbound/email`) | Requires background polling (conflicts with Azure F1 Free + SQL Serverless AutoPause budget) |
| **Recommendation** | **Ship Option A first** (already 80% built via `POST /api/v1/inbound/email` + `cloudflare-email-worker.js`) | Defer indefinitely unless paid pilot customers fund CASA + background workers |

---

## 3. Parsing Approach

1. **Deterministic first (`EmailParserService.cs`):**
   - Extract `company`, `roleTitle`, `status` (`Applied`, `Interview`, `Rejected`), `interviewScheduledLocal`, `timeZoneLabel`, `durationMinutes`, `meetingUrl`, `interviewers`, and `confirmationReference`.
   - Passively harvest echoed Q&A pairs (e.g., Workable application confirmation emails) into `SearchProfile.StandingAnswers` without overwriting existing answers.
2. **Bounded payload sanitization:**
   - Strip HTML tags/scripts, normalize whitespace, cap body size (e.g. 64 KB), and run all stored fields through `InputSanitizer.TruncateSafe` (surrogate-pair safe).
   - Never execute links or fetch external tracking pixels inside inbound emails (SSRF + privacy protection).
3. **Fallback on low-confidence parse:**
   - If company or role cannot be parsed reliably, return `422` (or park in a lightweight review queue in a later iteration) rather than creating garbage rows.

---

## 4. Deduplication & Status-Progression Rules

Every inbound email must be **idempotent** and **never-downgrade**:

1. **Match order (scoped strictly to `UserId`):**
   - Exact `ExternalAttemptId` / `Message-ID` header (if present) → no-op on replay.
   - Normalized `(Company, RoleTitle)` match among non-deleted rows (case-insensitive, trimmed).
   - Fallback: `(Company)` match within the last 60 days when the email is a status update (e.g., interview invite or rejection with generic subject).
2. **Status progression guardrails (never-downgrade):**
   - `Saved` → `Applied` → `Screening` → `Interview` → `Offer`
   - An `Applied` confirmation email **never** downgrades an application already in `Screening`, `Interview`, or `Offer`.
   - An interview invite email promotes `Saved`/`Applied`/`Screening` → `Interview` and attaches/updates the `InterviewRound` (deduped by `RoundNumber` + `ScheduledLocal`).
   - A rejection email moves non-`Offer` rows to `Rejected` and records a dated note.

---

## 5. Privacy, Consent & Data Lifecycle

- **Explicit opt-in:** Forwarding only happens when the user creates an `inbound:email`-scoped token (or opts into a personal forwarding alias) on `/Profile`.
- **No raw email retention by default:** Store only the structured application fields + concise parsed summary/note — do **not** archive full raw MIME bodies or arbitrary email attachments in Blob Storage.
- **Full erasure:** Revoking the `inbound:email` token immediately stops ingestion; `Delete All My Data` and account deletion (`UserDataPurgeService`) remove all imported applications, rounds, and tokens cleanly.
- **Webhook authentication:** Require both the per-user `Bearer jhq_...` token (`inbound:email` scope) and an optional shared `X-JobHunt-Webhook-Secret` header verified via constant-time comparison.

---

## 6. Open Questions for Raymond

1. **Per-user alias format on `jobmise.com`:** Do you want to enable Cloudflare Email Routing on `jobmise.com` for `inbound+<alias>@jobmise.com` (multi-user), or start with a single personal alias for your own testing first?
2. **Unparseable email behavior:** If a forwarded email can't be parsed deterministically, should JobMise silently skip it (logging a counter) or save a draft `"Needs review"` row?
3. **Rejection auto-close:** Should deterministic rejection emails immediately set `Status = Rejected`, or mark a suggested status for the user to confirm on the Dashboard?
