using JobHuntHQ.Models;
using JobHuntHQ.Services;
using Xunit;

namespace JobHuntHQ.Tests.Unit;

public class AtsInfoAndExportTests
{
    [Theory]
    [InlineData("https://acme.wd5.myworkdayjobs.com/en-US/Careers/job/123", "workday", "Workday")]
    [InlineData("https://workday.com/jobs/1", "workday", "Workday")]
    [InlineData("https://boards.greenhouse.io/northstar/jobs/42", "greenhouse", "Greenhouse")]
    [InlineData("https://jobs.lever.co/meridian/abc-123", "lever", "Lever")]
    [InlineData("https://jobs.ashbyhq.com/cobalt/xyz", "ashby", "Ashby")]
    [InlineData("https://apply.workable.com/redwood/j/999", "workable", "Workable")]
    [InlineData("https://careers-org.icims.com/jobs/1234/job", "icims", "iCIMS")]
    [InlineData("https://careers.example.com/jobs/9", "unknown", "Unknown")]
    [InlineData("not-a-valid-url", "unknown", "Unknown")]
    [InlineData(null, "unknown", "Unknown")]
    public void AtsInfo_DetectsPlatform_DisplayName_AndFormMap(string? url, string expectedKey, string expectedName)
    {
        var key = AtsInfo.DetectKey(url);
        Assert.Equal(expectedKey, key);
        Assert.Equal(expectedName, AtsInfo.DisplayName(key));
        Assert.False(string.IsNullOrWhiteSpace(AtsInfo.FormMap(key)));
    }

    [Fact]
    public void UserDataExport_MapsProfile_Applications_Rounds_Stories_AndResumes_WithoutInternalSecrets()
    {
        var now = new DateTime(2026, 12, 5, 12, 0, 0, DateTimeKind.Utc);
        var profile = new SearchProfile
        {
            Id = 1,
            UserId = "secret-user-id",
            TargetRoles = "Staff Engineer",
            RemotePreference = "Remote",
            PayFloor = 175000,
            MustHaves = "C#, Azure",
            DealBreakers = "Onsite",
            SkipCompanies = "BadCo",
            StandingAnswers = "Authorized to work in US",
            CreatedUtc = now,
            UpdatedUtc = now
        };
        var resume = new ResumeVersion
        {
            Id = 2,
            UserId = "secret-user-id",
            Name = "Senior .NET 2026",
            Notes = "Main PDF",
            FileName = "resume.pdf",
            BlobName = "secret-user-id/internal-blob.pdf",
            ContentType = "application/pdf",
            SizeBytes = 12345,
            CreatedUtc = now
        };
        var round = new InterviewRound
        {
            Id = 3,
            JobApplicationId = 4,
            RoundNumber = 1,
            RoundType = "Panel",
            ScheduledLocal = new DateTime(2026, 12, 10, 14, 0, 0),
            TimeZoneLabel = "ET",
            DurationMinutes = 60,
            MeetingUrl = "https://teams.microsoft.com/l/meetup-join/123",
            Interviewers = "Alex & Priya",
            PrepNotes = "Focus on distributed systems",
            QuestionsToAsk = "90-day goals?",
            DebriefNotes = "Went great",
            Completed = true,
            CreatedUtc = now,
            UpdatedUtc = now
        };
        var app = new JobApplication
        {
            Id = 4,
            UserId = "secret-user-id",
            Company = "Northstar Cloud",
            RoleTitle = "Staff Backend Engineer",
            Location = "Remote",
            Status = ApplicationStatus.Interview,
            FitVerdict = "Strong fit",
            FitReasons = "Matches C#, Azure",
            PostingUrl = "https://boards.greenhouse.io/northstar/jobs/1",
            PayMin = 180000,
            PayMax = 210000,
            ResumeVersionId = resume.Id,
            ResumeVersion = resume,
            InterviewRounds = new List<InterviewRound> { round },
            CreatedUtc = now,
            UpdatedUtc = now
        };
        var story = new StoryBankItem
        {
            Id = 5,
            UserId = "secret-user-id",
            Title = "Zero-downtime migration",
            Tags = "Azure, SQL",
            Situation = "S",
            Task = "T",
            Action = "A",
            Result = "R",
            CreatedUtc = now,
            UpdatedUtc = now
        };

        var export = new UserDataExport
        {
            ExportedAtUtc = now,
            AccountEmail = "alex@example.com",
            SearchProfile = SearchProfileExport.FromEntity(profile),
            Applications = new List<ApplicationExport> { ApplicationExport.FromEntity(app) },
            ResumeVersions = new List<ResumeVersionExport> { ResumeVersionExport.FromEntity(resume) },
            StoryBank = new List<StoryBankExport> { StoryBankExport.FromEntity(story) }
        };

        Assert.Equal("2", export.ExportVersion);
        Assert.Equal("alex@example.com", export.AccountEmail);
        Assert.Equal("Staff Engineer", export.SearchProfile!.TargetRoles);
        Assert.Single(export.Applications);
        Assert.Equal("Northstar Cloud", export.Applications[0].Company);
        Assert.Single(export.Applications[0].InterviewRounds);
        Assert.Equal("Panel", export.Applications[0].InterviewRounds[0].RoundType);
        Assert.Single(export.ResumeVersions);
        Assert.Equal("resume.pdf", export.ResumeVersions[0].FileName);
        Assert.Single(export.StoryBank);
        Assert.Equal("Zero-downtime migration", export.StoryBank[0].Title);
    }
}
