using JobHuntHQ.Models;
using JobHuntHQ.Services;
using Microsoft.Extensions.Logging.Abstractions;
using Xunit;

namespace JobHuntHQ.Tests.Unit;

public class AiPacketServiceTests
{
    private sealed class StubResumeStorage : IResumeStorageService
    {
        public Task UploadAsync(string blobName, Stream content, string contentType, CancellationToken cancellationToken = default)
            => Task.CompletedTask;

        public Task<Stream?> DownloadAsync(string blobName, CancellationToken cancellationToken = default)
            => Task.FromResult<Stream?>(null);

        public Task DeleteAsync(string blobName, CancellationToken cancellationToken = default)
            => Task.CompletedTask;
    }

    [Fact]
    public async Task BuildPacket_Markdown_AndJson_RenderFullFactLockedStructure_AndCautions()
    {
        var resumeText = new ResumeTextService(new StubResumeStorage());
        var svc = new AiPacketService(resumeText);

        var app = new JobApplication
        {
            Id = 42,
            Company = "Northstar Cloud",
            RoleTitle = "Staff Backend Engineer",
            Status = ApplicationStatus.Saved,
            PostingUrl = "https://boards.greenhouse.io/northstar/jobs/42",
            Location = "Remote (US)",
            PayMin = 180000,
            PayMax = 215000,
            FitVerdict = FitCheckService.VerdictBlocked,
            FitReasons = "Matched: C#, Azure\nMissing: Security clearance",
            BlockingQuestion = "Confirm on-call rotation expectations",
            Notes = "Referred by Priya",
            PostingText = "Build distributed C# / .NET 10 services on Azure."
        };
        var profile = new SearchProfile
        {
            TargetRoles = "Staff Engineer",
            RemotePreference = "Fully remote",
            PayFloor = 170000,
            MustHaves = "C#, Azure",
            DealBreakers = "Security clearance",
            SkipCompanies = "BadCo",
            StandingAnswers = "Work authorization: Authorized to work in the U.S."
        };
        var resume = new ResumeVersion
        {
            Id = 7,
            Name = "Senior .NET 2026",
            Notes = "Main backend resume",
            FileName = null
        };

        var packet = await svc.BuildPacketAsync(app, profile, resume, otherApplicationsAtCompany: 1);

        Assert.Equal("greenhouse", packet.AtsKey);
        Assert.Equal("Greenhouse", packet.AtsName);
        Assert.True(packet.Cautions.Count >= 2); // Blocked fit + duplicate company + no resume PDF
        Assert.NotEmpty(packet.ReadyPrompts);

        var md = svc.BuildMarkdown(packet);
        Assert.Contains("packetVersion: 2", md);
        Assert.Contains("atsDetected: greenhouse", md);
        Assert.Contains("Northstar Cloud", md);
        Assert.Contains("reviews and submits the application themselves", md, StringComparison.OrdinalIgnoreCase);
        Assert.Contains("Authorized to work in the U.S.", md);
        Assert.Contains("Build distributed C# / .NET 10 services on Azure.", md);
        Assert.Contains("Greenhouse", md);

        var json = svc.BuildJson(packet);
        Assert.Contains("\"packetVersion\": 2", json);
        Assert.Contains("Northstar Cloud", json);
        Assert.Contains("greenhouse", json);

        var shortPrompt = AiPacketService.BuildShortPrompt(app);
        Assert.Contains("Northstar Cloud", shortPrompt);
        Assert.Contains("never submit", shortPrompt, StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public async Task BuildPacket_MinimalApplication_RendersCleanlyWithoutNullExceptions()
    {
        var resumeText = new ResumeTextService(new StubResumeStorage());
        var svc = new AiPacketService(resumeText);

        var app = new JobApplication
        {
            Id = 1,
            Company = "Acme",
            RoleTitle = "Engineer",
            Status = ApplicationStatus.Applied
        };

        var packet = await svc.BuildPacketAsync(app, null, null, otherApplicationsAtCompany: 0);
        var md = svc.BuildMarkdown(packet);
        var json = svc.BuildJson(packet);

        Assert.Equal(AtsInfo.UnknownKey, packet.AtsKey);
        Assert.Contains("# Job application packet — Acme — Engineer", md);
        Assert.Contains("not posted", md);
        Assert.Contains("\"company\": \"Acme\"", json);
    }
}
