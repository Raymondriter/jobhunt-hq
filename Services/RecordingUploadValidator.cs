using JobHuntHQ.Models;
using Microsoft.Extensions.Options;

namespace JobHuntHQ.Services;

/// <summary>
/// Shared size/type/consent checks for interview recording uploads so MVC and
/// tests enforce the same rules without duplicating constants.
/// </summary>
public class RecordingUploadValidator
{
    private readonly BlobStorageOptions _options;

    public RecordingUploadValidator(IOptions<BlobStorageOptions> options)
    {
        _options = options.Value;
    }

    public long MaxRecordingBytes =>
        _options.MaxRecordingBytes > 0 ? _options.MaxRecordingBytes : BlobStorageOptions.DefaultMaxRecordingBytes;

    public string MaxRecordingMegabytesDisplay =>
        $"{Math.Round(MaxRecordingBytes / (1024.0 * 1024.0)):0}";

    public string? Validate(IFormFile? file, bool consentAccepted)
    {
        if (!consentAccepted)
        {
            return "Confirm the recording consent checkbox before uploading. (Placeholder wording — JOBHUNT-15.)";
        }

        if (file == null || file.Length == 0)
        {
            return "Choose a recording file to upload.";
        }

        var extension = Path.GetExtension(file.FileName);
        if (string.IsNullOrWhiteSpace(extension) || !InterviewRecording.AllowedExtensions.Contains(extension))
        {
            return $"That file type is not supported. Upload one of: {string.Join(", ", InterviewRecording.AllowedExtensions.OrderBy(x => x))}.";
        }

        var contentType = string.IsNullOrWhiteSpace(file.ContentType) ? "application/octet-stream" : file.ContentType;
        var contentTypeOk = InterviewRecording.AllowedContentTypes.Contains(contentType);
        // Reject clearly wrong types even when the extension looks fine (e.g. .mp4 named text/plain).
        if (!contentTypeOk
            && !contentType.StartsWith("video/", StringComparison.OrdinalIgnoreCase)
            && !contentType.StartsWith("audio/", StringComparison.OrdinalIgnoreCase))
        {
            return $"That file type ({contentType}) is not supported. Shrink and re-export as MP4/WebM/MOV (or M4A/WAV/MP3 for audio) first.";
        }

        if (file.Length > MaxRecordingBytes)
        {
            return $"That recording is over the {MaxRecordingMegabytesDisplay} MB limit. Shrink it first (spike JOBHUNT-8: CRF 28–31 ffmpeg), then upload.";
        }

        return null;
    }

    public static string SanitizeFileName(string fileName)
    {
        var name = Path.GetFileName(fileName);
        foreach (var c in Path.GetInvalidFileNameChars())
        {
            name = name.Replace(c, '_');
        }
        return string.IsNullOrWhiteSpace(name) ? "recording.bin" : name;
    }
}
