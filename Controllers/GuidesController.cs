using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace JobHuntHQ.Controllers;

public sealed record GuideArticle(
    string Slug,
    string Title,
    string Subtitle,
    string ReadTime,
    string Category,
    IReadOnlyList<(string Heading, IReadOnlyList<string> Paragraphs)> Sections);

/// <summary>
/// Public evergreen SEO &amp; AI-search (AEO) guides at /guides and /guides/{slug}.
/// Zero database queries — static, fast, and cacheable.
/// </summary>
[AllowAnonymous]
public class GuidesController : Controller
{
    public static readonly IReadOnlyList<GuideArticle> AllGuides = new List<GuideArticle>
    {
        new(
            Slug: "connect-claude-cursor-mcp",
            Title: "Connect Claude, Cursor, or ChatGPT to Your Job Search via MCP",
            Subtitle: "Stop paying $40/mo for wrapped AI credits. Plug your existing AI assistant into JobMise's read-only Model Context Protocol server in 60 seconds.",
            ReadTime: "4 min read",
            Category: "BYO-AI & MCP",
            Sections: new[]
            {
                ("Why Bring-Your-Own-AI beats wrapped job-tracker subscriptions", (IReadOnlyList<string>)new[]
                {
                    "Most legacy job trackers charge $29–$45/month primarily to resell wrapped LLM prompts you already pay for in Claude Pro, ChatGPT Plus, Cursor, or Codex.",
                    "JobMise flips the model: your pipeline, Search Profile, STAR Story Bank, and fact-locked Interview Prep Packets are exposed over a read-only Streamable HTTP MCP server at https://jobmise.com/mcp (published on the Official MCP Registry as com.jobmise/jobmise-mcp)."
                }),
                ("30-second setup (Claude Desktop, Cursor, Codex, Antigravity)", (IReadOnlyList<string>)new[]
                {
                    "1. Sign in to JobMise and open Search Profile (/Profile).",
                    "2. Generate a personal Bearer token (jhq_...) with applications:read and profile:read scopes.",
                    "3. Click 'Copy MCP config (JSON)' and paste it into your MCP client config. Your AI immediately gains 6 read-only tools: list_applications, get_application, get_profile, get_interview_packet, list_stories, and get_analytics.",
                    "4. For assistants without native MCP (like ChatGPT web), click 'Copy /llms.txt link' or export a single fact-locked Markdown packet."
                }),
                ("Strict safety boundaries (never-submit invariant)", (IReadOnlyList<string>)new[]
                {
                    "Every tool on /mcp carries readOnlyHint: true and destructiveHint: false. There is no submit endpoint anywhere in JobMise—your AI helps you prepare, score, and rehearse while you always review and apply as yourself."
                })
            }),

        new(
            Slug: "why-auto-apply-bots-fail",
            Title: "Why Auto-Apply Bots Get You Filtered Out (And What Works Instead)",
            Subtitle: "Enterprise ATS platforms deployed behavioral anti-fraud layers in 2025–2026. Here is how to prepare faster without tripping bot detectors.",
            ReadTime: "5 min read",
            Category: "Strategy",
            Sections: new[]
            {
                ("The ATS counter-offensive against mass auto-apply", (IReadOnlyList<string>)new[]
                {
                    "As auto-apply bots flooded job portals with hundreds of low-intent submissions per candidate, major ATS platforms (including Greenhouse Real Talent, Workday, and Lever) rolled out behavioral screening, timing telemetry, and duplicate-pattern detection.",
                    "When a bot completes a 50-field form in 4 seconds with generic AI-generated answers, recruiters either auto-archive the submission or flag the candidate profile."
                }),
                ("What actually converts in 2026", (IReadOnlyList<string>)new[]
                {
                    "1. Filter ruthlessly BEFORE you apply: check every posting against your pay floor, remote requirement, must-haves, and deal-breakers deterministically.",
                    "2. Anchor answers in real, verifiable projects: never let an AI invent skills or years of experience—prepare honest gap bridges for adjacent stacks.",
                    "3. Apply selectively as a human: submit 5 high-fit, well-prepared applications rather than 100 bot-sprayed ones, and follow up cleanly after 7 days."
                })
            }),

        new(
            Slug: "ats-form-survival-guide",
            Title: "Workday, Greenhouse & Lever ATS Form Survival Guide",
            Subtitle: "What to expect on every major employer portal—form length, resume parsing traps, and knockout questions.",
            ReadTime: "5 min read",
            Category: "ATS Playbook",
            Sections: new[]
            {
                ("Workday (22–35 minutes, 5–7 page wizard)", (IReadOnlyList<string>)new[]
                {
                    "Workday requires a separate account per employer and frequently misparses multi-column or stylized PDFs. Keep a plain, single-column resume PDF and have your standing answers (work authorization, relocation, target pay) ready to paste verbatim."
                }),
                ("Greenhouse (6–9 minutes, 1–2 pages)", (IReadOnlyList<string>)new[]
                {
                    "No account required—applications tie to your email. Watch closely for 2–5 custom free-text intent questions ('Why this team?'). Draft concise, specific answers grounded in real company research rather than boilerplate."
                }),
                ("Lever, Ashby & Workable (4–8 minutes, single page)", (IReadOnlyList<string>)new[]
                {
                    "Short single-page forms where knockout questions (work authorization, sponsorship) can trigger automatic archiving. Always double-check auto-parsed fields after uploading your PDF."
                })
            }),

        new(
            Slug: "technical-star-story-bank",
            Title: "How to Build a Reusable STAR Story Bank for Technical Interviews",
            Subtitle: "Turn 5–7 real production wins into crisp 90-second stories that map cleanly to leadership, scale, debugging, and architecture questions.",
            ReadTime: "4 min read",
            Category: "Interview Prep",
            Sections: new[]
            {
                ("The 20 / 60 / 20 pacing rule", (IReadOnlyList<string>)new[]
                {
                    "Strong senior candidates spend ~20% on Situation & Task (context in 2 sentences), ~60% on their personal Action ('I designed', 'I debugged', 'I aligned'—not vague 'we'), and ~20% on a quantified Result (%, latency ms, dollars saved, zero downtime)."
                }),
                ("Tag once, match automatically to every posting", (IReadOnlyList<string>)new[]
                {
                    "Save 5–7 real stories in JobMise's STAR Story Bank with skill tags (e.g., Azure, SQL, Incident Response, Cross-Team Alignment). Every time you open an application's Interview Prep workspace, JobMise ranks your matching stories and turns them into timed 90-second Study Studio flashcards."
                })
            }),

        new(
            Slug: "total-comp-offer-comparison",
            Title: "Total Compensation Calculator: Comparing Base, Bonus, Equity & Remote Tradeoffs",
            Subtitle: "A higher base salary isn't always the best offer. Compare cash, bonus probability, equity liquidity, and commute costs side by side.",
            ReadTime: "4 min read",
            Category: "Negotiation",
            Sections: new[]
            {
                ("Look beyond headline base salary", (IReadOnlyList<string>)new[]
                {
                    "A $180,000 remote offer with a 10% target bonus ($198k cash) often beats a $195,000 3-day-hybrid offer once you factor in $4,000–$8,000/year in commuting, parking, lunches, and 250+ hours of commute time."
                }),
                ("Discount illiquid startup equity honestly", (IReadOnlyList<string>)new[]
                {
                    "Public RSUs have transparent market value; private startup options carry liquidation risk and vesting cliffs. Compare offers both with and without equity using JobMise's interactive Offer & Total-Comp Comparator (/Applications/Compare) anchored against your Search Profile pay floor."
                })
            })
    };

    [HttpGet("/guides")]
    public IActionResult Index() => View(AllGuides);

    [HttpGet("/guides/{slug}")]
    public IActionResult Show(string slug)
    {
        var article = AllGuides.FirstOrDefault(g => string.Equals(g.Slug, slug, StringComparison.OrdinalIgnoreCase));
        if (article is null)
        {
            return NotFound();
        }
        return View(article);
    }
}
