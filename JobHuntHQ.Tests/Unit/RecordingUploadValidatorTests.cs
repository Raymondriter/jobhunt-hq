using JobHuntHQ.Services;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.Options;
using Xunit;

namespace JobHuntHQ.Tests.Unit;

public class RecordingUploadValidatorTests
{
    private static RecordingUploadValidator CreateValidator(long maxBytes = 125L * 1024 * 1024) =>
        new(Options.Create(new BlobStorageOptions { MaxRecordingBytes = maxBytes }));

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
}
