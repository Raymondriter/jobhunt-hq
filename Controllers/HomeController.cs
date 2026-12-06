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
