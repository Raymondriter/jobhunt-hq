using System.Text;
using JobHuntHQ.Models;

namespace JobHuntHQ.Services;

public sealed record PitchBeatPrompt(int Step, string Title, string Guidance);

public sealed record RehearsalFlashcard(string Category, string Prompt, string Cue, int TargetSeconds);

public sealed record StudyQuizItem(
    string Category,
    string Question,
    IReadOnlyList<string> Options,
    int CorrectIndex,
    string Explanation);

public sealed class InterviewPrepGuide
{
    public List<PitchBeatPrompt> PitchBeats { get; init; } = new();
    public string CompensationScript { get; init; } = string.Empty;
    public string StarterGapBridgesTemplate { get; init; } = string.Empty;
    public List<RehearsalFlashcard> Flashcards { get; init; } = new();
    public List<StudyQuizItem> QuizItems { get; init; } = new();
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
        var cards = BuildFlashcards(app, company, role, match, rankedStories, focusRound, compScript);
        var quizItems = BuildQuizItems(app, company, role, profile, match, rankedStories, compScript);

        return new InterviewPrepGuide
        {
            PitchBeats = beats,
            CompensationScript = compScript,
            StarterGapBridgesTemplate = starterMap,
            Flashcards = cards,
            QuizItems = quizItems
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
        InterviewRound? focusRound,
        string compScript)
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

        if (!string.IsNullOrWhiteSpace(app.CompanyResearch))
        {
            cards.Add(new RehearsalFlashcard(
                "Company Intel",
                $"What do you know about {company}'s business, tech stack, and current priorities?",
                app.CompanyResearch!.Trim(),
                45));
        }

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

        if (app.PayMin.HasValue || app.PayMax.HasValue || app.SalaryMin.HasValue || app.SalaryMax.HasValue || !string.IsNullOrWhiteSpace(compScript))
        {
            cards.Add(new RehearsalFlashcard(
                "Compensation Guardrail",
                $"What are your compensation expectations for the {role} role at {company}?",
                compScript,
                30));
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

    private static List<StudyQuizItem> BuildQuizItems(
        JobApplication app,
        string company,
        string role,
        SearchProfile? profile,
        ResumeMatchReport? match,
        IReadOnlyList<StoryBankItem> rankedStories,
        string compScript)
    {
        var items = new List<StudyQuizItem>();

        // 1. 4-beat pitch structure check
        items.Add(new StudyQuizItem(
            "Pitch Discipline",
            $"In your 60-second opener for {company}, what should Beat 4 (the final ~15 seconds) accomplish?",
            new[]
            {
                "Recite every previous job title in reverse chronological order",
                $"Connect what {company} builds directly to the ownership you want in {role}",
                "Ask immediately about PTO and benefits before they ask you anything",
                "Read your full resume summary word-for-word"
            },
            1,
            $"End your 60-second pitch by linking your proven strengths directly to {company}'s mission and the {role} scope."));

        // 2. Gap bridge check (personalized when missing skills exist)
        if (match is not null && match.MissingSkills.Count > 0)
        {
            var topGap = match.MissingSkills[0];
            items.Add(new StudyQuizItem(
                "Honest Gap Bridge",
                $"The posting mentions {topGap}, which isn't highlighted on your linked resume. What is the strongest, fact-grounded answer?",
                new[]
                {
                    $"Claim 5+ years of production {topGap} expertise to get past the screen",
                    $"Say you have never heard of {topGap} and move on quickly",
                    $"State plainly what adjacent stack you shipped in production, connect the fundamentals, and explain how you ramp onto {topGap}",
                    "Skip the question and redirect to salary expectations"
                },
                2,
                $"Never fabricate experience. Interviewers respect engineers who name real adjacent production work and show a concrete ramp plan for {topGap}."));
        }

        // 3. Matched skill proof check
        if (match is not null && match.MatchedSkills.Count > 0)
        {
            var topMatch = match.MatchedSkills[0];
            var otherMatches = string.Join(", ", match.MatchedSkills.Take(3));
            items.Add(new StudyQuizItem(
                "Resume Overlap",
                $"Which of these skills is a verified overlap between your resume and the {company} posting?",
                new[]
                {
                    topMatch,
                    "COBOL Mainframe JCL",
                    "SAP ABAP Basis",
                    "Fortran 77"
                },
                0,
                $"Your resume directly matches {otherMatches} on this posting — anchor your technical stories around these verified strengths."));
        }

        // 4. STAR Story recall check
        if (rankedStories.Count > 0)
        {
            var topStory = rankedStories[0];
            var resultSnippet = string.IsNullOrWhiteSpace(topStory.Result)
                ? "The measurable production outcome you owned"
                : topStory.Result.Trim().Length > 110
                    ? topStory.Result.Trim()[..107] + "…"
                    : topStory.Result.Trim();

            items.Add(new StudyQuizItem(
                "STAR Recall",
                $"When telling your \"{topStory.Title}\" story, which part proves real senior impact in the final 15 seconds?",
                new[]
                {
                    "Spending 60 seconds explaining background team history",
                    $"Landing the Result clearly: {resultSnippet}",
                    "Listing every tool installed on your laptop",
                    "Speaking in vague 'we' statements without stating your own ownership"
                },
                1,
                "Keep Situation/Task brief (~20%), spend most time on your personal Action (~60%), and close sharply on the measurable Result (~20%)."));
        }

        // 5. Compensation guardrail check
        var hasPostedPay = (app.PayMin ?? app.SalaryMin).HasValue || (app.PayMax ?? app.SalaryMax).HasValue;
        items.Add(new StudyQuizItem(
            "Compensation",
            hasPostedPay
                ? $"The {company} posting includes a pay band. How should you respond when asked about compensation?"
                : $"No pay range is listed for {company}. What is your best first move when compensation comes up?",
            hasPostedPay
                ? new[]
                {
                    "Accept the bottom of the range immediately without asking about scope",
                    "Confirm total package & leveling and align to the posted range",
                    "Refuse to discuss compensation until after signing an offer",
                    "Quote a random number without checking your Search Profile floor"
                }
                : new[]
                {
                    "Ask them to share the budgeted range for this level first, and anchor above your floor if pressed",
                    "Give your lowest acceptable number immediately",
                    "Say compensation doesn't matter at all",
                    "End the call if they ask about salary"
                },
            hasPostedPay ? 1 : 0,
            compScript));

        return items;
    }
}
