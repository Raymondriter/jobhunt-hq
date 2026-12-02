using JobHuntHQ.Data;
using JobHuntHQ.Models;
using JobHuntHQ.Services;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;
using Xunit;

namespace JobHuntHQ.Tests.Unit;

/// <summary>
/// Per-user Interview Vault storage cap (MaxRecordingBytesPerUser, default 250 MB).
/// Covers under-cap accept, over-cap reject, delete frees space, and tenant isolation.
/// </summary>
public class RecordingUserQuotaTests
{
    private const long CapBytes = 10L * 1024 * 1024; // 10 MB test cap for fast fixtures

    private static RecordingUploadValidator CreateValidator(long perUserBytes = CapBytes) =>
        new(Options.Create(new BlobStorageOptions
        {
            MaxRecordingBytes = CapBytes,
            MaxRecordingBytesPerUser = perUserBytes
        }));

    private static async Task<(ApplicationDbContext Db, string TempDir)> CreateDbAsync()
    {
        var tempDir = Path.Combine(Path.GetTempPath(), $"jhq-rec-quota-{Guid.NewGuid():N}");
        Directory.CreateDirectory(tempDir);
        var opts = new DbContextOptionsBuilder<ApplicationDbContext>()
            .UseSqlite($"Data Source={Path.Combine(tempDir, "test.db")}")
            .Options;
        var db = new ApplicationDbContext(opts);
        await db.Database.EnsureCreatedAsync();
        return (db, tempDir);
    }

    private static async Task<(JobApplication App, InterviewRound Round)> SeedAppAsync(
        ApplicationDbContext db, string userId, string company = "Acme")
    {
        var app = new JobApplication
        {
            UserId = userId,
            Company = company,
            RoleTitle = "Eng",
            InterviewRounds =
            [
                new InterviewRound { UserId = userId, RoundNumber = 1, RoundType = "Screen" }
            ]
        };
        db.JobApplications.Add(app);
        await db.SaveChangesAsync();
        return (app, app.InterviewRounds.Single());
    }

    private static InterviewRecording MakeRecording(
        string userId, int appId, int roundId, long sizeBytes, string name = "clip.mp4") =>
        new()
        {
            UserId = userId,
            JobApplicationId = appId,
            InterviewRoundId = roundId,
            FileName = name,
            BlobName = $"{userId}/{appId}/{roundId}/{Guid.NewGuid():N}.mp4",
            ContentType = "video/mp4",
            SizeBytes = sizeBytes,
            ConsentAcceptedUtc = DateTime.UtcNow,
            ConsentTextVersion = InterviewRecording.ConsentVersions.V1,
            CreatedUtc = DateTime.UtcNow
        };

    /// <summary>Mirrors ApplicationsController.GetRecordingBytesUsedAsync (UserId-scoped sum).</summary>
    private static async Task<long> GetUsedAsync(ApplicationDbContext db, string userId) =>
        await db.InterviewRecordings
            .Where(r => r.UserId == userId)
            .SumAsync(r => (long?)r.SizeBytes) ?? 0L;

    [Fact]
    public void ValidateUserQuota_Accepts_WhenUnderCap()
    {
        var v = CreateValidator();
        // 6 MB used + 3 MB incoming = 9 MB under 10 MB cap
        Assert.Null(v.ValidateUserQuota(6L * 1024 * 1024, 3L * 1024 * 1024));
    }

    [Fact]
    public void ValidateUserQuota_Rejects_WhenOverCap_WithClearMessage()
    {
        var v = CreateValidator(perUserBytes: 250L * 1024 * 1024);
        var err = v.ValidateUserQuota(200L * 1024 * 1024, 60L * 1024 * 1024);
        Assert.NotNull(err);
        Assert.Contains("250 MB recording storage limit", err, StringComparison.Ordinal);
        Assert.Contains("Delete an older recording", err, StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public void FormatUserUsageDisplay_ShowsUsedOfCap()
    {
        var v = CreateValidator(perUserBytes: 250L * 1024 * 1024);
        Assert.Equal("0 of 250 MB used", v.FormatUserUsageDisplay(0));
        Assert.Equal("12.5 of 250 MB used", v.FormatUserUsageDisplay(12L * 1024 * 1024 + 512 * 1024));
        Assert.Equal("250 of 250 MB used", v.FormatUserUsageDisplay(250L * 1024 * 1024));
    }

    [Fact]
    public async Task UnderCap_UploadWouldBeAccepted_BasedOnSummedSizeBytes()
    {
        var (db, tempDir) = await CreateDbAsync();
        await using (db)
        {
            try
            {
                var v = CreateValidator();
                var (app, round) = await SeedAppAsync(db, "user-a");
                db.InterviewRecordings.Add(MakeRecording("user-a", app.Id, round.Id, 4L * 1024 * 1024));
                await db.SaveChangesAsync();

                var used = await GetUsedAsync(db, "user-a");
                Assert.Equal(4L * 1024 * 1024, used);
                Assert.Null(v.ValidateUserQuota(used, 5L * 1024 * 1024)); // 9 MB total under 10 MB
            }
            finally
            {
                if (Directory.Exists(tempDir)) Directory.Delete(tempDir, recursive: true);
            }
        }
    }

    [Fact]
    public async Task OverCap_UploadWouldBeRejected_BasedOnSummedSizeBytes()
    {
        var (db, tempDir) = await CreateDbAsync();
        await using (db)
        {
            try
            {
                var v = CreateValidator();
                var (app, round) = await SeedAppAsync(db, "user-a");
                db.InterviewRecordings.AddRange(
                    MakeRecording("user-a", app.Id, round.Id, 6L * 1024 * 1024, "a.mp4"),
                    MakeRecording("user-a", app.Id, round.Id, 3L * 1024 * 1024, "b.mp4"));
                await db.SaveChangesAsync();

                var used = await GetUsedAsync(db, "user-a");
                Assert.Equal(9L * 1024 * 1024, used);
                var err = v.ValidateUserQuota(used, 2L * 1024 * 1024); // 11 MB > 10 MB
                Assert.NotNull(err);
                Assert.Contains("recording storage limit", err, StringComparison.OrdinalIgnoreCase);
            }
            finally
            {
                if (Directory.Exists(tempDir)) Directory.Delete(tempDir, recursive: true);
            }
        }
    }

    [Fact]
    public async Task Delete_FreesSpace_SoNextUploadFits()
    {
        var (db, tempDir) = await CreateDbAsync();
        await using (db)
        {
            try
            {
                var v = CreateValidator();
                var (app, round) = await SeedAppAsync(db, "user-a");
                var keep = MakeRecording("user-a", app.Id, round.Id, 4L * 1024 * 1024, "keep.mp4");
                var remove = MakeRecording("user-a", app.Id, round.Id, 5L * 1024 * 1024, "remove.mp4");
                db.InterviewRecordings.AddRange(keep, remove);
                await db.SaveChangesAsync();

                Assert.NotNull(v.ValidateUserQuota(await GetUsedAsync(db, "user-a"), 2L * 1024 * 1024));

                // Deleting a row (as DeleteInterviewRecording / purge does) frees SizeBytes.
                db.InterviewRecordings.Remove(remove);
                await db.SaveChangesAsync();

                var usedAfter = await GetUsedAsync(db, "user-a");
                Assert.Equal(4L * 1024 * 1024, usedAfter);
                Assert.Null(v.ValidateUserQuota(usedAfter, 5L * 1024 * 1024));
            }
            finally
            {
                if (Directory.Exists(tempDir)) Directory.Delete(tempDir, recursive: true);
            }
        }
    }

    [Fact]
    public async Task PerUserIsolation_OtherUsersUsageDoesNotCountAgainstQuota()
    {
        var (db, tempDir) = await CreateDbAsync();
        await using (db)
        {
            try
            {
                var v = CreateValidator();
                var (appA, roundA) = await SeedAppAsync(db, "alice", "Alpha");
                var (appB, roundB) = await SeedAppAsync(db, "bob", "Beta");

                // Bob fills the entire 10 MB cap for himself.
                db.InterviewRecordings.Add(MakeRecording("bob", appB.Id, roundB.Id, CapBytes, "bob-full.mp4"));
                // Alice has only 1 MB used.
                db.InterviewRecordings.Add(MakeRecording("alice", appA.Id, roundA.Id, 1L * 1024 * 1024, "alice.mp4"));
                await db.SaveChangesAsync();

                var aliceUsed = await GetUsedAsync(db, "alice");
                var bobUsed = await GetUsedAsync(db, "bob");

                Assert.Equal(1L * 1024 * 1024, aliceUsed);
                Assert.Equal(CapBytes, bobUsed);

                // Alice can still upload 8 MB; Bob's full quota must not block her.
                Assert.Null(v.ValidateUserQuota(aliceUsed, 8L * 1024 * 1024));
                Assert.NotNull(v.ValidateUserQuota(bobUsed, 1));

                // Summing without UserId filter would incorrectly combine tenants — prove isolation query.
                var combined = await db.InterviewRecordings.SumAsync(r => (long?)r.SizeBytes) ?? 0L;
                Assert.True(combined > aliceUsed);
                Assert.NotEqual(combined, aliceUsed);
            }
            finally
            {
                if (Directory.Exists(tempDir)) Directory.Delete(tempDir, recursive: true);
            }
        }
    }

    [Fact]
    public void Defaults_Use250MbPerUserWhenUnsetOrNonPositive()
    {
        var unset = new RecordingUploadValidator(Options.Create(new BlobStorageOptions()));
        Assert.Equal(BlobStorageOptions.DefaultMaxRecordingBytesPerUser, unset.MaxRecordingBytesPerUser);
        Assert.Equal("250", unset.MaxRecordingBytesPerUserMegabytesDisplay);

        var zeroed = new RecordingUploadValidator(Options.Create(new BlobStorageOptions
        {
            MaxRecordingBytesPerUser = 0
        }));
        Assert.Equal(BlobStorageOptions.DefaultMaxRecordingBytesPerUser, zeroed.MaxRecordingBytesPerUser);
    }
}
