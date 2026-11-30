using JobHuntHQ.Models;

namespace JobHuntHQ.Services;

public sealed record FunnelStageMetric(string Label, int Count, int PercentOfSubmitted, string ColorClass);

public sealed record WeeklyVelocityBucket(string WeekLabel, DateOnly WeekStart, int Count, int BarHeightPercent);

public sealed record FitPerformanceRow(string Verdict, int Submitted, int Progressed, int? ProgressRatePercent);

public sealed class PipelineAnalyticsSnapshot
{
    public int TotalTracked { get; init; }
    public int SubmittedCount { get; init; }
    public int RespondedCount { get; init; }
    public int InterviewOrOfferCount { get; init; }
    public int OfferCount { get; init; }
    public int QuietOver14DaysCount { get; init; }
    public int AppliedLast7Days { get; init; }
    public List<FunnelStageMetric> Funnel { get; init; } = new();
    public List<WeeklyVelocityBucket> WeeklyVelocity { get; init; } = new();
    public List<FitPerformanceRow> FitPerformance { get; init; } = new();
    public List<string> Insights { get; init; } = new();
}

/// <summary>
/// Pure deterministic, zero-cost ($0) pipeline analytics engine computing
/// stage conversion funnels, 6-week velocity, fit-verdict effectiveness,
/// and concise factual insights from a user's own applications.
/// </summary>
public static class PipelineAnalyticsService
{
    public static PipelineAnalyticsSnapshot Compute(IReadOnlyList<JobApplication> apps, DateOnly today)
    {
        var submitted = apps
            .Where(a => a.Status != ApplicationStatus.Saved && a.Status != ApplicationStatus.Withdrawn)
            .ToList();
        var submittedCount = submitted.Count;

        var respondedCount = submitted.Count(a =>
            a.Status is ApplicationStatus.Screening or ApplicationStatus.Interview or ApplicationStatus.Offer or ApplicationStatus.Rejected);
        var interviewOrOfferCount = submitted.Count(a =>
            a.Status is ApplicationStatus.Screening or ApplicationStatus.Interview or ApplicationStatus.Offer);
        var offerCount = submitted.Count(a => a.Status == ApplicationStatus.Offer);

        int Pct(int count) => submittedCount > 0 ? (int)Math.Round(100.0 * count / submittedCount) : 0;

        var funnel = new List<FunnelStageMetric>
        {
            new("Submitted", submittedCount, submittedCount > 0 ? 100 : 0, "funnel-bar-applied"),
            new("Any response", respondedCount, Pct(respondedCount), "funnel-bar-responded"),
            new("Screen / Interview", interviewOrOfferCount, Pct(interviewOrOfferCount), "funnel-bar-interview"),
            new("Offer", offerCount, Pct(offerCount), "funnel-bar-offer")
        };

        // 6-week velocity buckets (Monday-aligned)
        var daysSinceMonday = ((int)today.DayOfWeek + 6) % 7;
        var currentWeekStart = today.AddDays(-daysSinceMonday);
        var weekStarts = Enumerable.Range(0, 6)
            .Select(i => currentWeekStart.AddDays(-7 * (5 - i)))
            .ToList();

        var rawCounts = weekStarts.Select(ws =>
        {
            var we = ws.AddDays(6);
            var c = submitted.Count(a =>
            {
                var d = a.DateApplied ?? a.DateSaved;
                return d >= ws && d <= we;
            });
            return (WeekStart: ws, Count: c);
        }).ToList();

        var maxWeek = Math.Max(1, rawCounts.Max(x => x.Count));
        var velocity = rawCounts.Select(x => new WeeklyVelocityBucket(
            x.WeekStart.ToString("MMM d"),
            x.WeekStart,
            x.Count,
            x.Count == 0 ? 4 : Math.Max(12, (int)Math.Round(100.0 * x.Count / maxWeek))
        )).ToList();

        var appliedLast7Days = submitted.Count(a => (a.DateApplied ?? a.DateSaved) >= today.AddDays(-6));
        var quietOver14 = apps.Count(a =>
            a.Status == ApplicationStatus.Applied
            && a.DateApplied.HasValue
            && a.DateApplied.Value <= today.AddDays(-14));

        // Fit verdict effectiveness
        var fitPerf = submitted
            .GroupBy(a => string.IsNullOrWhiteSpace(a.FitVerdict) ? FitCheckService.VerdictNotChecked : a.FitVerdict!)
            .Select(g =>
            {
                var sub = g.Count();
                var prog = g.Count(a => a.Status is ApplicationStatus.Screening or ApplicationStatus.Interview or ApplicationStatus.Offer);
                return new FitPerformanceRow(g.Key, sub, prog, sub > 0 ? (int)Math.Round(100.0 * prog / sub) : null);
            })
            .OrderByDescending(r => r.Submitted)
            .ToList();

        var insights = new List<string>();
        if (submittedCount == 0)
        {
            insights.Add("Save or import applications to unlock your live conversion funnel and weekly pace.");
        }
        else
        {
            insights.Add($"Momentum: {appliedLast7Days} application{(appliedLast7Days == 1 ? "" : "s")} submitted in the last 7 days ({submittedCount} total submitted).");
            if (interviewOrOfferCount > 0)
            {
                insights.Add($"Interview conversion: {Pct(interviewOrOfferCount)}% ({interviewOrOfferCount} of {submittedCount} submitted reached Screening/Interview/Offer).");
            }
            if (quietOver14 > 0)
            {
                insights.Add($"{quietOver14} applied role{(quietOver14 == 1 ? " has" : "s have")} been quiet for 14+ days — consider a brief follow-up or moving stale ones to Ghosted.");
            }
        }

        return new PipelineAnalyticsSnapshot
        {
            TotalTracked = apps.Count,
            SubmittedCount = submittedCount,
            RespondedCount = respondedCount,
            InterviewOrOfferCount = interviewOrOfferCount,
            OfferCount = offerCount,
            QuietOver14DaysCount = quietOver14,
            AppliedLast7Days = appliedLast7Days,
            Funnel = funnel,
            WeeklyVelocity = velocity,
            FitPerformance = fitPerf,
            Insights = insights
        };
    }
}
