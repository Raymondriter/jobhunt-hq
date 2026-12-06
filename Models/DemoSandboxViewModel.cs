using JobHuntHQ.Services;

namespace JobHuntHQ.Models;

/// <summary>
/// Read-only, zero-database ViewModel for the public interactive guest sandbox at /demo.
/// Uses fictional data passed through the real deterministic JobMise engines so visitors
/// can test-drive Pipeline, Study Studio, Offer Comparator, and BYO-AI packets before signing up.
/// </summary>
public sealed class DemoSandboxViewModel
{
    public IReadOnlyList<JobApplication> Applications { get; init; } = Array.Empty<JobApplication>();
    public SearchProfile Profile { get; init; } = new();
    public PipelineAnalyticsSnapshot Analytics { get; init; } = new();
    public IReadOnlyList<DailyActionItem> TopActions { get; init; } = Array.Empty<DailyActionItem>();
    public JobApplication FocusApplication { get; init; } = new();
    public InterviewPrepGuide PrepGuide { get; init; } = new();
    public ResumeMatchReport FocusMatch { get; init; } = new(true, true, Array.Empty<string>(), Array.Empty<string>(), 0);
    public IReadOnlyList<EmailDraftTemplate> EmailDrafts { get; init; } = Array.Empty<EmailDraftTemplate>();
}
