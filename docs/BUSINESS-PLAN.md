# JobMise — Formal Business Plan & 12-Month Execution Roadmap

**Product:** JobMise ([https://jobmise.com](https://jobmise.com))  
**Tagline:** *Track every application. Prepare with your own AI. Apply as yourself.*  
**Company Archetype:** AI-Native, High-Trust Bootstrapped Micro-SaaS ("Mise en place for your job search")  
**Last Updated:** December 6, 2026  

---

## 1. Executive Summary

JobMise is a calm, full-loop job-search workbench built for candidates who already use modern AI assistants (Claude, ChatGPT, Cursor, Codex, Antigravity) and refuse to risk their reputation with mass auto-apply spam bots.

Unlike legacy job trackers that charge **\$24–\$45/month** to resell wrapped LLM credits—or auto-apply bots that are increasingly blocked by ATS anti-fraud systems—JobMise combines:

1. **The Never-Submit Trust Invariant:** JobMise never logs into job boards as the user, never auto-submits applications, and never invents experience. It prepares, scores, visualizes, and equips; the human reviews and clicks submit.
2. **Bring-Your-Own-AI Architecture (`/mcp` + `/llms.txt` + Fact-Locked Packets):** Users connect their existing AI subscription natively via our 6-tool read-only **Model Context Protocol (MCP)** endpoint (`POST https://jobmise.com/mcp`) or `/llms.txt`. Because JobMise carries **\$0 LLM inference COGS**, gross margins sit at **~90–95%**.
3. **Full-Loop Deterministic Prep (`\$0` marginal cost):** Deterministic fit scoring, resume-vs-posting skill overlap, **Interactive Study Studio** (flashcards, mastery tracking, rapid-fire recall quiz), **Live Call Cheat Sheet**, **BYO Transcript Self-Review**, **Inbound Email Auto-Sync** (`track+<token>@jobmise.com`), and **Side-by-Side Offer & Total-Comp Comparator**.

---

## 2. Market Context & Competitive Analysis (2025–2026)

### Structural Market Tailwind: The Anti-Bot Counter-Offensive
In 2025–2026, mass auto-apply bots (AIHawk, LazyApply, Simplify Autopilot, custom scripts) triggered an authenticity crisis across hiring:
- Enterprise ATS platforms (e.g., Greenhouse *Real Talent*, Workday, Lever) deployed **behavioral screening, device fingerprinting, and anti-bot fraud detection** that flag or silently discard bot-sprayed submissions.
- Hiring teams shifted back toward **qualitative human-intent questions**, short skill assessments, and deep technical/behavioral interviews—punishing shallow spam and rewarding deeply prepared, authentic candidates.

**Why JobMise wins here:** JobMise is explicitly engineered for the *post-bot era*—giving serious candidates speed, organization, and sharp preparation without triggering ATS bot filters.

### Competitor Pricing & Positioning Matrix

| Product | Free Tier | Paid Pricing | Core Focus | Key Weakness JobMise Exploits |
|---|---|---|---|---|
| **Teal (TealHQ)** | Unlimited jobs & resumes; tiny one-time AI credits | **~\$29/mo** (\$13/wk, \$79/quarter) | Resume builder + job tracker | Charges \$29/mo for wrapped AI credits users already pay Claude/ChatGPT for |
| **Huntr** | Up to 100 jobs; 2 AI tailors | **\$40/mo** (\$90/quarter, \$160/6mo) | Visual CRM & Kanban board | Expensive (\$40/mo); no native MCP; weak interview rehearsal |
| **Simplify** | Autofill extension + basic tracker | **\$39.99/mo** (\$19.99/wk, \$89.99/quarter) | Autofill + "Autopilot" auto-submit | Auto-submit collides with ATS anti-bot backlash; high price |
| **Careerflow** | Capped at **10 jobs, 1 resume** | **\$23.99/mo** (Premium) / **\$44.99/mo** (Plus) | LinkedIn optimization + tracker | Very restrictive free tier; \$45/mo for interview prep |
| **JobMise** | Generous core workflow (tracker, fit checks, Study Studio) | **\$12/mo Pro** or **\$29 90-Day Pass** *(planned)* | Full-loop prep + BYO-AI (`/mcp` + `/llms.txt`) + Never-Submit | **60–75% cheaper**, zero AI lock-in, native MCP, Study Studio + Offer Comparator |

---

## 3. Target Customers (ICPs)

### ICP #1 — AI-Native Technical & Knowledge Workers *(Primary B2C)*
- **Who:** Software engineers, product managers, data engineers, DevOps/cloud architects, and technical leads actively interviewing in the US/EU/UK (\$100k–\$250k+ target roles).
- **Behavior:** Already pay \$20/mo for Claude Pro, ChatGPT Plus, Cursor, or Codex; skeptical of auto-apply spam; care deeply about interview execution and compensation negotiation.
- **Where they live:** Hacker News, Reddit (`r/ExperiencedDevs`, `r/cscareerquestions`, `r/ClaudeAI`, `r/cursor`), MCP registries (`registry.modelcontextprotocol.io`, Glama, PulseMCP), LinkedIn, and GitHub.

### ICP #2 — Career Coaches, Coding Bootcamps & Outplacement Programs *(Phase 2 B2B)*
- **Who:** Independent tech career coaches (10–50 active clients) and bootcamps/universities (50–500 graduates/year).
- **Why they matter:** B2C job-search SaaS has natural **"happy churn"** (when the product works, users land a job in 2–4 months and cancel). B2B coaches and bootcamps bring **recurring cohort demand** with low churn because a new class of job seekers arrives every quarter.

---

## 4. Pricing & Packaging Strategy

### Phase 1 (Months 1–2): 100% Free Open Beta
- **Goal:** Validate activation, retention, and weekly active usage with 50–150 real job seekers before adding payment friction.
- **North-Star Activation Metric:** % of new signups who (1) upload a resume or set a Search Profile, (2) save ≥ 3 applications, and (3) return in Week 2.

### Phase 2 (Months 3+): Hybrid Freemium + 90-Day Search Pass
Job seekers dislike indefinite monthly subscriptions for a temporary life event. Offering a **one-time 90-Day Pass** removes subscription anxiety and improves upfront cash flow:

| Tier | Price | Included |
|---|---|---|
| **Free** | **\$0** | Up to 20 active applications, Kanban board, deterministic fit checks, Study Studio flashcards & quiz, Live Call Cheat Sheet, 1-click email drafts, Offer Comparator, data export/purge |
| **JobMise Pro (Monthly)** | **\$12 / month** | Unlimited applications, personal `track+<token>@jobmise.com` inbound email auto-sync, native **MCP server (`/mcp`)** & `/api/v1` tokens, Interview Vault recording storage (250 MB–1 GB), priority support |
| **90-Day Search Pass** *(Hero Offer)* | **\$29 one-time** | Full **JobMise Pro** access for 90 days — no auto-renewal trap |
| **Coach / Cohort Plan** *(Phase 3)* | **\$7 / seat / month** (min 10 seats) | Multi-seat provisioning, shared STAR & prep templates, cohort progress dashboard |

---

## 5. Unit Economics & Infrastructure Scaling

Because JobMise uses **BYO-AI** and deterministic local compute, unit economics are unusually strong:

| Scale Tier | Active Users | Infrastructure Stack | Monthly Cost | Break-Even Paid Users (at \$12/mo) |
|---|---|---|---|---|
| **Tier 0 (Live Now)** | 1–15 beta users | Azure F1 Free + Azure SQL Serverless Free + Cloudflare Workers/Email/Cache/Analytics Free | **\$0 / mo** | 0 |
| **Tier 1 (Public Launch)** | 50–500 users | Azure App Service **B1** (~\$13/mo) + Azure SQL Basic/Serverless (~\$5–\$15/mo) + Blob Storage (~\$1/mo) + Free-tier SMTP/ACS | **~\$20–\$30 / mo** | **3 users** |
| **Tier 2 (Growth)** | 500–3,000 users | Azure App Service **B2/P0v3** (~\$55/mo) + Azure SQL S1 (~\$30/mo) + Blob/Observability (~\$10/mo) | **~\$95 / mo** | **8 users** |

- **Gross Margin at Scale:** **~90–94%** (after Stripe's 2.9% + \$0.30 payment processing and Azure hosting).

---

## 6. 12-Month Execution & Distribution Timeline

### Phase 1: Validation, Analytics & Network-Separated Distribution (Months 1–2 | Target: 50–150 Users, \$0–\$200/mo)
> **Founder Boundary (Network Separation):** Keep JobMise cleanly separate from LinkedIn and direct employer/recruiter networks until it has proven traction. Focus 100% on **inbound, directory, and pseudonymous channels** (Official MCP Registry, Glama/PulseMCP/Smithery, Claude/Cursor directories, Chrome Web Store, Google/Bing SEO guides, and pseudonymous Reddit/HN).

- **Week 1–2 (Analytics & Discovery Foundation):**
  - ✅ Cloudflare Web Analytics live on `jobmise.com` (`\$0/mo`, cookieless).
  - ✅ `JSON-LD` (`SoftwareApplication` + `Article`), `robots.txt`, `sitemap.xml`, OpenGraph/Twitter cards, and `llms.txt` live.
  - ✅ Submitted `https://jobmise.com/sitemap.xml` to **Google Search Console**.
  - ✅ Published JobMise's read-only MCP server (`com.jobmise/jobmise-mcp` v0.3.0) to the **Official MCP Registry** (`registry.modelcontextprotocol.io`, verified via DNS TXT on `jobmise.com`) so **Glama**, **PulseMCP**, and **Smithery** auto-index it.
- **Week 3–4 (Anonymous & Inbound Beta Launches):**
  - ✅ Shipped **1-click Guest Demo Sandbox (`/demo`)**, **5 SEO guides (`/guides`)**, **Terms of Service (`/Home/Terms`)**, **Resend outbound email**, and **Manifest V3 Chrome Extension**.
  - [ ] Submit to **Anthropic Claude Connector Directory** & `cursor.directory`.
  - [ ] Post pseudonymous walkthroughs in `r/ClaudeAI`, `r/cursor`, `r/SideProject`, and `r/ExperiencedDevs` (no LinkedIn / day-job overlap).
  - [ ] Launch **Show HN** under a pseudonymous handle once ready (*"Show HN: JobMise – A never-submit job tracker with native MCP and Study Studio"*).
  - [ ] Collect anonymous feedback from 10 active beta users to confirm willingness to pay \$29/90-days.

### Phase 2: Monetization & Acquisition Channels (Months 3–6 | Target: 50–150 Paid Users, \$600–\$2,000/mo)
- **Month 3 (Payments & Reliability):**
  - [ ] Upgrade Azure App Service to **B1** (~\$13/mo) once daily active traffic approaches F1 CPU limits.
  - [ ] Wire free-tier transactional email (`noreply@jobmise.com`) for self-serve password resets and optional `DailyDigestFunction` morning briefs.
  - [ ] Add **Terms of Service**, **LLC / business bank account**, and **Stripe Checkout** (`\$29` 90-Day Pass + `\$12/mo` Pro).
- **Month 4–5 (Chrome Web Store + SEO/AEO Content Engine):**
  - [ ] Package the bookmarklet into a lightweight **Chrome Extension** (1-click capture for LinkedIn, Greenhouse, Lever, Ashby, Workday, Workable — never submits) and publish on the Chrome Web Store.
  - [ ] Publish 5 high-intent evergreen SEO guides on `jobmise.com/guides/...`:
    1. *Connect Claude, Cursor, or ChatGPT to Your Job Search via MCP*
    2. *Why Auto-Apply Bots Get You Filtered Out (And What Works Instead)*
    3. *Workday, Greenhouse & Lever ATS Form Survival Guide*
    4. *How to Build a Reusable STAR Story Bank for Technical Interviews*
    5. *Total Compensation Calculator: Comparing Base, Bonus, Equity & Remote Tradeoffs*
- **Month 6 (Referral Loop):**
  - [ ] Add a simple referral perk: *"Landed a role? Gift a friend 30 days of JobMise Pro free"* — turning happy churn into organic word-of-mouth.

### Phase 3: Compounding Indie SaaS & B2B Pilot (Months 7–12 | Target: 250–600 Paid Users/Qtr, \$3,000–\$10,000/mo)
- **Months 7–9:**
  - [ ] Launch **Anthropic Claude Connector Directory** & **Cursor Directory** listings for `jobmise-mcp`.
  - [ ] Partner with 3–5 independent tech career coaches or coding bootcamps on the **\$7/seat/mo** cohort plan.
  - [ ] Add Unparsed Forwarded-Email Review Queue on `/Import` and optional Whisper-local / BYO-key transcript helpers.
- **Months 10–12:**
  - [ ] Evaluate dedicated B2B coach dashboard (client read-only progress view, with explicit candidate consent).
  - [ ] Target **\$5,000–\$10,000 MRR** (\$60k–\$120k ARR) as a profitable, solo-runnable SaaS with >90% margins.

---

## 7. Financial Scenarios (12-Month Outlook)

Assumes active founder-led distribution (Show HN, Reddit, LinkedIn, MCP Registry, Chrome Web Store, SEO).

| Scenario | Month 3 Revenue | Month 6 Revenue | Month 12 Revenue | Cumulative Year-1 Net Profit |
|---|---|---|---|---|
| **Conservative** *(slow organic, side-project pace)* | \$150/mo | \$450/mo | \$1,200/mo | ~\$5,500 |
| **Base Case** *(consistent weekly distribution + MCP + Chrome ext)* | \$400/mo | \$1,500/mo | \$4,500/mo | ~\$22,000 |
| **Upside** *(strong Show HN / MCP breakout + 5 B2B cohorts)* | \$1,000/mo | \$3,500/mo | \$10,000/mo | ~\$55,000+ |

---

## 8. Key Risks & Mitigations

| Risk | Likelihood | Mitigation |
|---|---|---|
| **"Happy churn"** (users get hired and cancel in 2–4 months) | High | Lead with the **\$29 90-Day Search Pass**, build a "gift a friend" referral loop upon offer acceptance, and layer in B2B career coaches/bootcamps. |
| **Zero-distribution trap** ("build it and nobody comes") | High | Treat Month 1–2 as 70% distribution / 30% code: Official MCP Registry, Show HN, Reddit, LinkedIn 60s demo video, and Chrome Web Store. |
| **Azure F1 Free CPU cap during a traffic spike** | Medium | Cloudflare static edge caching is already live (`cf-cache-status: HIT`). Upgrade to Azure B1 (~\$13/mo) immediately before posting on Hacker News. |
| **Missing password-reset emails** | Medium | Wire free-tier SMTP/ACS (`noreply@jobmise.com`) before opening paid tiers. |
| **Legal / Privacy compliance** | Low–Medium | Already ships self-serve JSON/CSV export, full account/data purge (`UserDataPurgeService`), explicit recording consent (`JOBHUNT-15`), and strict tenant isolation. Add Terms of Service + LLC before accepting Stripe payments. |

---

## 9. Ready-to-Use Launch Copy (Show HN / Reddit / LinkedIn)

> **Title:** Show HN: JobMise – A "never-submit" job search workbench with native MCP and Study Studio  
>
> **Body:**  
> I got tired of choosing between \$40/mo job trackers that charge for wrapped AI credits I already pay for, and auto-apply bots that spray junk into ATS portals and get candidates filtered out.  
>
> So I built **JobMise** (https://jobmise.com) — *"mise en place"* for your job search:  
> - **Strict never-submit rule:** It never logs into job boards or submits applications for you. It prepares and visualizes; you review and apply as yourself.  
> - **Bring-Your-Own-AI:** Connect Claude, Cursor, ChatGPT, or Codex via our read-only MCP server (`POST https://jobmise.com/mcp`) or one-link `/llms.txt` — or export fact-locked Markdown/JSON packets.  
> - **Zero-LLM built-in prep:** Deterministic resume-vs-posting skill overlap, an interactive Study Studio (flashcards + rapid-fire recall quiz from your own STAR stories & gap bridges), Live Call Cheat Sheet, BYO Transcript Self-Review, Offer/Total-Comp Comparator, and free `track+<token>@jobmise.com` email forwarding to auto-sync ATS confirmations and interview invites.  
>
> Currently free in open beta. Would love honest feedback from anyone actively interviewing or building MCP workflows!


---

## Appendix A — Free-Tier Outbound Email Decision (`noreply@jobmise.com`)

**Goal:** Enable self-serve password resets (`ForgotPassword.cshtml`) and optional `DailyDigestFunction` morning emails at **\$0/month** using DNS we already control on Cloudflare (`jobmise.com`).

| Provider | Free Tier | Daily Cap | Branding | Paid Floor | Verdict for JobMise |
|---|---|---|---|---|---|
| **Resend** *(Recommended)* | **3,000 emails/mo** | 100/day | Clean (no footer) | \$20/mo (50k) | **Winner** — clean REST API, 3 custom domains, zero branding, instant Cloudflare DNS setup |
| **Brevo** | ~9,000/mo | 300/day | Forced `"Sent with Brevo"` footer | \$9/mo | Good backup, but forced branding hurts trust on password resets |
| **Postmark** | 100 emails/mo | None | Clean | \$15/mo (10k) | Best deliverability at scale, but 100/mo free cap is too tight for beta |
| **Azure ACS Email** | Throttled dev tier | Tight per-min/hr caps | Clean | Pay-as-you-go | Over-engineered for MVP; already documented in `docs/decisions/acs-digest-email.md` |

**Implementation Plan (1 hour):**
1. Create free Resend account → verify `jobmise.com` (add DKIM + SPF TXT records via Cloudflare MCP).
2. Implement `IEmailSender` in ASP.NET Core calling `POST https://api.resend.com/emails` from `noreply@jobmise.com` using `Resend:ApiKey` in Azure App Settings.
3. Re-enable `ForgotPassword` email dispatch and optional `DailyDigestFunction` opt-in.

---

## Appendix B — Stripe Monetization & US Sales-Tax Architecture

### 1. Fee Comparison: One-Time Pass vs. Recurring Subscription
- **Hero Offer — \$29 One-Time 90-Day Search Pass:**
  - Uses standard **Stripe Checkout (`mode: "payment"`)** — **2.9% + \$0.30** = **\$1.14 fee** (**\$27.86 net**, ~96% payout).
  - **Avoids** the extra **0.7% Stripe Billing** recurring surcharge and eliminates subscription-cancellation anxiety (critical for job seekers!).
  - Implementation: Store `ProExpiresUtc` on `AspNetUsers` (or `UserEntitlement`), set to `UtcNow.AddDays(90)` on verified `checkout.session.completed` webhook (`Stripe-Signature` HMAC verified).
- **Optional Recurring — \$12/mo JobMise Pro:**
  - Uses **Stripe Billing (`mode: "subscription"`)** — `2.9% + \$0.30 + 0.7%` Billing (plus `+1.5%` international cards, `~0.5%` Stripe Tax if enabled → **~7–11% effective fee** globally).
  - Add only after 20+ users buy the \$29 90-Day Pass and ask for monthly billing.
- **Refund Policy:** Simple 7-day no-questions-asked refund (note: Stripe does not refund the original \$1.14 card processing fee).

### 2. US Sales-Tax Economic Nexus Thresholds (Solo Founder)
- **Most US states:** **\$100,000/year** in gross sales into that state before economic nexus registration is required (roughly half of states have repealed the old 200-transaction trap).
- **Major states:** California, Texas, and New York require **\$500,000/year**; Alabama & Mississippi require **\$250,000/year**.
- **Action:** Enable Stripe Tax threshold monitoring early (free to monitor) so you get alerted well before crossing any state's \$100k nexus threshold.

---

## Appendix C — Chrome Web Store (Manifest V3) & Legal/Compliance Checklist

### Chrome Web Store Submission (1-Click Job Capture Extension)
- **Fee:** One-time **\$5 USD** Chrome Web Store developer registration fee (requires Google 2-Step Verification).
- **Manifest V3 Rules:**
  - **Zero remote code execution** (all JS/CSS bundled locally in the `.zip` — no `eval()`, no remote script tags).
  - **Least-privilege permissions:** Use `"permissions": ["activeTab"]` only (captures the current posting tab only when the user clicks the JobMise icon — avoids slow `<all_urls>` manual review).
  - **Privacy Policy URL:** Point directly to `https://jobmise.com/Home/Privacy` and complete the **Limited Use certification** in the Developer Dashboard.

### Solo-Founder Legal & Privacy Pre-Revenue Checklist
1. **Terms of Service (`/Home/Terms`):** Add clear disclaimers (not a recruiting agency, never-submit responsibility stays with the candidate, acceptable use, limitation of liability, refund terms).
2. **Privacy Policy (`/Home/Privacy`):** Already covers self-serve JSON/CSV export and full account/data deletion (`UserDataPurgeService`); add Stripe as payment processor and Cloudflare Web Analytics (cookieless) disclosure.
3. **Entity & Banking:** Start beta as a Sole Proprietor (`\$0` cost); form a single-member LLC + dedicated business checking account once crossing **~\$500–\$1,000/month** in revenue (or before signing B2B bootcamp/coach contracts).

---

## Appendix D — B2B Tech Career Coach & Bootcamp Outreach Script (Phase 3)

> **Subject:** Free job-search workbench for your cohort (BYO-AI, zero auto-apply spam)  
>
> Hi [Name],  
>  
> I built **JobMise** (https://jobmise.com) for technical job seekers who use Claude/ChatGPT to prepare — without touching auto-apply bots that get candidates filtered out by ATS spam checks.  
>  
> Every student gets deterministic resume-vs-posting fit checks, an interactive Study Studio (flashcards + rapid-fire recall quiz from their own STAR stories), a Live Call Cheat Sheet, an Offer/Total-Comp Comparator, and free `track+<token>@jobmise.com` email auto-sync.  
>  
> I'd love to give your next cohort free access for 60 days in exchange for honest feedback. You can test-drive it right now with zero signup at https://jobmise.com/demo.  
>  
> Open to a quick 10-minute look?  
> — Raymond
