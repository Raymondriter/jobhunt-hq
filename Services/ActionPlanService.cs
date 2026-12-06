using JobHuntHQ.Models;

namespace JobHuntHQ.Services;

public sealed record DailyActionItem(
    string PriorityTag,
    string BadgeClass,
    string Title,
    string Reason,
    string ActionLabel,
    string Controller,
    string Action,
    int? ApplicationId);

/// <summary>
/// Deterministic, zero-cost ($0) "Today's Top 3 Actions" engine for /dashboard.
/// Ranks the user's highest-leverage next moves strictly from their own pipeline state.
/// </summary>
public static class ActionPlanService
{
    public static IReadOnlyList<DailyActionItem> BuildTopActions(
        IReadOnlyList<JobApplication> allApps,
        IReadOnlyList<InterviewRound> digestInterviews,
        IReadOnlyList<JobApplication> dueSoon,
        IReadOnlyList<JobApplication> quietApplications,
        DateOnly today)
    {
        var items = new List<DailyActionItem>();
        var usedAppIds = new HashSet<int>();

        // 1. Highest priority: Upcoming interview in the next 48 hours
        foreach (var round in digestInterviews.OrderBy(r => r.ScheduledLocal))
        {
            if (items.Count >= 3) break;
            if (round.JobApplication is null || !usedAppIds.Add(round.JobApplicationId)) continue;

            var when = round.ScheduledLocal.HasValue
                ? $"{round.ScheduledLocal.Value:ddd MMM d, HH:mm} {round.TimeZoneLabel}".Trim()
                : "Upcoming soon";
            items.Add(new DailyActionItem(
                PriorityTag: "Interview soon",
                BadgeClass: "status-pill-interview",
                Title: $"Rehearse for {round.JobApplication.Company} — Round {round.RoundNumber} ({round.RoundType})",
                Reason: $"{when}. Run your 60s pitch & Study Studio flashcards before the call.",
                ActionLabel: "Open Study Studio",
                Controller: "Applications",
                Action: "Interview",
                ApplicationId: round.JobApplicationId));
        }

        // 2. Overdue or due-today follow-ups
        foreach (var app in dueSoon.OrderBy(a => a.NextActionDue))
        {
            if (items.Count >= 3) break;
            if (!usedAppIds.Add(app.Id)) continue;

            var isOverdue = app.NextActionDue.HasValue && app.NextActionDue.Value < today;
            var dueLabel = isOverdue
                ? $"Overdue since {app.NextActionDue:MMM d}"
                : $"Due {app.NextActionDue:MMM d}";
            var taskText = string.IsNullOrWhiteSpace(app.NextAction)
                ? "Send a concise follow-up check-in"
                : app.NextAction.Trim();

            items.Add(new DailyActionItem(
                PriorityTag: isOverdue ? "Overdue" : "Due soon",
                BadgeClass: isOverdue ? "status-pill-rejected" : "status-pill-screening",
                Title: $"{app.Company} ({app.RoleTitle})",
                Reason: $"{dueLabel} — {taskText}",
                ActionLabel: "Open & draft follow-up",
                Controller: "Applications",
                Action: "Details",
                ApplicationId: app.Id));
        }

        // 3. Strong-fit Saved applications ready to prepare & apply
        var strongSaved = allApps
            .Where(a => a.Status == ApplicationStatus.Saved
                && string.Equals(a.FitVerdict, "Strong fit", StringComparison.OrdinalIgnoreCase))
            .OrderByDescending(a => a.UpdatedUtc);
        foreach (var app in strongSaved)
        {
            if (items.Count >= 3) break;
            if (!usedAppIds.Add(app.Id)) continue;

            items.Add(new DailyActionItem(
                PriorityTag: "Strong fit",
                BadgeClass: "status-pill-offer",
                Title: $"Prepare & apply to {app.Company} — {app.RoleTitle}",
                Reason: "Scored Strong fit against your Search Profile. Export your fact-locked AI packet and apply as yourself.",
                ActionLabel: "Prepare packet",
                Controller: "Applications",
                Action: "Prepare",
                ApplicationId: app.Id));
        }

        // 4. Quiet applied roles (7+ days with no follow-up scheduled)
        foreach (var app in quietApplications)
        {
            if (items.Count >= 3) break;
            if (!usedAppIds.Add(app.Id)) continue;

            var days = app.DateApplied.HasValue ? today.DayNumber - app.DateApplied.Value.DayNumber : 7;
            items.Add(new DailyActionItem(
                PriorityTag: "Check in",
                BadgeClass: "status-pill-applied",
                Title: $"Follow up with {app.Company} — {app.RoleTitle}",
                Reason: $"Applied {days} days ago with no follow-up scheduled yet.",
                ActionLabel: "Draft check-in",
                Controller: "Applications",
                Action: "Details",
                ApplicationId: app.Id));
        }

        return items;
    }
}
