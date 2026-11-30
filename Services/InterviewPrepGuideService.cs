using System.Text;
using JobHuntHQ.Models;

namespace JobHuntHQ.Services;

public sealed record PitchBeatPrompt(int Step, string Title, string Guidance);

public sealed record RehearsalFlashcard(string Category, string Prompt, string Cue, int TargetSeconds);

public sealed class InterviewPrepGuide
{
    public List<PitchBeatPrompt> PitchBeats { get; init; } = new();
    public string CompensationScript { get; init; } = string.Empty;
    public string StarterGapBridgesTemplate { get; init; } = string.Empty;
    public List<RehearsalFlashcard> Flashcards { get; init; } = new();
}

/// <summary>
/// Deterministic, zero-cost ($0) guided interview preparation engine
/// (OpenSpec change: jobhunt-guided-interview-prep). Turns any application,
/// search profile, resume skill match, and STAR Story Bank into a structured
/// 4-beat spoken pitch guide, compensation guardrails, starter gap-bridge map,
/// and timed self-paced flashcard drill — no external LLM required.
/// </summary>
public static class InterviewPrepGuideService
{
    public static InterviewPrepGuide BuildGuide(
        JobApplication app,
        SearchProfile? profile,
        ResumeMatchReport? match,
        IReadOnlyList<StoryBankItem> rankedStories,
        InterviewRound? focusRound)
    {
        var company = string.IsNullOrWhiteSpace(app.Company) ? "this company" : app.Company.Trim();
        var role = string.IsNullOrWhiteSpace(app.RoleTitle) ? "this role" : app.RoleTitle.Trim();

        var beats = new List<PitchBeatPrompt>
        {
            new(1, "Current Base (~15s)", "Your years of experience, primary domain, and remote/team context."),
            new(2, "Core Technical Ownership (~15s)", "Your daily stack and end-to-end responsibilities (design, APIs, data, delivery)."),
            new(3, "Standout Proof (~15s)", "One concrete modernization, scale, reliability, or architecture win you personally owned."),
            new(4, $"Why {company} (~15s)", $"Connect what {company} builds directly to the ownership you want in {role}.")
        };

        var compScript = BuildCompensationScript(app, profile);
        var starterMap = BuildStarterGapBridges(match);
        var cards = BuildFlashcards(app, company, role, match, rankedStories, focusRound);

        return new InterviewPrepGuide
        {
            PitchBeats = beats,
            CompensationScript = compScript,
            StarterGapBridgesTemplate = starterMap,
            Flashcards = cards
        };
    }

    private static string BuildCompensationScript(JobApplication app, SearchProfile? profile)
    {
        var payMin = app.PayMin ?? app.SalaryMin;
        var payMax = app.PayMax ?? app.SalaryMax;
        var floor = profile?.PayFloor;

        if (payMin.HasValue || payMax.HasValue)
        {
            var posted = (payMin, payMax) switch
            {
                (int a, int b) => $"${a:N0}–${b:N0}",
                (int a, null) => $"${a:N0}+",
                (null, int b) => $"up to ${b:N0}",
                _ => "the posted band"
            };
            return floor.HasValue
                ? $"The posting lists {posted} (your floor is ${floor.Value:N0}). Confirm total compensation & leveling: \"The posted {posted} range aligns well with what I'm targeting depending on scope and total package.\""
                : $"The posting lists {posted}. Confirm leveling and bonus/benefits: \"The posted {posted} range looks aligned depending on total compensation and role scope.\"";
        }

        if (floor.HasValue)
        {
            return $"No pay range was listed on the posting. Ask first: \"Could you share the budgeted range for this level so we can make sure we're aligned?\" If pressed for a number first, anchor cleanly above your ${floor.Value:N0} floor based on market rate and total package.";
        }

        return "No pay range was listed. Ask first: \"Could you share the budgeted compensation band for this role so we can make sure we're aligned?\" (Tip: set your Pay Floor on Search Profile for tailored guardrails.)";
    }

    private static string BuildStarterGapBridges(ResumeMatchReport? match)
    {
        if (match is null || (match.MatchedSkills.Count == 0 && match.MissingSkills.Count == 0))
        {
            return "MATCHED STRENGTHS (real evidence):\n- [Key skill]: [1-line real project or production outcome]\n\nHONEST GAP BRIDGES (transferable experience — never fabricate):\n- [Unlisted skill]: [What adjacent tool you've shipped in production + how you'd ramp quickly]";
        }

        var sb = new StringBuilder();
        if (match.MatchedSkills.Count > 0)
        {
            sb.AppendLine("MATCHED STRENGTHS (real evidence):");
            foreach (var sk in match.MatchedSkills.Take(6))
            {
                sb.AppendLine($"- {sk}: [Add 1-line real production proof]");
            }
            sb.AppendLine();
        }
        if (match.MissingSkills.Count > 0)
        {
            sb.AppendLine("HONEST GAP BRIDGES (transferable experience — never fabricate):");
            foreach (var sk in match.MissingSkills.Take(5))
            {
                sb.AppendLine($"- {sk}: [State plainly what adjacent stack you've used in production and how you'd ramp onto their {sk} workflow]");
            }
        }
        return sb.ToString().TrimEnd();
    }

    private static List<RehearsalFlashcard> BuildFlashcards(
        JobApplication app,
        string company,
        string role,
        ResumeMatchReport? match,
        IReadOnlyList<StoryBankItem> rankedStories,
        InterviewRound? focusRound)
    {
        var cards = new List<RehearsalFlashcard>
        {
            new(
                "60-Second Spoken Pitch",
                $"Tell me about yourself and why you're interested in the {role} role at {company}.",
                !string.IsNullOrWhiteSpace(app.ElevatorPitch)
                    ? app.ElevatorPitch!
                    : "Hit all 4 beats naturally: 1) Current Base → 2) Core Technical Ownership → 3) Standout Proof → 4) Why this company.",
                60)
        };

        if (match is not null && match.MissingSkills.Count > 0)
        {
            foreach (var gap in match.MissingSkills.Take(2))
            {
                cards.Add(new RehearsalFlashcard(
                    "Honest Gap Bridge",
                    $"We use {gap} here — what's your hands-on experience with it?",
                    !string.IsNullOrWhiteSpace(app.GapBridgesNotes)
                        ? app.GapBridgesNotes!
                        : $"Be direct and honest: explain what adjacent production tool you've shipped, highlight the transferable fundamentals, and explain how you ramp quickly without claiming experience you don't have.",
                    60));
            }
        }

        foreach (var story in rankedStories.Take(3))
        {
            var cue = $"S: {story.Situation}\nT: {story.Task}\nA: {story.Action}\nR: {story.Result}".Trim();
            var tagHint = string.IsNullOrWhiteSpace(story.Tags) ? "ownership and technical execution" : story.Tags;
            cards.Add(new RehearsalFlashcard(
                "STAR Story (90s)",
                $"Tell me about a time you demonstrated {tagHint} — walk me through \"{story.Title}\".",
                cue,
                90));
        }

        cards.Add(new RehearsalFlashcard(
            "Closing Questions",
            $"What questions do you have for us about {company} or the {role} team?",
            !string.IsNullOrWhiteSpace(focusRound?.QuestionsToAsk)
                ? focusRound!.QuestionsToAsk!
                : "Pick 2–3 sharp questions: 1) Team & product focus, 2) Mix of greenfield vs. modernization, 3) Remaining interview stages & timeline.",
            45));

        return cards;
    }
}
