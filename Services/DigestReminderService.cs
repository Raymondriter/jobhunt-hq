using JobHuntHQ.Models;

namespace JobHuntHQ.Services;

/// <summary>
/// Free-tier daily digest for the signed-in dashboard: overdue follow-ups,
/// follow-ups due within 48 hours, and interviews in that same window.
/// Computed on page load (no ACS, no extra Azure resources). Window matches
/// JOBHUNT-4 / PRODUCT.md and JobHuntHQ.Functions.DigestWindow.
/// </summary>
public static class DigestReminderService
{
    /// <summary>Same 48-hour look-ahead as the Functions digest (JOBHUNT-4).</summary>
    public const int LookAheadDays = 2;

    public static DateOnly Horizon(DateOnly today) => today.AddDays(LookAheadDays);

    public static bool IsClosedStatus(ApplicationStatus status) =>
        status is ApplicationStatus.Rejected or ApplicationStatus.Ghosted or ApplicationStatus.Withdrawn;

    /// <summary>
    /// Overdue + due-within-48h follow-ups for one user, closed statuses excluded.
    /// </summary>
    public static IReadOnlyList<JobApplication> SelectFollowUps(
        IEnumerable<JobApplication> applications,
        string userId,
        DateOnly today)
    {
        var horizon = Horizon(today);
        return applications
            .Where(a => string.Equals(a.UserId, userId, StringComparison.Ordinal))
            .Where(a => a.NextActionDue != null
                        && a.NextActionDue <= horizon
                        && !IsClosedStatus(a.Status))
            .OrderBy(a => a.NextActionDue)
            .ThenBy(a => a.Id)
            .ToList();
    }

    /// <summary>
    /// Incomplete interview rounds scheduled today through the 48-hour horizon, for one user.
    /// </summary>
    public static IReadOnlyList<InterviewRound> SelectUpcomingInterviews(
        IEnumerable<InterviewRound> rounds,
        string userId,
        DateOnly today)
    {
        var horizon = Horizon(today);
        return rounds
            .Where(r => string.Equals(r.UserId, userId, StringComparison.Ordinal))
            .Where(r => !r.Completed
                        && r.ScheduledLocal != null
                        && DateOnly.FromDateTime(r.ScheduledLocal.Value) >= today
                        && DateOnly.FromDateTime(r.ScheduledLocal.Value) <= horizon
                        && r.JobApplication != null
                        && !IsClosedStatus(r.JobApplication.Status))
            .OrderBy(r => r.ScheduledLocal)
            .ThenBy(r => r.RoundNumber)
            .ToList();
    }
}
