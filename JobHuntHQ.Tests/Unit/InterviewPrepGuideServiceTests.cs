using JobHuntHQ.Models;
using JobHuntHQ.Services;
using Xunit;

namespace JobHuntHQ.Tests.Unit;

public class InterviewPrepGuideServiceTests
{
    [Fact]
    public void BuildGuide_GeneratesCompanyIntel_Compensation_GapBridge_AndQuizItems()
    {
        var app = new JobApplication
        {
            Company = "Northstar Cloud",
            RoleTitle = "Senior Backend Engineer",
            PayMin = 175000,
            PayMax = 205000,
            ElevatorPitch = "10 years building resilient .NET services on Azure.",
            CompanyResearch = "Series C observability leader ($120M ARR) expanding Azure ingestion.",
            GapBridgesNotes = "Bridge Kafka depth via Azure Service Bus + Event Hubs (50k msg/sec)."
        };
        var profile = new SearchProfile { PayFloor = 165000 };
        var match = new ResumeMatchReport(
            HasPostingText: true,
            HasResumeText: true,
            MatchedSkills: new List<string> { "C#", "Azure", "PostgreSQL" },
            MissingSkills: new List<string> { "Kafka", "Go" },
            MatchPercent: 75);
        var stories = new List<StoryBankItem>
        {
            new()
            {
                Id = 1,
                Title = "Zero-downtime Azure SQL migration",
                Tags = "C#, Azure, SQL",
                Situation = "Legacy monolith had 45-minute deploy windows.",
                Task = "Cut deploy downtime to zero.",
                Action = "Built expand-contract migrations and blue-green swap.",
                Result = "Eliminated downtime across 120 releases/year."
            }
        };
        var round = new InterviewRound
        {
            RoundNumber = 2,
            RoundType = "Architecture Panel",
            QuestionsToAsk = "How do platform teams balance latency SLOs with multi-region failover?"
        };

        var guide = InterviewPrepGuideService.BuildGuide(app, profile, match, stories, round);

        Assert.Equal(4, guide.PitchBeats.Count);
        Assert.Contains("$175,000–$205,000", guide.CompensationScript);
        Assert.Contains("$165,000", guide.CompensationScript);

        // Flashcards include Pitch, Company Intel, Gap Bridges, STAR Story, Compensation, Closing
        Assert.Contains(guide.Flashcards, c => c.Category == "60-Second Spoken Pitch");
        Assert.Contains(guide.Flashcards, c => c.Category == "Company Intel" && c.Cue.Contains("$120M ARR"));
        Assert.Contains(guide.Flashcards, c => c.Category == "Honest Gap Bridge" && c.Prompt.Contains("Kafka"));
        Assert.Contains(guide.Flashcards, c => c.Category == "STAR Story (90s)" && c.Prompt.Contains("Zero-downtime Azure SQL migration"));
        Assert.Contains(guide.Flashcards, c => c.Category == "Compensation Guardrail");
        Assert.Contains(guide.Flashcards, c => c.Category == "Closing Questions" && c.Cue.Contains("latency SLOs"));

        // Deterministic Study Studio Quiz items
        Assert.Equal(5, guide.QuizItems.Count);
        Assert.All(guide.QuizItems, q =>
        {
            Assert.True(q.Options.Count >= 4);
            Assert.InRange(q.CorrectIndex, 0, q.Options.Count - 1);
            Assert.False(string.IsNullOrWhiteSpace(q.Explanation));
        });
        Assert.Contains(guide.QuizItems, q => q.Category == "Honest Gap Bridge" && q.Question.Contains("Kafka"));
        Assert.Contains(guide.QuizItems, q => q.Category == "Resume Overlap" && q.Options[q.CorrectIndex] == "C#");
        Assert.Contains(guide.QuizItems, q => q.Category == "STAR Recall" && q.Question.Contains("Zero-downtime Azure SQL migration"));
    }

    [Fact]
    public void BuildGuide_WithMinimalData_StillProducesSafeDeterministicDeckAndQuiz()
    {
        var app = new JobApplication { Company = "", RoleTitle = "" };
        var guide = InterviewPrepGuideService.BuildGuide(app, null, null, Array.Empty<StoryBankItem>(), null);

        Assert.Equal(4, guide.PitchBeats.Count);
        Assert.True(guide.Flashcards.Count >= 3);
        Assert.True(guide.QuizItems.Count >= 2);
        Assert.Contains("budgeted compensation band", guide.CompensationScript);
        Assert.Contains("HONEST GAP BRIDGES", guide.StarterGapBridgesTemplate);
    }
}
