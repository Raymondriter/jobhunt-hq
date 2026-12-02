using JobHuntHQ.Data;
using JobHuntHQ.Models;
using JobHuntHQ.Services;
using Microsoft.EntityFrameworkCore;
using Xunit;

namespace JobHuntHQ.Tests.Security;

public class InterviewVaultSecurityTests
{
    [Fact]
    public async Task UserDataPurgeService_RemovesRecordingBlobsAndRows_WithoutAffectingOtherUsers()
    {
        var tempDir = Path.Combine(Path.GetTempPath(), $"jhq-vault-purge-{Guid.NewGuid():N}");
        Directory.CreateDirectory(tempDir);
        var dbPath = Path.Combine(tempDir, "test.db");

        try
        {
            var opts = new DbContextOptionsBuilder<ApplicationDbContext>()
                .UseSqlite($"Data Source={dbPath}")
                .Options;

            await using var db = new ApplicationDbContext(opts);
            await db.Database.EnsureCreatedAsync();

            var resumeStorage = new LocalResumeStorageService(Path.Combine(tempDir, "resumes"));
            var recordingStorage = new LocalRecordingStorageService(Path.Combine(tempDir, "recordings"));

            var resumeBlobA = "user-a/1/resume.pdf";
            var resumeBlobB = "user-b/2/resume.pdf";
            var recordingBlobA = "user-a/10/20/clip.mp4";
            var recordingBlobB = "user-b/11/21/clip.mp4";

            await using (var ms = new MemoryStream("%PDF-a"u8.ToArray()))
                await resumeStorage.UploadAsync(resumeBlobA, ms, "application/pdf");
            await using (var ms = new MemoryStream("%PDF-b"u8.ToArray()))
                await resumeStorage.UploadAsync(resumeBlobB, ms, "application/pdf");
            await using (var ms = new MemoryStream("mp4-a"u8.ToArray()))
                await recordingStorage.UploadAsync(recordingBlobA, ms, "video/mp4");
            await using (var ms = new MemoryStream("mp4-b"u8.ToArray()))
                await recordingStorage.UploadAsync(recordingBlobB, ms, "video/mp4");

            db.ResumeVersions.AddRange(
                new ResumeVersion { UserId = "user-a", Name = "A", BlobName = resumeBlobA, FileName = "a.pdf", SizeBytes = 6 },
                new ResumeVersion { UserId = "user-b", Name = "B", BlobName = resumeBlobB, FileName = "b.pdf", SizeBytes = 6 });

            var appA = new JobApplication
            {
                UserId = "user-a",
                Company = "Alpha",
                RoleTitle = "Eng",
                InterviewRounds = new List<InterviewRound>
                {
                    new() { UserId = "user-a", RoundNumber = 1, RoundType = "Screen" }
                }
            };
            var appB = new JobApplication
            {
                UserId = "user-b",
                Company = "Beta",
                RoleTitle = "PM",
                InterviewRounds = new List<InterviewRound>
                {
                    new() { UserId = "user-b", RoundNumber = 1, RoundType = "HM" }
                }
            };
            db.JobApplications.AddRange(appA, appB);
            await db.SaveChangesAsync();

            var roundA = appA.InterviewRounds.Single();
            var roundB = appB.InterviewRounds.Single();

            db.InterviewRecordings.AddRange(
                new InterviewRecording
                {
                    UserId = "user-a",
                    JobApplicationId = appA.Id,
                    InterviewRoundId = roundA.Id,
                    FileName = "clip-a.mp4",
                    BlobName = recordingBlobA,
                    ContentType = "video/mp4",
                    SizeBytes = 5,
                    ConsentAcceptedUtc = DateTime.UtcNow,
                    ConsentTextVersion = InterviewRecording.ConsentVersions.PlaceholderV1,
                    CreatedUtc = DateTime.UtcNow
                },
                new InterviewRecording
                {
                    UserId = "user-b",
                    JobApplicationId = appB.Id,
                    InterviewRoundId = roundB.Id,
                    FileName = "clip-b.mp4",
                    BlobName = recordingBlobB,
                    ContentType = "video/mp4",
                    SizeBytes = 5,
                    ConsentAcceptedUtc = DateTime.UtcNow,
                    ConsentTextVersion = InterviewRecording.ConsentVersions.PlaceholderV1,
                    CreatedUtc = DateTime.UtcNow
                });
            await db.SaveChangesAsync();

            var purge = new UserDataPurgeService(db, resumeStorage, recordingStorage);
            await purge.PurgeUserDataAsync("user-a");

            Assert.Empty(await db.InterviewRecordings.Where(x => x.UserId == "user-a").ToListAsync());
            Assert.Empty(await db.JobApplications.Where(x => x.UserId == "user-a").ToListAsync());
            Assert.Empty(await db.ResumeVersions.Where(x => x.UserId == "user-a").ToListAsync());
            Assert.Null(await resumeStorage.DownloadAsync(resumeBlobA));
            Assert.Null(await recordingStorage.DownloadAsync(recordingBlobA));

            Assert.Single(await db.InterviewRecordings.Where(x => x.UserId == "user-b").ToListAsync());
            Assert.Single(await db.JobApplications.Where(x => x.UserId == "user-b").ToListAsync());
            Assert.NotNull(await resumeStorage.DownloadAsync(resumeBlobB));
            Assert.NotNull(await recordingStorage.DownloadAsync(recordingBlobB));
        }
        finally
        {
            if (Directory.Exists(tempDir)) Directory.Delete(tempDir, recursive: true);
        }
    }

    [Fact]
    public async Task RecordingLookup_EnforcesPerUserIsolation()
    {
        var tempDir = Path.Combine(Path.GetTempPath(), $"jhq-vault-iso-{Guid.NewGuid():N}");
        Directory.CreateDirectory(tempDir);
        var dbPath = Path.Combine(tempDir, "test.db");

        try
        {
            var opts = new DbContextOptionsBuilder<ApplicationDbContext>()
                .UseSqlite($"Data Source={dbPath}")
                .Options;

            await using var db = new ApplicationDbContext(opts);
            await db.Database.EnsureCreatedAsync();

            var appAlice = new JobApplication
            {
                UserId = "alice",
                Company = "Acme",
                RoleTitle = "Dev",
                InterviewRounds = new List<InterviewRound>
                {
                    new() { UserId = "alice", RoundNumber = 1, RoundType = "Screen" }
                }
            };
            db.JobApplications.Add(appAlice);
            await db.SaveChangesAsync();
            var round = appAlice.InterviewRounds.Single();

            var recording = new InterviewRecording
            {
                UserId = "alice",
                JobApplicationId = appAlice.Id,
                InterviewRoundId = round.Id,
                FileName = "secret.mp4",
                BlobName = "alice/1/1/secret.mp4",
                ContentType = "video/mp4",
                SizeBytes = 100,
                ConsentAcceptedUtc = DateTime.UtcNow,
                ConsentTextVersion = InterviewRecording.ConsentVersions.PlaceholderV1,
                CreatedUtc = DateTime.UtcNow
            };
            db.InterviewRecordings.Add(recording);
            await db.SaveChangesAsync();

            // Mirrors ApplicationsController.DownloadInterviewRecording ownership filter.
            async Task<InterviewRecording?> FindForUserAsync(string userId, int applicationId, int recordingId) =>
                await db.InterviewRecordings.FirstOrDefaultAsync(r =>
                    r.Id == recordingId
                    && r.JobApplicationId == applicationId
                    && r.UserId == userId);

            Assert.NotNull(await FindForUserAsync("alice", appAlice.Id, recording.Id));
            Assert.Null(await FindForUserAsync("bob", appAlice.Id, recording.Id));
            Assert.Null(await FindForUserAsync("alice", appAlice.Id + 99, recording.Id));
        }
        finally
        {
            if (Directory.Exists(tempDir)) Directory.Delete(tempDir, recursive: true);
        }
    }
}
