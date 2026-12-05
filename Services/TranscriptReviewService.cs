using System.Text.RegularExpressions;

namespace JobHuntHQ.Services;

public sealed record TranscriptReviewReport(
    int TotalWords,
    int CandidateWords,
    int InterviewerWords,
    int? CandidateTalkRatioPercent,
    int? EstimatedWordsPerMinute,
    int TotalFillers,
    double FillersPer100Words,
    IReadOnlyDictionary<string, int> FillerCounts,
    int QuantifiedMetricsCount,
    IReadOnlyList<string> DetectedStarSignals,
    IReadOnlyList<string> Takeaways);

/// <summary>
/// Pure deterministic, zero-cost ($0) post-interview transcript self-review analyzer
/// (M6 Interview Vault / JOBHUNT-11). Computes talk ratio (when speaker labels are present),
/// speaking pace (WPM), filler-word frequency, quantified metrics count, and STAR coverage
/// strictly locally with no external LLM calls.
/// </summary>
public static partial class TranscriptReviewService
{
    private static readonly string[] FillerPhrases =
    [
        "you know",
        "sort of",
        "kind of",
        "i mean",
        "basically",
        "actually",
        "literally",
        "um",
        "uh",
        "like"
    ];

    private static readonly string[] CandidatePrefixes =
    [
        "me:", "candidate:", "speaker 1:", "you:", "applicant:"
    ];

    private static readonly string[] InterviewerPrefixes =
    [
        "interviewer:", "recruiter:", "hiring manager:", "panel:", "speaker 2:", "them:"
    ];

    public static TranscriptReviewReport Analyze(string? transcript, int? durationMinutes = null)
    {
        if (string.IsNullOrWhiteSpace(transcript))
        {
            return new TranscriptReviewReport(
                TotalWords: 0,
                CandidateWords: 0,
                InterviewerWords: 0,
                CandidateTalkRatioPercent: null,
                EstimatedWordsPerMinute: null,
                TotalFillers: 0,
                FillersPer100Words: 0,
                FillerCounts: new Dictionary<string, int>(),
                QuantifiedMetricsCount: 0,
                DetectedStarSignals: Array.Empty<string>(),
                Takeaways: new[] { "Paste a transcript from your interview recording to see talk ratio, filler rate, and STAR coverage." });
        }

        var lines = transcript.Split('\n', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);
        var candidateLines = new List<string>();
        var interviewerLines = new List<string>();
        bool hasSpeakerLabels = false;
        string? currentSpeaker = null;

        foreach (var rawLine in lines)
        {
            var matchedCandidate = StripSpeakerPrefix(rawLine, CandidatePrefixes);
            if (matchedCandidate is not null)
            {
                hasSpeakerLabels = true;
                currentSpeaker = "candidate";
                candidateLines.Add(matchedCandidate);
                continue;
            }

            var matchedInterviewer = StripSpeakerPrefix(rawLine, InterviewerPrefixes);
            if (matchedInterviewer is not null)
            {
                hasSpeakerLabels = true;
                currentSpeaker = "interviewer";
                interviewerLines.Add(matchedInterviewer);
                continue;
            }

            if (currentSpeaker == "interviewer")
                interviewerLines.Add(rawLine);
            else
                candidateLines.Add(rawLine);
        }

        var candidateText = hasSpeakerLabels ? string.Join(' ', candidateLines) : transcript;
        var interviewerText = hasSpeakerLabels ? string.Join(' ', interviewerLines) : string.Empty;

        int candidateWords = CountWords(candidateText);
        int interviewerWords = CountWords(interviewerText);
        int totalWords = hasSpeakerLabels ? candidateWords + interviewerWords : candidateWords;

        int? talkRatio = hasSpeakerLabels && totalWords > 0
            ? (int)Math.Round(candidateWords * 100.0 / totalWords)
            : null;

        int? wpm = durationMinutes is > 0 && candidateWords > 0
            ? (int)Math.Round(candidateWords / (double)durationMinutes.Value)
            : null;

        var fillerCounts = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase);
        int totalFillers = 0;
        var lowerCandidate = candidateText.ToLowerInvariant();
        foreach (var phrase in FillerPhrases)
        {
            var matches = Regex.Matches(lowerCandidate, $@"\b{Regex.Escape(phrase)}\b");
            if (matches.Count > 0)
            {
                fillerCounts[phrase] = matches.Count;
                totalFillers += matches.Count;
            }
        }

        double fillersPer100 = candidateWords > 0
            ? Math.Round(totalFillers * 100.0 / candidateWords, 1)
            : 0;

        int quantifiedCount = QuantifiedMetricRegex().Matches(candidateText).Count;

        var starSignals = new List<string>();
        if (SituationRegex().IsMatch(lowerCandidate)) starSignals.Add("Situation");
        if (TaskRegex().IsMatch(lowerCandidate)) starSignals.Add("Task");
        if (ActionRegex().IsMatch(lowerCandidate)) starSignals.Add("Action");
        if (ResultRegex().IsMatch(lowerCandidate) || quantifiedCount > 0) starSignals.Add("Result");

        var takeaways = BuildTakeaways(talkRatio, wpm, fillersPer100, quantifiedCount, starSignals);

        return new TranscriptReviewReport(
            TotalWords: totalWords,
            CandidateWords: candidateWords,
            InterviewerWords: interviewerWords,
            CandidateTalkRatioPercent: talkRatio,
            EstimatedWordsPerMinute: wpm,
            TotalFillers: totalFillers,
            FillersPer100Words: fillersPer100,
            FillerCounts: fillerCounts,
            QuantifiedMetricsCount: quantifiedCount,
            DetectedStarSignals: starSignals,
            Takeaways: takeaways);
    }

    private static string? StripSpeakerPrefix(string line, string[] prefixes)
    {
        foreach (var prefix in prefixes)
        {
            if (line.StartsWith(prefix, StringComparison.OrdinalIgnoreCase))
            {
                return line[prefix.Length..].Trim();
            }
        }
        return null;
    }

    private static int CountWords(string text) =>
        string.IsNullOrWhiteSpace(text) ? 0 : WordRegex().Matches(text).Count;

    private static List<string> BuildTakeaways(
        int? talkRatio,
        int? wpm,
        double fillersPer100,
        int quantifiedCount,
        List<string> starSignals)
    {
        var tips = new List<string>();

        if (talkRatio.HasValue)
        {
            if (talkRatio.Value > 70)
                tips.Add($"High talk share ({talkRatio.Value}%): pause more often and check in with the interviewer.");
            else if (talkRatio.Value < 40)
                tips.Add($"Low talk share ({talkRatio.Value}%): expand on your personal technical ownership and outcomes.");
            else
                tips.Add($"Balanced conversation pace ({talkRatio.Value}% candidate talk share).");
        }

        if (wpm.HasValue)
        {
            if (wpm.Value > 170)
                tips.Add($"Fast speaking pace (~{wpm.Value} WPM): slow down on architecture tradeoffs and results.");
            else if (wpm.Value < 105)
                tips.Add($"Measured pace (~{wpm.Value} WPM): tighten setup context so answers land crisply.");
            else
                tips.Add($"Clear speaking pace (~{wpm.Value} WPM).");
        }

        if (fillersPer100 >= 3.0)
            tips.Add($"Filler density is {fillersPer100}/100 words — replace 'um'/'like' with a brief silent pause.");
        else
            tips.Add($"Low filler density ({fillersPer100}/100 words) — crisp delivery.");

        if (quantifiedCount == 0)
            tips.Add("No quantified metrics detected — anchor stories with concrete numbers (%, ms, $, scale).");
        else
            tips.Add($"Detected {quantifiedCount} quantified proof point(s) in your answers.");

        if (starSignals.Count < 4)
        {
            var missing = new[] { "Situation", "Task", "Action", "Result" }.Except(starSignals);
            tips.Add($"Strengthen STAR completeness — look for clearer {string.Join(", ", missing)} cues.");
        }
        else
        {
            tips.Add("Strong STAR coverage across Situation, Task, Action, and Result.");
        }

        return tips;
    }

    [GeneratedRegex(@"\b[\p{L}\p{N}']+\b")]
    private static partial Regex WordRegex();

    [GeneratedRegex(@"(\$\d[\d,\.]*[kmbKMB]?|\b\d+(?:\.\d+)?\s*(?:%|percent|ms|seconds|minutes|hours|days|x|k|m|users|requests|rps)\b)", RegexOptions.IgnoreCase)]
    private static partial Regex QuantifiedMetricRegex();

    [GeneratedRegex(@"\b(when i joined|at the time|our team had|we were facing|legacy|incident|outage|bottleneck)\b")]
    private static partial Regex SituationRegex();

    [GeneratedRegex(@"\b(my goal|needed to|responsible for|asked to|objective|target was|had to)\b")]
    private static partial Regex TaskRegex();

    [GeneratedRegex(@"\b(i built|i designed|i led|i migrated|i implemented|i refactored|i architected|i owned|i wrote)\b")]
    private static partial Regex ActionRegex();

    [GeneratedRegex(@"\b(resulted in|reduced|improved|increased|saved|cut|eliminated|shipped|achieved|zero downtime)\b")]
    private static partial Regex ResultRegex();
}
