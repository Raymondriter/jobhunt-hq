using JobHuntHQ.Models;
using JobHuntHQ.Services;
using Xunit;

namespace JobHuntHQ.Tests.Unit;

public class ActionPlanAndEmailDraftTests
{
    [Fact]
    public void BuildTopActions_PrioritizesUpcomingInterview_OverdueFollowUp_AndStrongFitSaved()
    {
        var today = new DateOnly(2026, 12, 6);
        var interviewApp = new JobApplication { Id = 1, Company = "Northstar Cloud", RoleTitle = "Staff Engineer", Status = ApplicationStatus.Interview };
        var round = new InterviewRound
        {
            Id = 10,
            JobApplicationId = 1,
            JobApplication = interviewApp,
            RoundNumber = 2,
            RoundType = "Architecture Panel",
            ScheduledLocal = new DateTime(2026, 12, 7, 11, 0, 0),
            TimeZoneLabel = "ET"
        };
        var overdueApp = new JobApplication
        {
            Id = 2,
            Company = "Cobalt Health",
            RoleTitle = "Principal Architect",
            Status = ApplicationStatus.Applied,
            NextAction = "Ping recruiter",
            NextActionDue = today.AddDays(-2)
        };
        var strongSaved = new JobApplication
        {
            Id = 3,
            Company = "Meridian Robotics",
            RoleTitle = "Lead .NET Engineer",
            Status = ApplicationStatus.Saved,
            FitVerdict = "Strong fit",
            UpdatedUtc = DateTime.UtcNow
        };
        var quietApp = new JobApplication
        {
            Id = 4,
            Company = "Redwood Analytics",
            RoleTitle = "Backend Engineer",
            Status = ApplicationStatus.Applied,
            DateApplied = today.AddDays(-12)
        };

        var actions = ActionPlanService.BuildTopActions(
            new[] { interviewApp, overdueApp, strongSaved, quietApp },
            new[] { round },
            new[] { overdueApp },
            new[] { quietApp },
            today);

        Assert.Equal(3, actions.Count);
        Assert.Equal("Interview soon", actions[0].PriorityTag);
        Assert.Equal(1, actions[0].ApplicationId);
        Assert.Equal("Overdue", actions[1].PriorityTag);
        Assert.Equal(2, actions[1].ApplicationId);
        Assert.Equal("Strong fit", actions[2].PriorityTag);
        Assert.Equal(3, actions[2].ApplicationId);
    }

    [Fact]
    public void BuildTopActions_FallsBackToQuietApplications_WhenNoUrgentItems()
    {
        var today = new DateOnly(2026, 12, 6);
        var quietApp = new JobApplication
        {
            Id = 9,
            Company = "Redwood Analytics",
            RoleTitle = "Backend Engineer",
            Status = ApplicationStatus.Applied,
            DateApplied = today.AddDays(-10)
        };

        var actions = ActionPlanService.BuildTopActions(
            new[] { quietApp },
            Array.Empty<InterviewRound>(),
            Array.Empty<JobApplication>(),
            new[] { quietApp },
            today);

        Assert.Single(actions);
        Assert.Equal("Check in", actions[0].PriorityTag);
        Assert.Contains("10 days ago", actions[0].Reason);
    }

    [Fact]
    public void BuildDrafts_GeneratesFourTemplates_WithPreFilledContextAndValidMailtoLinks()
    {
        var app = new JobApplication { Company = "Northstar Cloud", RoleTitle = "Senior Backend Engineer" };
        var round = new InterviewRound { RoundType = "System Design", Interviewers = "Jordan Taylor, Priya Nair" };

        var drafts = EmailDraftService.BuildDrafts(app, round);

        Assert.Equal(4, drafts.Count);
        Assert.Contains(drafts, d => d.Key == "thank-you" && d.Body.Contains("Jordan Taylor") && d.Body.Contains("System Design"));
        Assert.Contains(drafts, d => d.Key == "follow-up" && d.Subject.Contains("Northstar Cloud"));
        Assert.Contains(drafts, d => d.Key == "comp-alignment");
        Assert.Contains(drafts, d => d.Key == "withdraw");
        Assert.All(drafts, d =>
        {
            Assert.StartsWith("mailto:?subject=", d.MailtoUrl);
            Assert.Contains("&body=", d.MailtoUrl);
        });
    }
}
