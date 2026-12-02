using System.ComponentModel.DataAnnotations;

namespace JobHuntHQ.Models;

/// <summary>
/// An interview recording uploaded by the candidate and attached to one of their
/// applications and a specific interview round (M6 Interview Vault). The file
/// itself lives in a private Azure Blob Storage container and is only ever
/// served through this app after an ownership check — never via a public URL.
/// </summary>
public class InterviewRecording
{
    public int Id { get; set; }

    /// <summary>Owner (ASP.NET Core Identity user id). Set server-side, never bound from a form.</summary>
    [Required]
    public string UserId { get; set; } = string.Empty;

    public int JobApplicationId { get; set; }

    public JobApplication? JobApplication { get; set; }

    public int InterviewRoundId { get; set; }

    public InterviewRound? InterviewRound { get; set; }

    /// <summary>Original file name of the uploaded recording (for display and download).</summary>
    [Required]
    [StringLength(260)]
    public string FileName { get; set; } = string.Empty;

    /// <summary>Blob name inside the recordings container: "{userId}/{applicationId}/{roundId}/{guid}{ext}".</summary>
    [Required]
    [StringLength(400)]
    public string BlobName { get; set; } = string.Empty;

    [Required]
    [StringLength(100)]
    public string ContentType { get; set; } = string.Empty;

    public long SizeBytes { get; set; }

    /// <summary>
    /// UTC timestamp when the user checked the upload consent box. Consent is
    /// required for every upload.
    /// </summary>
    public DateTime ConsentAcceptedUtc { get; set; }

    /// <summary>Stable key for the consent wording shown at upload time.</summary>
    [Required]
    [StringLength(40)]
    public string ConsentTextVersion { get; set; } = ConsentVersions.V1;

    public DateTime CreatedUtc { get; set; }

    /// <summary>Consent wording versions shown at upload (store the key with each recording).</summary>
    public static class ConsentVersions
    {
        public const string V1 = "v1";

        /// <summary>Final consent copy approved by Raymond (JOBHUNT-15).</summary>
        public const string V1Text =
            "I confirm I'm allowed to record this interview (I told the other participants or my local law permits it), " +
            "and I understand this recording is stored privately for my own use. I can delete it anytime, " +
            "and it's never used to train AI.";
    }

    /// <summary>Allowed recording extensions (lowercase, with leading dot).</summary>
    public static readonly HashSet<string> AllowedExtensions = new(StringComparer.OrdinalIgnoreCase)
    {
        ".mp4", ".webm", ".mov", ".m4a", ".wav", ".mp3"
    };

    /// <summary>
    /// Allowed client-reported content types. <c>application/octet-stream</c> is accepted
    /// only with a valid extension; the stored Content-Type is always canonicalized from the extension.
    /// </summary>
    public static readonly HashSet<string> AllowedContentTypes = new(StringComparer.OrdinalIgnoreCase)
    {
        "video/mp4",
        "video/webm",
        "video/quicktime",
        "audio/mp4",
        "audio/x-m4a",
        "audio/m4a",
        "audio/wav",
        "audio/x-wav",
        "audio/wave",
        "audio/mpeg",
        "audio/mp3",
        "application/octet-stream"
    };

    /// <summary>Maps a validated extension to the Content-Type we store and serve (never trust the client).</summary>
    public static string CanonicalContentType(string extension) =>
        extension.ToLowerInvariant() switch
        {
            ".mp4" => "video/mp4",
            ".webm" => "video/webm",
            ".mov" => "video/quicktime",
            ".m4a" => "audio/mp4",
            ".wav" => "audio/wav",
            ".mp3" => "audio/mpeg",
            _ => "application/octet-stream"
        };
}
