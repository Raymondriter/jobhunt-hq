using JobHuntHQ.Models;

namespace JobHuntHQ.Services;

public sealed record EmailDraftTemplate(
    string Key,
    string Title,
    string Subject,
    string Body,
    string MailtoUrl);

/// <summary>
/// Pure deterministic, zero-cost ($0) email draft generator for common job-search
/// touchpoints (post-interview thank-you, polite follow-up check-in, compensation
/// alignment, and graceful withdrawal). Generates copy-ready text and mailto: links.
/// </summary>
public static class EmailDraftService
{
    public static IReadOnlyList<EmailDraftTemplate> BuildDrafts(
        JobApplication app,
        InterviewRound? focusRound = null)
    {
        var company = string.IsNullOrWhiteSpace(app.Company) ? "[Company]" : app.Company.Trim();
        var role = string.IsNullOrWhiteSpace(app.RoleTitle) ? "the role" : app.RoleTitle.Trim();
        var contact = !string.IsNullOrWhiteSpace(focusRound?.Interviewers)
            ? focusRound!.Interviewers!.Split(',', '&', ';')[0].Trim()
            : "Hiring Team";
        var roundLabel = !string.IsNullOrWhiteSpace(focusRound?.RoundType)
            ? focusRound!.RoundType.Trim()
            : "our conversation";

        var drafts = new List<EmailDraftTemplate>
        {
            Create(
                key: "thank-you",
                title: "Post-interview thank-you",
                subject: $"Thank you — {role} ({company})",
                body:
$@"Hi {contact},

Thank you for taking the time to speak with me during {roundLabel} for the {role} role at {company}. I enjoyed learning more about the team's priorities and how this role contributes to them.

Our discussion reinforced my excitement about bringing my background to {company}. Please let me know if I can share any additional context or examples as you continue through the process.

Best regards,
[Your Name]"),

            Create(
                key: "follow-up",
                title: "Polite follow-up check-in",
                subject: $"Following up: {role} at {company}",
                body:
$@"Hi {contact},

I hope your week is going well. I wanted to briefly check in on my application for the {role} position at {company} and reiterate my strong interest in the team.

I'd be glad to provide any additional information that would be helpful. Looking forward to hearing from you when you have an update.

Best regards,
[Your Name]"),

            Create(
                key: "comp-alignment",
                title: "Compensation & leveling check",
                subject: $"Quick question on {role} — {company}",
                body:
$@"Hi {contact},

Thank you again for moving my candidacy forward for the {role} role at {company}. Before our next conversation, could you share the budgeted compensation range and target level for this role so we can make sure we're aligned early?

Thanks so much,
[Your Name]"),

            Create(
                key: "withdraw",
                title: "Graceful withdrawal",
                subject: $"Update on my candidacy — {role} ({company})",
                body:
$@"Hi {contact},

Thank you for your time and consideration for the {role} role at {company}. After careful thought, I've decided to withdraw my application to pursue another opportunity that aligns closely with my next step.

I truly appreciated speaking with you and wish the {company} team all the best with the search.

Best regards,
[Your Name]")
        };

        return drafts;
    }

    private static EmailDraftTemplate Create(string key, string title, string subject, string body)
    {
        var mailto = $"mailto:?subject={Uri.EscapeDataString(subject)}&body={Uri.EscapeDataString(body)}";
        return new EmailDraftTemplate(key, title, subject, body, mailto);
    }
}
