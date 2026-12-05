using JobHuntHQ.Services;
using Xunit;

namespace JobHuntHQ.Tests.Unit;

public class TranscriptReviewServiceTests
{
    [Fact]
    public void Analyze_EmptyTranscript_ReturnsSafeEmptyReport()
    {
        var report = TranscriptReviewService.Analyze("   ");

        Assert.Equal(0, report.TotalWords);
        Assert.Null(report.CandidateTalkRatioPercent);
        Assert.Null(report.EstimatedWordsPerMinute);
        Assert.Empty(report.DetectedStarSignals);
        Assert.NotEmpty(report.Takeaways);
    }

    [Fact]
    public void Analyze_SpeakerLabeledTranscript_ComputesTalkRatio_Wpm_Fillers_AndStarCoverage()
    {
        var transcript = """
            Interviewer: Tell me about a high-stakes migration you led.
            Me: When I joined the platform team, our legacy billing service had frequent outage windows.
            My goal was to cut deploy downtime to zero while keeping latency low.
            I designed and I built an expand-contract migration pipeline on Azure SQL, um, and like I led the rollout.
            It resulted in zero downtime and reduced p99 latency by 45% across 200k users while saving $120k per year.
            Interviewer: That is great, thank you.
            """;

        var report = TranscriptReviewService.Analyze(transcript, durationMinutes: 1);

        Assert.True(report.TotalWords > report.InterviewerWords);
        Assert.True(report.CandidateWords > 50);
        Assert.NotNull(report.CandidateTalkRatioPercent);
        Assert.InRange(report.CandidateTalkRatioPercent!.Value, 60, 95);
        Assert.NotNull(report.EstimatedWordsPerMinute);
        Assert.True(report.TotalFillers >= 2);
        Assert.True(report.FillerCounts.ContainsKey("um"));
        Assert.True(report.FillerCounts.ContainsKey("like"));
        Assert.True(report.QuantifiedMetricsCount >= 2);
        Assert.Contains("Situation", report.DetectedStarSignals);
        Assert.Contains("Task", report.DetectedStarSignals);
        Assert.Contains("Action", report.DetectedStarSignals);
        Assert.Contains("Result", report.DetectedStarSignals);
        Assert.Contains(report.Takeaways, t => t.Contains("Strong STAR coverage"));
    }

    [Fact]
    public void Analyze_PlainTranscriptWithoutSpeakers_StillScoresFillersAndFlagsMissingMetrics()
    {
        var transcript = "Um basically I think we kind of worked on some code and uh you know it went fine.";
        var report = TranscriptReviewService.Analyze(transcript);

        Assert.Null(report.CandidateTalkRatioPercent);
        Assert.True(report.TotalFillers >= 4);
        Assert.True(report.FillersPer100Words >= 3.0);
        Assert.Equal(0, report.QuantifiedMetricsCount);
        Assert.Contains(report.Takeaways, t => t.Contains("No quantified metrics"));
        Assert.Contains(report.Takeaways, t => t.Contains("Filler density"));
    }
}
