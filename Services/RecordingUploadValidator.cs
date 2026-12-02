using System.Text;
using JobHuntHQ.Models;
using Microsoft.Extensions.Options;

namespace JobHuntHQ.Services;

/// <summary>
/// Shared size/type/consent checks for interview recording uploads so MVC and
/// tests enforce the same rules without duplicating constants.
/// </summary>
public class RecordingUploadValidator
{
    public const int MaxFileNameLength = 260;

    private readonly BlobStorageOptions _options;

    public RecordingUploadValidator(IOptions<BlobStorageOptions> options)
    {
        _options = options.Value;
    }

    public long MaxRecordingBytes =>
        _options.MaxRecordingBytes > 0 ? _options.MaxRecordingBytes : BlobStorageOptions.DefaultMaxRecordingBytes;

    public string MaxRecordingMegabytesDisplay =>
        $"{Math.Round(MaxRecordingBytes / (1024.0 * 1024.0)):0}";

    public long MaxRecordingBytesPerUser =>
        _options.MaxRecordingBytesPerUser > 0
            ? _options.MaxRecordingBytesPerUser
            : BlobStorageOptions.DefaultMaxRecordingBytesPerUser;

    public string MaxRecordingBytesPerUserMegabytesDisplay =>
        $"{Math.Round(MaxRecordingBytesPerUser / (1024.0 * 1024.0)):0}";

    /// <summary>Human-readable usage line, e.g. "42.5 of 250 MB used".</summary>
    public string FormatUserUsageDisplay(long usedBytes)
    {
        var usedMb = usedBytes <= 0
            ? "0"
            : $"{Math.Round(usedBytes / (1024.0 * 1024.0), 1):0.#}";
        return $"{usedMb} of {MaxRecordingBytesPerUserMegabytesDisplay} MB used";
    }

    /// <summary>
    /// Rejects an upload that would push the user's total recording storage over
    /// <see cref="MaxRecordingBytesPerUser"/>. Call after per-file validation.
    /// </summary>
    public string? ValidateUserQuota(long usedBytes, long incomingBytes)
    {
        if (usedBytes < 0)
        {
            usedBytes = 0;
        }

        if (incomingBytes <= 0)
        {
            return null;
        }

        if (usedBytes + incomingBytes > MaxRecordingBytesPerUser)
        {
            return $"You've reached your {MaxRecordingBytesPerUserMegabytesDisplay} MB recording storage limit. Delete an older recording to upload a new one.";
        }

        return null;
    }

    public string? Validate(IFormFile? file, bool consentAccepted)
    {
        if (!consentAccepted)
        {
            return "Confirm the recording consent checkbox before uploading.";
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

        var contentType = string.IsNullOrWhiteSpace(file.ContentType) ? "application/octet-stream" : file.ContentType.Trim();
        if (!InterviewRecording.AllowedContentTypes.Contains(contentType))
        {
            return $"That file type ({contentType}) is not supported. Shrink and re-export as MP4/WebM/MOV (or M4A/WAV/MP3 for audio) first.";
        }

        if (file.Length > MaxRecordingBytes)
        {
            return $"That recording is over the {MaxRecordingMegabytesDisplay} MB limit. Shrink it first (spike JOBHUNT-8: CRF 28–31 ffmpeg), then upload.";
        }

        return null;
    }

    /// <summary>
    /// Sanitizes a user-supplied file name for display and Content-Disposition.
    /// Strips path segments, control characters, and caps length.
    /// </summary>
    public static string SanitizeFileName(string fileName)
    {
        var name = Path.GetFileName(fileName.Replace('\\', '/'));
        if (string.IsNullOrWhiteSpace(name))
        {
            return "recording.bin";
        }

        var cleaned = new StringBuilder(name.Length);
        foreach (var c in name)
        {
            if (char.IsControl(c) || c == '"' || c == '\'' || Path.GetInvalidFileNameChars().Contains(c))
            {
                cleaned.Append('_');
            }
            else
            {
                cleaned.Append(c);
            }
        }

        var result = cleaned.ToString().Trim('.', ' ');
        if (string.IsNullOrWhiteSpace(result))
        {
            return "recording.bin";
        }

        if (result.Length > MaxFileNameLength)
        {
            var ext = Path.GetExtension(result);
            var stemLen = Math.Max(1, MaxFileNameLength - ext.Length);
            result = result[..stemLen] + ext;
        }

        return result;
    }
}
