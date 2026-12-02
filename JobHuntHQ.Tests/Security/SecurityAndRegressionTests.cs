using JobHuntHQ.Data;
using JobHuntHQ.Models;
using JobHuntHQ.Services;
using Microsoft.EntityFrameworkCore;
using Xunit;

namespace JobHuntHQ.Tests.Security;

public class SecurityAndRegressionTests
{
    [Theory]
    [InlineData("http://localhost/admin")]
    [InlineData("http://127.0.0.1:8080/secret")]
    [InlineData("http://169.254.169.254/metadata/instance")]
    [InlineData("http://10.0.0.1/internal")]
    [InlineData("http://192.168.1.1/router")]
    [InlineData("file:///etc/passwd")]
    [InlineData("https://user:pass@example.com/jobs")]
    public async Task PostingFetchService_BlocksSsrfAndUnsafeUrls(string unsafeUrl)
    {
        using var http = new HttpClient();
        var fetcher = new PostingFetchService(http);
        var res = await fetcher.FetchAsync(unsafeUrl);
        Assert.False(res.Success);
        Assert.Null(res.Text);
    }

    [Fact]
    public async Task UserDataPurgeService_RemovesAllUserDataAndBlobsWithoutAffectingOtherUsers()
    {
        var tempDir = Path.Combine(Path.GetTempPath(), $"jhq-purge-test-{Guid.NewGuid():N}");
        Directory.CreateDirectory(tempDir);
        var dbPath = Path.Combine(tempDir, "test.db");

        try
        {
            var opts = new DbContextOptionsBuilder<ApplicationDbContext>()
                .UseSqlite($"Data Source={dbPath}")
                .Options;

            await using var db = new ApplicationDbContext(opts);
            await db.Database.EnsureCreatedAsync();

            var storage = new LocalResumeStorageService(Path.Combine(tempDir, "resumes"));
            var recordingStorage = new LocalRecordingStorageService(Path.Combine(tempDir, "recordings"));
            var blobA = "user-a/1/resume.pdf";
            var blobB = "user-b/2/resume.pdf";
            var recordingBlobA = "user-a/1/1/rec.mp4";
            await using (var ms = new MemoryStream("%PDF-1.4 demo"u8.ToArray()))
                await storage.UploadAsync(blobA, ms, "application/pdf");
            await using (var ms = new MemoryStream("%PDF-1.4 other"u8.ToArray()))
                await storage.UploadAsync(blobB, ms, "application/pdf");
            await using (var ms = new MemoryStream("rec-a"u8.ToArray()))
                await recordingStorage.UploadAsync(recordingBlobA, ms, "video/mp4");

            db.SearchProfiles.AddRange(
                new SearchProfile { UserId = "user-a", TargetRoles = "Dev" },
                new SearchProfile { UserId = "user-b", TargetRoles = "PM" });
            db.ResumeVersions.AddRange(
                new ResumeVersion { UserId = "user-a", Name = "A", BlobName = blobA, FileName = "a.pdf", SizeBytes = 13 },
                new ResumeVersion { UserId = "user-b", Name = "B", BlobName = blobB, FileName = "b.pdf", SizeBytes = 14 });
            var appA = new JobApplication
            {
                UserId = "user-a", Company = "Alpha", RoleTitle = "Eng",
                InterviewRounds = new List<InterviewRound> { new() { UserId = "user-a", RoundNumber = 1, RoundType = "Screen" } }
            };
            db.JobApplications.AddRange(
                appA,
                new JobApplication { UserId = "user-b", Company = "Beta", RoleTitle = "PM" });
            db.StoryBankItems.AddRange(
                new StoryBankItem { UserId = "user-a", Title = "Story A" },
                new StoryBankItem { UserId = "user-b", Title = "Story B" });
            db.ApiTokens.AddRange(
                new ApiToken { UserId = "user-a", Name = "T-A", TokenPrefix = "jhq_aaaaaaaa", TokenHash = new string('a', 64), Scopes = "profile:read" },
                new ApiToken { UserId = "user-b", Name = "T-B", TokenPrefix = "jhq_bbbbbbbb", TokenHash = new string('b', 64), Scopes = "profile:read" });
            await db.SaveChangesAsync();

            db.InterviewRecordings.Add(new InterviewRecording
            {
                UserId = "user-a",
                JobApplicationId = appA.Id,
                InterviewRoundId = appA.InterviewRounds.Single().Id,
                FileName = "rec.mp4",
                BlobName = recordingBlobA,
                ContentType = "video/mp4",
                SizeBytes = 5,
                ConsentAcceptedUtc = DateTime.UtcNow,
                ConsentTextVersion = InterviewRecording.ConsentVersions.PlaceholderV1,
                CreatedUtc = DateTime.UtcNow
            });
            await db.SaveChangesAsync();

            var purge = new UserDataPurgeService(db, storage, recordingStorage);
            await purge.PurgeUserDataAsync("user-a");

            Assert.Empty(await db.JobApplications.Where(x => x.UserId == "user-a").ToListAsync());
            Assert.Empty(await db.InterviewRounds.Where(x => x.UserId == "user-a").ToListAsync());
            Assert.Empty(await db.InterviewRecordings.Where(x => x.UserId == "user-a").ToListAsync());
            Assert.Empty(await db.StoryBankItems.Where(x => x.UserId == "user-a").ToListAsync());
            Assert.Empty(await db.ResumeVersions.Where(x => x.UserId == "user-a").ToListAsync());
            Assert.Empty(await db.SearchProfiles.Where(x => x.UserId == "user-a").ToListAsync());
            Assert.Empty(await db.ApiTokens.Where(x => x.UserId == "user-a").ToListAsync());
            Assert.Null(await storage.DownloadAsync(blobA));
            Assert.Null(await recordingStorage.DownloadAsync(recordingBlobA));

            // User B must remain 100% intact.
            Assert.Single(await db.JobApplications.Where(x => x.UserId == "user-b").ToListAsync());
            Assert.NotNull(await storage.DownloadAsync(blobB));
        }
        finally
        {
            if (Directory.Exists(tempDir)) Directory.Delete(tempDir, recursive: true);
        }
    }
}
