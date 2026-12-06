namespace JobHuntHQ.Models;

/// <summary>Model for the signed-in home page dashboard (the user's data only).</summary>
public class DashboardViewModel
{
    /// <summary>Application counts per status (every status is present, zero-filled).</summary>
    public IReadOnlyDictionary<ApplicationStatus, int> StatusCounts { get; set; }
        = new Dictionary<ApplicationStatus, int>();

    public int TotalApplications { get; set; }

    public int ActiveApplicationsCount { get; set; }

    public int AppliedCount { get; set; }

    public int RespondedCount { get; set; }

    public int? ResponseRatePercent =>
        AppliedCount > 0 ? (int)Math.Round(100.0 * RespondedCount / AppliedCount) : null;

    public bool HasSearchProfile { get; set; }

    public bool HasResumeVersion { get; set; }

    public bool HasUploadedResumePdf { get; set; }

    public bool SetupComplete => HasSearchProfile && HasResumeVersion && TotalApplications > 0;

    public DateOnly Today { get; set; }

    /// <summary>Open applications with an overdue next action or one due within the digest look-ahead (48 hours).</summary>
    public List<JobApplication> DueSoon { get; set; } = new();

    /// <summary>Incomplete interview rounds scheduled within the digest look-ahead (48 hours).</summary>
    public List<InterviewRound> DigestInterviews { get; set; } = new();

    /// <summary>Digest look-ahead in days (JOBHUNT-4: 48 hours → 2).</summary>
    public int DigestLookAheadDays { get; set; } = 2;

    /// <summary>Scheduled, incomplete interview rounds ordered chronologically (all upcoming, not only digest window).</summary>
    public List<InterviewRound> UpcomingInterviews { get; set; } = new();

    /// <summary>Applications currently in Screening or Interview stage.</summary>
    public List<JobApplication> ActiveInterviewApplications { get; set; } = new();

    /// <summary>The 5 most recently updated applications.</summary>
    public List<JobApplication> RecentlyUpdated { get; set; } = new();

    /// <summary>Applied rows 7+ days old with no scheduled follow-up yet (oldest first, top 8).</summary>
    public List<JobApplication> QuietApplications { get; set; } = new();

    public int QuietApplicationsTotalCount { get; set; }

    /// <summary>Deterministic conversion funnel, 6-week velocity, and factual insights.</summary>
    public Services.PipelineAnalyticsSnapshot Analytics { get; set; } = new();

    /// <summary>Top 3 highest-leverage deterministic next actions for today.</summary>
    public IReadOnlyList<Services.DailyActionItem> TopActions { get; set; } = Array.Empty<Services.DailyActionItem>();
}
