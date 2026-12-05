using JobHuntHQ.Models;
using JobHuntHQ.Services;
using Xunit;

namespace JobHuntHQ.Tests.Unit;

public class PipelineAnalyticsTests
{
    [Fact]
    public void Compute_EmptyList_ReturnsZeroMetricsAndSixVelocityWeeks()
    {
        var today = new DateOnly(2026, 12, 5);
        var snap = PipelineAnalyticsService.Compute(Array.Empty<JobApplication>(), today);

        Assert.Equal(0, snap.TotalTracked);
        Assert.Equal(0, snap.SubmittedCount);
        Assert.Equal(6, snap.WeeklyVelocity.Count);
        Assert.Equal(4, snap.Funnel.Count);
        Assert.Empty(snap.FitPerformance);
    }

    [Fact]
    public void Compute_MixedPipeline_CalculatesFunnel_Velocity_FitPerformance_AndQuietCount()
    {
        var today = new DateOnly(2026, 12, 5);
        var apps = new List<JobApplication>
        {
            new() { Id = 1, Company = "A", RoleTitle = "Eng", Status = ApplicationStatus.Saved, FitVerdict = "Strong fit" },
            new() { Id = 2, Company = "B", RoleTitle = "Eng", Status = ApplicationStatus.Applied, DateApplied = today.AddDays(-2), FitVerdict = "Strong fit" },
            new() { Id = 3, Company = "C", RoleTitle = "Eng", Status = ApplicationStatus.Applied, DateApplied = today.AddDays(-20), FitVerdict = "Possible" },
            new() { Id = 4, Company = "D", RoleTitle = "Eng", Status = ApplicationStatus.Screening, DateApplied = today.AddDays(-5), FitVerdict = "Strong fit" },
            new() { Id = 5, Company = "E", RoleTitle = "Eng", Status = ApplicationStatus.Interview, DateApplied = today.AddDays(-10), FitVerdict = "Strong fit" },
            new() { Id = 6, Company = "F", RoleTitle = "Eng", Status = ApplicationStatus.Offer, DateApplied = today.AddDays(-15), FitVerdict = "Strong fit" },
            new() { Id = 7, Company = "G", RoleTitle = "Eng", Status = ApplicationStatus.Rejected, DateApplied = today.AddDays(-8), FitVerdict = "Possible" },
        };

        var snap = PipelineAnalyticsService.Compute(apps, today);

        Assert.Equal(7, snap.TotalTracked);
        Assert.Equal(6, snap.SubmittedCount);
        Assert.Equal(4, snap.RespondedCount); // Screening + Interview + Offer + Rejected
        Assert.Equal(3, snap.InterviewOrOfferCount); // Screening + Interview + Offer
        Assert.Equal(1, snap.OfferCount);
        Assert.Equal(1, snap.QuietOver14DaysCount); // App C (20 days old Applied)
        Assert.Equal(2, snap.AppliedLast7Days); // App B + App D
        Assert.Equal(6, snap.WeeklyVelocity.Count);
        Assert.Contains(snap.FitPerformance, f => f.Verdict == "Strong fit" && f.Submitted == 4 && f.Progressed == 3);
        Assert.NotEmpty(snap.Insights);
    }
}
