using JobHuntHQ.Models;
using JobHuntHQ.Services;
using Xunit;

namespace JobHuntHQ.Tests.Unit;

public class EmailAndCalendarTests
{
    [Fact]
    public void EmailParser_MicrosoftTeamsInterviewInvite_ExtractsDateDurationLinkAndMeetingId()
    {
        var raw = """
            From: Jordan Lee <jordan.lee@northstar.example>
            Subject: Your interview with Northstar Cloud – Senior Software Engineer

            Hi Alex,
            We're pleased to confirm your Interview for the Senior Software Engineer role at Northstar Cloud.
            Date & time: Fri, Nov 27, 2026 at 9:00 AM EST
            Duration: approximately 30m
            You'll be meeting: Jordan Lee, Talent Acquisition Associate
            https://teams.microsoft.com/l/meetup-join/19%3ameeting_demo
            Meeting ID: 346982009037004
            Passcode: Ub3dg6sr
            """;

        var parsed = EmailParserService.Parse(raw);
        Assert.Equal(ApplicationStatus.Interview, parsed.DetectedStatus);
        Assert.Equal("Northstar Cloud", parsed.Company);
        Assert.Equal("Senior Software Engineer", parsed.RoleTitle);
        Assert.Equal(new DateTime(2026, 11, 27, 9, 0, 0), parsed.InterviewScheduledLocal);
        Assert.Equal(30, parsed.InterviewDurationMinutes);
        Assert.Equal("EST", parsed.TimeZoneLabel);
        Assert.Contains("teams.microsoft.com", parsed.MeetingUrl);
        Assert.Contains("346982009037004", parsed.ConfirmationReference);
        Assert.Contains("Jordan Lee", parsed.Interviewer);
    }

    [Fact]
    public void EmailParser_WorkableConfirmation_HarvestsStandingAnswers()
    {
        var raw = """
            From: Workable <noreply@candidates.workablemail.com>
            Subject: Thanks for applying to Valsoft Corporation

            Your application for the Senior Full Stack .NET Developer job was submitted successfully.
            Salary expectations: 125000
            ["Yes"] Are you legally authorized to work in the US and/or Canada?
            How many years of professional software development experience do you have working with C# and .NET?
            5-7 years
            """;

        var parsed = EmailParserService.Parse(raw);
        Assert.Equal(ApplicationStatus.Applied, parsed.DetectedStatus);
        Assert.Equal("Valsoft Corporation", parsed.Company);
        Assert.Equal("Senior Full Stack .NET Developer", parsed.RoleTitle);
        Assert.Contains(parsed.HarvestedStandingAnswers, a => a.Contains("125000"));
        Assert.Contains(parsed.HarvestedStandingAnswers, a => a.Contains("Yes"));
        Assert.Contains(parsed.HarvestedStandingAnswers, a => a.Contains("5-7 years"));
    }

    [Fact]
    public void EmailParser_WorkdayRejection_DetectsRejectedStatus()
    {
        var raw = """
            From: bonterra@myworkday.com
            Subject: Bonterra: Update on your EA - Senior Software Engineer application status

            Thank you for your application for the EA - Senior Software Engineer position at Bonterra.
            After careful consideration, we have decided to move forward with candidates whose qualifications are better suited.
            """;

        var parsed = EmailParserService.Parse(raw);
        Assert.Equal(ApplicationStatus.Rejected, parsed.DetectedStatus);
        Assert.Equal("Bonterra", parsed.Company);
    }

    [Fact]
    public void Calendar_GoogleUrlAndFeed_MapTimezonesAndExcludeClosedFollowUps()
    {
        var openApp = new JobApplication
        {
            Id = 10,
            Company = "Northstar Cloud",
            RoleTitle = "Senior .NET Engineer",
            Status = ApplicationStatus.Interview,
            NextAction = "Prepare questions",
            NextActionDue = new DateOnly(2026, 12, 2),
            InterviewRounds = new List<InterviewRound>
            {
                new()
                {
                    Id = 1,
                    RoundNumber = 1,
                    RoundType = "Recruiter Screen",
                    ScheduledLocal = new DateTime(2026, 12, 1, 9, 0, 0),
                    TimeZoneLabel = "EST",
                    DurationMinutes = 30,
                    MeetingUrl = "https://teams.microsoft.com/l/meetup-join/demo"
                }
            }
        };
        var rejectedApp = new JobApplication
        {
            Id = 11,
            Company = "ClosedCorp",
            RoleTitle = "Engineer",
            Status = ApplicationStatus.Rejected,
            NextAction = "Should not appear",
            NextActionDue = new DateOnly(2026, 12, 3)
        };

        var gcalUrl = InterviewPacketService.BuildGoogleCalendarUrl(openApp, openApp.InterviewRounds.First(), "https://app.example/Applications/Interview/10?live=true");
        Assert.NotNull(gcalUrl);
        Assert.Contains("ctz=America%2FNew_York", gcalUrl);
        Assert.Contains("20261201T090000/20261201T093000", gcalUrl);

        var feed = InterviewPacketService.BuildCalendarFeed(new[] { openApp, rejectedApp }, "https://app.example");
        Assert.Contains("BEGIN:VCALENDAR", feed);
        Assert.Contains("TZID=America/New_York", feed);
        Assert.Contains("BEGIN:VALARM", feed);
        Assert.Contains("Follow-up: Northstar Cloud", feed);
        Assert.DoesNotContain("ClosedCorp", feed);
    }

    [Fact]
    public void InterviewPrepGuide_BuildsFourBeatsGuardrailsAndTimedFlashcards()
    {
        var app = new JobApplication
        {
            Company = "Northstar Cloud",
            RoleTitle = "Senior .NET Engineer",
            NoLiveAiPolicy = true
        };
        var profile = new SearchProfile { PayFloor = 125000 };
        var match = new ResumeMatchReport(true, true, new[] { "C#", "Azure" }, new[] { "Kubernetes" }, 67);
        var stories = new List<StoryBankItem>
        {
            new() { Title = "Zero-Downtime API Cutover", Tags = "C#, Azure", Situation = "Peak load", Task = "Cutover", Action = "Blue/green", Result = "Zero downtime" }
        };

        var guide = InterviewPrepGuideService.BuildGuide(app, profile, match, stories, null);
        Assert.Equal(4, guide.PitchBeats.Count);
        Assert.Contains("$125,000", guide.CompensationScript);
        Assert.Contains("Kubernetes", guide.StarterGapBridgesTemplate);
        Assert.Contains(guide.Flashcards, c => c.Category == "60-Second Spoken Pitch" && c.TargetSeconds == 60);
        Assert.Contains(guide.Flashcards, c => c.Category == "Honest Gap Bridge" && c.Prompt.Contains("Kubernetes"));
        Assert.Contains(guide.Flashcards, c => c.Category == "STAR Story (90s)" && c.TargetSeconds == 90);
    }
}
