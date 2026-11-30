using JobHuntHQ.Models;
using JobHuntHQ.Services;
using Xunit;

namespace JobHuntHQ.Tests.Unit;

public class FitCheckAndPrepTests
{
    private readonly FitCheckService _fit = new();

    [Fact]
    public void FitCheck_NoProfile_ReturnsNotChecked()
    {
        var app = new JobApplication { Company = "Northstar", RoleTitle = "Engineer" };
        var res = _fit.Evaluate(app, null);
        Assert.Equal(FitCheckService.VerdictNotChecked, res.Verdict);
        Assert.False(res.Blocked);
    }

    [Fact]
    public void FitCheck_SkipCompany_ReturnsBlocked()
    {
        var profile = new SearchProfile { SkipCompanies = "Acme, BadCorp" };
        var app = new JobApplication { Company = "Acme Corp", RoleTitle = "Senior .NET Engineer", PostingText = "C# Azure" };
        var res = _fit.Evaluate(app, profile);
        Assert.Equal(FitCheckService.VerdictBlocked, res.Verdict);
        Assert.True(res.Blocked);
    }

    [Fact]
    public void FitCheck_DealBreakerInPosting_ReturnsBlocked()
    {
        var profile = new SearchProfile { DealBreakers = "security clearance, on-site only" };
        var app = new JobApplication
        {
            Company = "Northstar",
            RoleTitle = "Senior .NET Engineer",
            PostingText = "Active security clearance required for this role."
        };
        var res = _fit.Evaluate(app, profile);
        Assert.Equal(FitCheckService.VerdictBlocked, res.Verdict);
        Assert.True(res.Blocked);
    }

    [Fact]
    public void FitCheck_StrongMatchAndAbovePayFloor_ReturnsStrongFit()
    {
        var profile = new SearchProfile
        {
            TargetRoles = "Senior .NET Engineer",
            MustHaves = "C#, Azure, SQL Server",
            PayFloor = 120000
        };
        var app = new JobApplication
        {
            Company = "Northstar Cloud",
            RoleTitle = "Senior .NET Engineer",
            PayMin = 135000,
            PayMax = 160000,
            PostingText = "Build C#, Azure, and SQL Server services."
        };
        var res = _fit.Evaluate(app, profile);
        Assert.Equal(FitCheckService.VerdictStrongFit, res.Verdict);
        Assert.False(res.Blocked);
        Assert.True(res.Score >= 3);
    }

    [Fact]
    public void PrepAnalysis_MatchesSkillsAndAvoidsGoFalsePositive()
    {
        var app = new JobApplication
        {
            Company = "Northstar",
            RoleTitle = "Senior .NET Engineer",
            PostingText = "We are going to build C#, ASP.NET Core, SQL Server, Azure, and Docker services."
        };
        var resumeText = "Alex Rivera. Built C#, ASP.NET Core, SQL Server, and Azure SaaS systems.";
        var report = PrepAnalysisService.AnalyzeResumeMatch(app, null, resumeText);

        Assert.True(report.HasResumeText);
        Assert.Contains("C#", report.MatchedSkills);
        Assert.Contains("Azure", report.MatchedSkills);
        Assert.Contains("Docker", report.MissingSkills);
        Assert.DoesNotContain("Go", report.MatchedSkills);
        Assert.DoesNotContain("Go", report.MissingSkills);
        Assert.InRange(report.MatchPercent!.Value, 60, 95);
    }

    [Fact]
    public void PrepAnalysis_ExtractProfileFromLinkedIn_ExtractsHeadlineSkillsAndLocation()
    {
        var draft = PrepAnalysisService.ExtractProfileFromLinkedInText(
            "Senior .NET Software Engineer | C# & Azure at Harborline | LinkedIn",
            "Columbus, Ohio",
            "Remote US engineer experienced in C#, ASP.NET Core, SQL Server, React, TypeScript, and GitHub Actions.",
            "https://www.linkedin.com/in/alex-rivera-dev/");

        Assert.Contains("Senior .NET Software Engineer", draft.TargetRoles);
        Assert.Contains("C#", draft.Skills);
        Assert.Contains("Azure", draft.Skills);
        Assert.Equal("Remote (US)", draft.RemotePreference);
        Assert.Contains(draft.StandingAnswerLines, l => l.Contains("Columbus, Ohio"));
        Assert.Contains(draft.StandingAnswerLines, l => l.Contains("linkedin.com/in/alex-rivera-dev"));
    }

    [Fact]
    public void PrepAnalysis_InferProfileFromApplications_LearnsRolesSkillsAndPayFloor()
    {
        var apps = new List<JobApplication>
        {
            new() { Company = "A", RoleTitle = "Senior .NET Engineer", Location = "Remote (US)", PayMin = 130000, PostingText = "C# Azure SQL Server" },
            new() { Company = "B", RoleTitle = "Senior .NET Engineer", Location = "Remote", PayMin = 120000, PostingText = "C# ASP.NET Core React" },
            new() { Company = "C", RoleTitle = "Withdrawn Role", Status = ApplicationStatus.Withdrawn, PayMin = 50000 }
        };

        var draft = PrepAnalysisService.InferProfileFromApplications(apps);
        Assert.Equal("Senior .NET Engineer", draft.TargetRoles.First());
        Assert.Contains("C#", draft.Skills);
        Assert.Equal("Remote (US)", draft.RemotePreference);
        Assert.Equal(120000, draft.PayFloor);
    }

    [Fact]
    public void CsvParser_HandlesQuotedCommasAndNewlines()
    {
        var csv = "Company,Title,Notes\r\n\"Acme, Inc.\",\"Senior Engineer\",\"Line 1\nLine 2\"";
        var rows = CsvParser.Parse(csv);
        Assert.Equal(2, rows.Count);
        Assert.Equal("Acme, Inc.", rows[1].Fields[0]);
        Assert.Equal("Line 1\nLine 2", rows[1].Fields[2]);
    }

    [Fact]
    public void ApiToken_GenerateAndScopeCheck_AreDeterministicAndCaseInsensitive()
    {
        var (raw, prefix, hash) = ApiToken.Generate();
        Assert.StartsWith(ApiToken.Prefix, raw);
        Assert.Equal(raw[..12], prefix);
        Assert.Equal(64, hash.Length);
        Assert.Equal(hash, ApiToken.ComputeSha256Hex(raw));

        var token = new ApiToken { Scopes = "profile:read, applications:write" };
        Assert.True(token.HasScope("PROFILE:READ"));
        Assert.True(token.HasScope("applications:write"));
        Assert.False(token.HasScope(ApiToken.CalendarScope));
    }

    [Fact]
    public void PipelineAnalytics_ComputesFunnelWeeklyVelocityAndInsights()
    {
        var today = new DateOnly(2026, 11, 30);
        var apps = new List<JobApplication>
        {
            new() { Status = ApplicationStatus.Saved, DateSaved = today },
            new() { Status = ApplicationStatus.Applied, DateSaved = today.AddDays(-20), DateApplied = today.AddDays(-20), FitVerdict = FitCheckService.VerdictStrongFit },
            new() { Status = ApplicationStatus.Interview, DateSaved = today.AddDays(-5), DateApplied = today.AddDays(-5), FitVerdict = FitCheckService.VerdictStrongFit },
            new() { Status = ApplicationStatus.Offer, DateSaved = today.AddDays(-2), DateApplied = today.AddDays(-2), FitVerdict = FitCheckService.VerdictPossible },
            new() { Status = ApplicationStatus.Rejected, DateSaved = today.AddDays(-10), DateApplied = today.AddDays(-10) }
        };

        var snap = PipelineAnalyticsService.Compute(apps, today);
        Assert.Equal(5, snap.TotalTracked);
        Assert.Equal(4, snap.SubmittedCount);
        Assert.Equal(3, snap.RespondedCount);
        Assert.Equal(2, snap.InterviewOrOfferCount);
        Assert.Equal(1, snap.OfferCount);
        Assert.Equal(1, snap.QuietOver14DaysCount);
        Assert.Equal(6, snap.WeeklyVelocity.Count);
        Assert.Equal(4, snap.Funnel.Count);
        Assert.Contains(snap.Insights, i => i.Contains("50%"));
    }
}
