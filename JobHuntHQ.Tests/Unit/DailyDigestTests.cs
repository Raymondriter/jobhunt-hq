using JobHuntHQ.Data;
using JobHuntHQ.Functions;
using JobHuntHQ.Models;
using JobHuntHQ.Services;
using Microsoft.EntityFrameworkCore;
using Xunit;

namespace JobHuntHQ.Tests.Unit;

public class DailyDigestTests
{
    private static readonly DateOnly Today = new(2026, 12, 2);

    [Theory]
    [InlineData(null, false)]
    [InlineData("", false)]
    [InlineData("false", false)]
    [InlineData("False", false)]
    [InlineData("0", false)]
    [InlineData("true", true)]
    [InlineData("TRUE", true)]
    [InlineData("1", true)]
    public void DigestWindow_IsEmailEnabled_DefaultsOffUnlessExplicitlyTrue(string? raw, bool expected)
    {
        Assert.Equal(expected, DigestWindow.IsEmailEnabled(raw));
    }

    [Fact]
    public void DigestWindow_CanSendEmail_RequiresFlagAndAcsSettings()
    {
        Assert.False(DigestWindow.CanSendEmail(null, "acs", "from@example.com"));
        Assert.False(DigestWindow.CanSendEmail("true", null, "from@example.com"));
        Assert.False(DigestWindow.CanSendEmail("true", "acs", ""));
        Assert.True(DigestWindow.CanSendEmail("true", "acs", "from@example.com"));
    }

    [Fact]
    public void DigestWindow_FollowUpHorizon_IsFortyEightHours()
    {
        Assert.Equal(2, DigestWindow.LookAheadDays);
        Assert.Equal(Today.AddDays(2), DigestWindow.FollowUpHorizon(Today));
        Assert.Equal(DigestReminderService.LookAheadDays, DigestWindow.LookAheadDays);
    }

    [Theory]
    [InlineData(2026, 11, 30, true)]  // overdue
    [InlineData(2026, 12, 2, true)]   // today
    [InlineData(2026, 12, 4, true)]   // exactly 48h horizon
    [InlineData(2026, 12, 5, false)]  // beyond 48h
    public void DigestWindow_IsFollowUpInWindow_IncludesOverdueAndFortyEightHours(
        int year, int month, int day, bool expected)
    {
        Assert.Equal(expected, DigestWindow.IsFollowUpInWindow(new DateOnly(year, month, day), Today));
    }

    [Fact]
    public void DigestWindow_IsFollowUpInWindow_NullDue_IsExcluded()
    {
        Assert.False(DigestWindow.IsFollowUpInWindow(null, Today));
    }

    [Theory]
    [InlineData(2026, 12, 1, 9, 0, false)] // yesterday
    [InlineData(2026, 12, 2, 9, 0, true)]  // today
    [InlineData(2026, 12, 4, 17, 0, true)] // horizon day
    [InlineData(2026, 12, 5, 9, 0, false)] // beyond
    public void DigestWindow_IsInterviewInWindow_UsesFortyEightHourLookAhead(
        int year, int month, int day, int hour, int minute, bool expected)
    {
        var scheduled = new DateTime(year, month, day, hour, minute, 0);
        Assert.Equal(expected, DigestWindow.IsInterviewInWindow(scheduled, Today));
    }

    [Fact]
    public void DigestWindow_IsEasternEightAm_TrueOnlyForEightAmEastern()
    {
        // 2026-01-15 is EST (UTC-5): 13:00 UTC == 8:00 AM Eastern
        var estEight = new DateTime(2026, 1, 15, 13, 0, 0, DateTimeKind.Utc);
        Assert.True(DigestWindow.IsEasternEightAm(estEight));
        Assert.False(DigestWindow.IsEasternEightAm(estEight.AddHours(-1)));

        // 2026-07-15 is EDT (UTC-4): 12:00 UTC == 8:00 AM Eastern
        var edtEight = new DateTime(2026, 7, 15, 12, 0, 0, DateTimeKind.Utc);
        Assert.True(DigestWindow.IsEasternEightAm(edtEight));
        Assert.False(DigestWindow.IsEasternEightAm(edtEight.AddHours(1)));
    }

    [Fact]
    public void DailyDigestFormatter_UsesFortyEightHourWording()
    {
        var items = new List<DigestItem>
        {
            new("Acme", "Engineer", "Follow up", Today.AddDays(-1))
        };
        var rendered = DailyDigestFormatter.Format(items, Array.Empty<DigestInterview>(), Today);
        Assert.Contains("48 hours", rendered.Subject);
        Assert.Contains("48 hours", rendered.PlainText);
        Assert.Contains("(OVERDUE)", rendered.PlainText);
    }

    [Fact]
    public void DigestReminderService_SelectFollowUps_IsolatesUsersAndRespectsWindow()
    {
        var apps = new List<JobApplication>
        {
            new()
            {
                Id = 1, UserId = "user-a", Company = "Alpha", RoleTitle = "Eng",
                Status = ApplicationStatus.Applied, NextActionDue = Today.AddDays(-1), NextAction = "Nudge"
            },
            new()
            {
                Id = 2, UserId = "user-a", Company = "FarOut", RoleTitle = "Eng",
                Status = ApplicationStatus.Applied, NextActionDue = Today.AddDays(5), NextAction = "Later"
            },
            new()
            {
                Id = 3, UserId = "user-a", Company = "ClosedCo", RoleTitle = "Eng",
                Status = ApplicationStatus.Rejected, NextActionDue = Today, NextAction = "Ignore"
            },
            new()
            {
                Id = 4, UserId = "user-b", Company = "Beta", RoleTitle = "PM",
                Status = ApplicationStatus.Applied, NextActionDue = Today, NextAction = "Call"
            }
        };

        var forA = DigestReminderService.SelectFollowUps(apps, "user-a", Today);
        Assert.Single(forA);
        Assert.Equal("Alpha", forA[0].Company);

        var forB = DigestReminderService.SelectFollowUps(apps, "user-b", Today);
        Assert.Single(forB);
        Assert.Equal("Beta", forB[0].Company);
        Assert.DoesNotContain(forB, a => a.Company == "Alpha");
    }

    [Fact]
    public void DigestReminderService_SelectUpcomingInterviews_IsolatesUsersAndWindow()
    {
        var appA = new JobApplication
        {
            Id = 10, UserId = "user-a", Company = "Alpha", RoleTitle = "Eng",
            Status = ApplicationStatus.Interview
        };
        var appB = new JobApplication
        {
            Id = 11, UserId = "user-b", Company = "Beta", RoleTitle = "PM",
            Status = ApplicationStatus.Interview
        };
        var rounds = new List<InterviewRound>
        {
            new()
            {
                Id = 1, UserId = "user-a", JobApplication = appA, JobApplicationId = 10,
                RoundNumber = 1, RoundType = "Screen", Completed = false,
                ScheduledLocal = Today.ToDateTime(new TimeOnly(10, 0))
            },
            new()
            {
                Id = 2, UserId = "user-a", JobApplication = appA, JobApplicationId = 10,
                RoundNumber = 2, RoundType = "Onsite", Completed = false,
                ScheduledLocal = Today.AddDays(5).ToDateTime(new TimeOnly(10, 0))
            },
            new()
            {
                Id = 3, UserId = "user-b", JobApplication = appB, JobApplicationId = 11,
                RoundNumber = 1, RoundType = "Screen", Completed = false,
                ScheduledLocal = Today.ToDateTime(new TimeOnly(14, 0))
            }
        };

        var forA = DigestReminderService.SelectUpcomingInterviews(rounds, "user-a", Today);
        Assert.Single(forA);
        Assert.Equal(1, forA[0].Id);

        var forB = DigestReminderService.SelectUpcomingInterviews(rounds, "user-b", Today);
        Assert.Single(forB);
        Assert.Equal(3, forB[0].Id);
        Assert.DoesNotContain(forB, r => r.UserId == "user-a");
    }

    [Fact]
    public async Task DigestReminderService_InAppVisibility_PerUserIsolationAgainstSqlite()
    {
        var tempDir = Path.Combine(Path.GetTempPath(), $"jhq-digest-{Guid.NewGuid():N}");
        Directory.CreateDirectory(tempDir);
        var dbPath = Path.Combine(tempDir, "test.db");

        try
        {
            var opts = new DbContextOptionsBuilder<ApplicationDbContext>()
                .UseSqlite($"Data Source={dbPath}")
                .Options;

            await using var db = new ApplicationDbContext(opts);
            await db.Database.EnsureCreatedAsync();

            db.JobApplications.AddRange(
                new JobApplication
                {
                    UserId = "user-a", Company = "OnlyA", RoleTitle = "Eng",
                    Status = ApplicationStatus.Applied, NextAction = "Follow up",
                    NextActionDue = Today, DateSaved = Today
                },
                new JobApplication
                {
                    UserId = "user-b", Company = "OnlyB", RoleTitle = "PM",
                    Status = ApplicationStatus.Applied, NextAction = "Follow up",
                    NextActionDue = Today, DateSaved = Today
                });
            await db.SaveChangesAsync();

            var mineA = await db.JobApplications.Where(a => a.UserId == "user-a").ToListAsync();
            var digestA = DigestReminderService.SelectFollowUps(mineA, "user-a", Today);
            Assert.Single(digestA);
            Assert.Equal("OnlyA", digestA[0].Company);
            Assert.DoesNotContain(digestA, a => a.Company == "OnlyB");

            var mineB = await db.JobApplications.Where(a => a.UserId == "user-b").ToListAsync();
            var digestB = DigestReminderService.SelectFollowUps(mineB, "user-b", Today);
            Assert.Single(digestB);
            Assert.Equal("OnlyB", digestB[0].Company);
            Assert.DoesNotContain(digestB, a => a.Company == "OnlyA");
        }
        finally
        {
            if (Directory.Exists(tempDir))
            {
                Directory.Delete(tempDir, recursive: true);
            }
        }
    }
}
