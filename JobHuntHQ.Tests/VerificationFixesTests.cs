using JobHuntHQ.Functions;
using JobHuntHQ.Models;
using JobHuntHQ.Services;
using Xunit;

namespace JobHuntHQ.Tests;

public class VerificationFixesTests
{
    [Fact]
    public void TruncateSafe_NeverSplitsUtf16SurrogatePairs()
    {
        var input = new string('A', 1999) + "🚀"; // 2001 UTF-16 code units; surrogate sits at 1999..2000
        var result = InputSanitizer.TruncateSafe(input, 2000, out var wasTruncated);

        Assert.True(wasTruncated);
        Assert.NotNull(result);
        Assert.Equal(1999, result!.Length);
        Assert.False(char.IsSurrogate(result[^1]));
    }

    [Fact]
    public void SanitizeFileName_StripsWindowsIllegalCharsAndCapsLength()
    {
        var nasty = "Acme: \"Cloud\" / Corp? <v2> | *" + new string('X', 150);
        var clean = InputSanitizer.SanitizeFileName(nasty, maxLength: 60);

        Assert.True(clean.Length <= 60);
        Assert.DoesNotContain(":", clean);
        Assert.DoesNotContain("\"", clean);
        Assert.DoesNotContain("?", clean);
        Assert.DoesNotContain("<", clean);
        Assert.DoesNotContain(">", clean);
        Assert.DoesNotContain("|", clean);
        Assert.DoesNotContain("*", clean);
        Assert.DoesNotContain("/", clean);
        Assert.DoesNotContain("\\", clean);
        Assert.StartsWith("Acme-Cloud-Corp-v2-", clean);
    }

    [Fact]
    public void ResolveFocusRound_FallsBackWhenRequestedIdInvalidOrMissing()
    {
        var rounds = new List<InterviewRound>
        {
            new() { Id = 10, RoundNumber = 1, Completed = true },
            new() { Id = 20, RoundNumber = 2, Completed = false },
            new() { Id = 30, RoundNumber = 3, Completed = false }
        };

        Assert.Equal(30, InterviewPacketService.ResolveFocusRound(rounds, 30)?.Id);
        Assert.Equal(20, InterviewPacketService.ResolveFocusRound(rounds, 99999)?.Id);
        Assert.Equal(20, InterviewPacketService.ResolveFocusRound(rounds, 0)?.Id);
        Assert.Equal(20, InterviewPacketService.ResolveFocusRound(rounds, -1)?.Id);
        Assert.Equal(20, InterviewPacketService.ResolveFocusRound(rounds, null)?.Id);
    }

    [Fact]
    public void BuildIcsCalendarInvite_EmitsTzidWhenTimeZoneLabelMapsToIana()
    {
        var app = new JobApplication { Id = 32, Company = "IRIS Software Group", RoleTitle = "Senior Software Engineer" };
        var round = new InterviewRound
        {
            Id = 5,
            RoundNumber = 1,
            RoundType = "Recruiter Screen",
            ScheduledLocal = new DateTime(2026, 12, 7, 10, 30, 0),
            TimeZoneLabel = "EST (America/New_York)",
            DurationMinutes = 30
        };

        var ics = InterviewPacketService.BuildIcsCalendarInvite(app, round, "https://example.com/Applications/Interview/32?live=true");

        Assert.Contains("DTSTART;TZID=America/New_York:20261207T103000", ics);
        Assert.Contains("DTEND;TZID=America/New_York:20261207T110000", ics);
    }

    [Fact]
    public void DailyDigestFormatter_OmitsZeroFollowUpsWhenOnlyInterviewsPresent()
    {
        var interviews = new List<DigestInterview>
        {
            new("IRIS Software Group", "Senior Software Engineer", 1, "Recruiter Screen", new DateTime(2026, 11, 30, 10, 0, 0), "EST")
        };

        var rendered = DailyDigestFormatter.Format(Array.Empty<DigestItem>(), interviews, new DateOnly(2026, 11, 30));

        Assert.Equal("JobHunt HQ — 1 upcoming interview in the next 48 hours", rendered.Subject);
        Assert.DoesNotContain("0 follow-up", rendered.Subject);
        Assert.Contains("IRIS Software Group", rendered.PlainText);
        Assert.Contains("IRIS Software Group", rendered.Html);
    }

    [Fact]
    public void DailyDigestFormatter_HtmlEncodesSpecialCharactersAndMarksOverdue()
    {
        var items = new List<DigestItem>
        {
            new("AT&T <Core>", "C# & .NET \"Lead\"", "<script>alert(1)</script>", new DateOnly(2026, 11, 25))
        };

        var rendered = DailyDigestFormatter.Format(items, Array.Empty<DigestInterview>(), new DateOnly(2026, 11, 30));

        Assert.Equal("JobHunt HQ — 1 follow-up due in the next 48 hours", rendered.Subject);
        Assert.Contains("(OVERDUE)", rendered.PlainText);
        Assert.Contains("AT&amp;T &lt;Core&gt;", rendered.Html);
        Assert.Contains("&lt;script&gt;alert(1)&lt;/script&gt;", rendered.Html);
        Assert.DoesNotContain("<script>", rendered.Html);
    }
}
