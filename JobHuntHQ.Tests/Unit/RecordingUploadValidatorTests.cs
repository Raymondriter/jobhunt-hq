using JobHuntHQ.Services;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.Options;
using Xunit;

namespace JobHuntHQ.Tests.Unit;

public class RecordingUploadValidatorTests
{
    private static RecordingUploadValidator CreateValidator(
        long maxBytes = 125L * 1024 * 1024,
        long maxBytesPerUser = 250L * 1024 * 1024) =>
        new(Options.Create(new BlobStorageOptions
        {
            MaxRecordingBytes = maxBytes,
            MaxRecordingBytesPerUser = maxBytesPerUser
        }));

    private static IFormFile FakeFile(string name, string contentType, long length)
    {
        var stream = new MemoryStream(new byte[Math.Min(length, 64)]);
        return new FormFile(stream, 0, length, "file", name)
        {
            Headers = new HeaderDictionary(),
            ContentType = contentType
        };
    }

    [Fact]
    public void Rejects_WhenConsentMissing()
    {
        var v = CreateValidator();
        var err = v.Validate(FakeFile("a.mp4", "video/mp4", 1024), consentAccepted: false);
        Assert.NotNull(err);
        Assert.Contains("consent", err, StringComparison.OrdinalIgnoreCase);
        Assert.DoesNotContain("placeholder", err, StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public void Rejects_WrongExtension()
    {
        var v = CreateValidator();
        var err = v.Validate(FakeFile("notes.exe", "application/octet-stream", 1024), consentAccepted: true);
        Assert.NotNull(err);
        Assert.Contains("not supported", err, StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public void Rejects_WrongContentType_EvenWithMp4Extension()
    {
        var v = CreateValidator();
        var err = v.Validate(FakeFile("clip.mp4", "text/plain", 1024), consentAccepted: true);
        Assert.NotNull(err);
        Assert.Contains("not supported", err, StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public void Rejects_NonAllowlistedVideoSubtype()
    {
        var v = CreateValidator();
        // Must not accept arbitrary video/* — only the allowlist (plus octet-stream).
        var err = v.Validate(FakeFile("clip.mp4", "video/x-msvideo", 1024), consentAccepted: true);
        Assert.NotNull(err);
    }

    [Fact]
    public void Rejects_OversizedFile_WithShrinkGuidance()
    {
        var v = CreateValidator(maxBytes: 10 * 1024);
        var err = v.Validate(FakeFile("big.mp4", "video/mp4", 20 * 1024), consentAccepted: true);
        Assert.NotNull(err);
        Assert.Contains("limit", err, StringComparison.OrdinalIgnoreCase);
        Assert.Contains("Shrink", err, StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public void Accepts_ValidMp4UnderCap()
    {
        var v = CreateValidator();
        var err = v.Validate(FakeFile("round1.mp4", "video/mp4", 5 * 1024 * 1024), consentAccepted: true);
        Assert.Null(err);
    }

    [Fact]
    public void Accepts_OctetStream_WithValidExtension()
    {
        var v = CreateValidator();
        var err = v.Validate(FakeFile("call.mov", "application/octet-stream", 2048), consentAccepted: true);
        Assert.Null(err);
    }

    [Theory]
    [InlineData("call.webm", "video/webm")]
    [InlineData("call.mov", "video/quicktime")]
    [InlineData("call.m4a", "audio/mp4")]
    [InlineData("call.wav", "audio/wav")]
    [InlineData("call.mp3", "audio/mpeg")]
    public void Accepts_AllowedRecordingTypes(string fileName, string contentType)
    {
        var v = CreateValidator();
        var err = v.Validate(FakeFile(fileName, contentType, 2048), consentAccepted: true);
        Assert.Null(err);
    }

    [Fact]
    public void SanitizeFileName_StripsPathControlCharsAndCapsLength()
    {
        var nasty = "../evil/\r\nheader: inject\"quote.mp4";
        var clean = RecordingUploadValidator.SanitizeFileName(nasty);
        Assert.DoesNotContain("..", clean);
        Assert.DoesNotContain("/", clean);
        Assert.DoesNotContain("\\", clean);
        Assert.DoesNotContain("\r", clean);
        Assert.DoesNotContain("\n", clean);
        Assert.DoesNotContain("\"", clean);
        Assert.EndsWith(".mp4", clean);
        Assert.True(clean.Length <= RecordingUploadValidator.MaxFileNameLength);
    }

    [Fact]
    public async Task LocalRecordingStorage_RejectsPathTraversal()
    {
        var temp = Path.Combine(Path.GetTempPath(), $"jhq-rec-path-{Guid.NewGuid():N}");
        Directory.CreateDirectory(temp);
        try
        {
            var storage = new LocalRecordingStorageService(temp);
            await using var ms = new MemoryStream([1, 2, 3]);
            await Assert.ThrowsAsync<InvalidOperationException>(() =>
                storage.UploadAsync("../outside.mp4", ms, "video/mp4"));
        }
        finally
        {
            if (Directory.Exists(temp)) Directory.Delete(temp, recursive: true);
        }
    }
}
