using System.Diagnostics;
using System.Security.Claims;
using JobHuntHQ.Data;
using JobHuntHQ.Models;
using JobHuntHQ.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace JobHuntHQ.Controllers;

public class HomeController : Controller
{
    private readonly ILogger<HomeController> _logger;
    private readonly ApplicationDbContext _context;

    public HomeController(ILogger<HomeController> logger, ApplicationDbContext context)
    {
        _logger = logger;
        _context = context;
    }

    public IActionResult Index()
    {
        if (User.Identity?.IsAuthenticated == true)
            return RedirectToAction(nameof(Dashboard));

        return View();
    }

    [Authorize]
    [HttpGet("/dashboard")]
    public async Task<IActionResult> Dashboard()
    {
        var userId = User.FindFirstValue(ClaimTypes.NameIdentifier)!;
        var mine = _context.JobApplications.Where(a => a.UserId == userId);

        var counts = await mine
            .GroupBy(a => a.Status)
            .Select(g => new { Status = g.Key, Count = g.Count() })
            .ToListAsync();

        var statusCounts = Enum.GetValues<ApplicationStatus>()
            .ToDictionary(s => s, s => counts.FirstOrDefault(c => c.Status == s)?.Count ?? 0);

        var today = DateOnly.FromDateTime(DateTime.Today);
        // Free-tier digest window: overdue + next 48 hours (JOBHUNT-4 / PRODUCT.md).
        var digestHorizon = DigestReminderService.Horizon(today);

        var dueSoonCandidates = await mine
            .Where(a => a.NextActionDue != null
                        && a.NextActionDue <= digestHorizon
                        && a.Status != ApplicationStatus.Rejected
                        && a.Status != ApplicationStatus.Ghosted
                        && a.Status != ApplicationStatus.Withdrawn)
            .OrderBy(a => a.NextActionDue)
            .ThenBy(a => a.Id)
            .ToListAsync();
        var dueSoon = DigestReminderService.SelectFollowUps(dueSoonCandidates, userId, today).ToList();

        var recent = await mine
            .Include(a => a.ResumeVersion)
            .OrderByDescending(a => a.UpdatedUtc)
            .Take(5)
            .ToListAsync();

        var upcomingInterviewCandidates = await _context.InterviewRounds
            .Include(r => r.JobApplication)
            .Where(r => r.UserId == userId && !r.Completed)
            .OrderBy(r => r.ScheduledLocal == null)
            .ThenBy(r => r.ScheduledLocal)
            .ThenBy(r => r.RoundNumber)
            .ToListAsync();
        // Spotlight keeps all incomplete rounds; digest panel uses the 48-hour window only.
        var upcomingInterviews = upcomingInterviewCandidates;
        var digestInterviews = DigestReminderService
            .SelectUpcomingInterviews(upcomingInterviewCandidates, userId, today)
            .ToList();

        var activeInterviewApps = await mine
            .Include(a => a.InterviewRounds)
            .Where(a => a.Status == ApplicationStatus.Screening || a.Status == ApplicationStatus.Interview)
            .OrderByDescending(a => a.UpdatedUtc)
            .ToListAsync();

        var quietCutoff = today.AddDays(-7);
        var quietQuery = mine
            .Where(a => a.Status == ApplicationStatus.Applied
                        && a.DateApplied != null
                        && a.DateApplied <= quietCutoff
                        && a.NextActionDue == null);
        var quietTotal = await quietQuery.CountAsync();
        var quietApps = await quietQuery
            .OrderBy(a => a.DateApplied)
            .ThenBy(a => a.Id)
            .Take(8)
            .ToListAsync();

        var hasProfile = await _context.SearchProfiles
            .AnyAsync(p => p.UserId == userId);
        var resumes = await _context.ResumeVersions
            .Where(r => r.UserId == userId)
            .Select(r => new { r.Id, HasFile = r.BlobName != null })
            .ToListAsync();

        var activeCount = statusCounts
            .Where(kv => !kv.Key.IsClosed())
            .Sum(kv => kv.Value);
        var appliedCount = statusCounts
            .Where(kv => kv.Key != ApplicationStatus.Saved && kv.Key != ApplicationStatus.Withdrawn)
            .Sum(kv => kv.Value);
        var respondedCount =
            statusCounts[ApplicationStatus.Screening]
            + statusCounts[ApplicationStatus.Interview]
            + statusCounts[ApplicationStatus.Offer]
            + statusCounts[ApplicationStatus.Rejected];

        var allForAnalytics = await mine
            .Select(a => new JobApplication
            {
                Id = a.Id,
                Company = a.Company,
                RoleTitle = a.RoleTitle,
                Status = a.Status,
                DateSaved = a.DateSaved,
                DateApplied = a.DateApplied,
                FitVerdict = a.FitVerdict,
                UpdatedUtc = a.UpdatedUtc
            })
            .ToListAsync();
        var analytics = PipelineAnalyticsService.Compute(allForAnalytics, today);
        var topActions = ActionPlanService.BuildTopActions(allForAnalytics, digestInterviews, dueSoon, quietApps, today);

        var model = new DashboardViewModel
        {
            StatusCounts = statusCounts,
            TotalApplications = statusCounts.Values.Sum(),
            ActiveApplicationsCount = activeCount,
            AppliedCount = appliedCount,
            RespondedCount = respondedCount,
            HasSearchProfile = hasProfile,
            HasResumeVersion = resumes.Count > 0,
            HasUploadedResumePdf = resumes.Any(r => r.HasFile),
            DueSoon = dueSoon,
            DigestInterviews = digestInterviews,
            UpcomingInterviews = upcomingInterviews,
            ActiveInterviewApplications = activeInterviewApps,
            Today = today,
            DigestLookAheadDays = DigestReminderService.LookAheadDays,
            RecentlyUpdated = recent,
            QuietApplications = quietApps,
            QuietApplicationsTotalCount = quietTotal,
            Analytics = analytics,
            TopActions = topActions
        };
        return View("Dashboard", model);
    }

    public IActionResult About()
    {
        return View();
    }

    public IActionResult Privacy()
    {
        return View();
    }

    public IActionResult Terms()
    {
        return View();
    }

    [HttpGet("/demo")]
    public IActionResult Demo()
    {
        var today = DateOnly.FromDateTime(DateTime.UtcNow);
        var now = DateTime.UtcNow;

        var profile = new SearchProfile
        {
            TargetRoles = "Senior Backend Engineer, Staff .NET Engineer, Cloud Architect",
            RemotePreference = "Fully remote (US)",
            PayFloor = 165000,
            MustHaves = "C#, .NET, Azure, Distributed Systems, PostgreSQL, REST APIs",
            DealBreakers = "Unpaid overtime, 5 days onsite"
        };

        var northstar = new JobApplication
        {
            Id = 101,
            Company = "Northstar Cloud",
            RoleTitle = "Senior Backend Engineer",
            Location = "Remote (US)",
            Status = ApplicationStatus.Interview,
            FitVerdict = FitCheckService.VerdictStrongFit,
            PayMin = 180000,
            PayMax = 210000,
            DateApplied = today.AddDays(-6),
            NextAction = "Rehearse architecture panel & gap bridges",
            NextActionDue = today.AddDays(1),
            ElevatorPitch = "10+ years building resilient .NET & Azure distributed platforms, cutting deploy downtime to zero across 120+ releases/year. Excited by Northstar's multi-region observability ingestion pipeline.",
            CompanyResearch = "Series C observability leader ($120M ARR). Expanding multi-region Azure ingestion and OpenTelemetry pipelines.",
            GapBridgesNotes = "Bridge Kafka depth via production Azure Service Bus + Event Hubs (50k msg/sec) partitioning & dead-letter replay.",
            UpdatedUtc = now
        };
        var northstarRound = new InterviewRound
        {
            Id = 201,
            JobApplicationId = northstar.Id,
            JobApplication = northstar,
            RoundNumber = 2,
            RoundType = "Architecture & Panel Round",
            ScheduledLocal = DateTime.Today.AddDays(1).AddHours(11),
            TimeZoneLabel = "ET",
            DurationMinutes = 60,
            Interviewers = "Jordan Taylor (Staff Eng), Priya Nair (EM)",
            QuestionsToAsk = "1. How do platform teams balance p99 latency SLOs with multi-region failover?\n2. What does success look like in the first 90 days?"
        };
        northstar.InterviewRounds.Add(northstarRound);

        var meridian = new JobApplication
        {
            Id = 102,
            Company = "Meridian Robotics",
            RoleTitle = "Staff Platform Engineer",
            Location = "Remote (US)",
            Status = ApplicationStatus.Offer,
            FitVerdict = FitCheckService.VerdictStrongFit,
            PayMin = 190000,
            PayMax = 220000,
            DateApplied = today.AddDays(-14),
            NextAction = "Compare total comp & equity vesting",
            NextActionDue = today,
            UpdatedUtc = now.AddHours(-2)
        };
        var cobalt = new JobApplication
        {
            Id = 103,
            Company = "Cobalt Health",
            RoleTitle = "Principal Solutions Architect",
            Location = "Hybrid — Austin, TX",
            Status = ApplicationStatus.Applied,
            FitVerdict = FitCheckService.VerdictPossible,
            PayMin = 185000,
            PayMax = 205000,
            DateApplied = today.AddDays(-10),
            UpdatedUtc = now.AddDays(-2)
        };
        var redwood = new JobApplication
        {
            Id = 104,
            Company = "Redwood Analytics",
            RoleTitle = "Lead .NET Engineer",
            Location = "Remote (US)",
            Status = ApplicationStatus.Saved,
            FitVerdict = FitCheckService.VerdictStrongFit,
            PayMin = 175000,
            PayMax = 198000,
            DateSaved = today.AddDays(-1),
            UpdatedUtc = now.AddHours(-6)
        };

        var apps = new List<JobApplication> { northstar, meridian, cobalt, redwood };
        var analytics = PipelineAnalyticsService.Compute(apps, today);
        var topActions = ActionPlanService.BuildTopActions(
            apps,
            new[] { northstarRound },
            new[] { meridian },
            new[] { cobalt },
            today);

        var match = new ResumeMatchReport(
            HasPostingText: true,
            HasResumeText: true,
            MatchedSkills: new[] { "C#", ".NET", "Azure", "PostgreSQL", "OpenTelemetry", "REST APIs" },
            MissingSkills: new[] { "Kafka", "Kubernetes Operators" },
            MatchPercent: 75);

        var stories = new List<StoryBankItem>
        {
            new()
            {
                Id = 301,
                Title = "Zero-downtime Azure SQL migration",
                Tags = "C#, Azure, SQL, Reliability",
                Situation = "Legacy billing monolith required 45-minute maintenance windows every release.",
                Task = "Eliminate deploy downtime without disrupting 200k active users.",
                Action = "Designed expand-contract schema migrations, dual-write verification, and blue-green slot swaps.",
                Result = "Cut deploy downtime to 0 minutes across 120+ annual releases and reduced p99 latency by 42%."
            },
            new()
            {
                Id = 302,
                Title = "High-throughput telemetry ingestion pipeline",
                Tags = "Distributed Systems, Event Hubs, OpenTelemetry",
                Situation = "Telemetry spikes caused message backlogs and blind spots during peak traffic.",
                Task = "Scale ingestion to 50k messages/sec with predictable cost.",
                Action = "Built partitioned Azure Event Hubs consumers with backpressure batching and structured OpenTelemetry traces.",
                Result = "Sustained 55k msg/sec at 38% lower cloud spend with sub-second dashboard freshness."
            }
        };

        var prepGuide = InterviewPrepGuideService.BuildGuide(northstar, profile, match, stories, northstarRound);
        var drafts = EmailDraftService.BuildDrafts(northstar, northstarRound);

        return View(new DemoSandboxViewModel
        {
            Applications = apps,
            Profile = profile,
            Analytics = analytics,
            TopActions = topActions,
            FocusApplication = northstar,
            PrepGuide = prepGuide,
            FocusMatch = match,
            EmailDrafts = drafts
        });
    }

    [HttpGet("/api/docs")]
    public IActionResult ApiDocs()
    {
        return View();
    }

    [ResponseCache(Duration = 0, Location = ResponseCacheLocation.None, NoStore = true)]
    public IActionResult Error()
    {
        return View(new ErrorViewModel { RequestId = Activity.Current?.Id ?? HttpContext.TraceIdentifier });
    }

    [ResponseCache(Duration = 0, Location = ResponseCacheLocation.None, NoStore = true)]
    public new IActionResult StatusCode(int code = 404)
    {
        Response.StatusCode = code is >= 400 and < 600 ? code : 404;
        ViewData["StatusCode"] = Response.StatusCode;
        ViewData["CorrelationId"] = HttpContext.TraceIdentifier;
        return View("StatusCode");
    }
}
