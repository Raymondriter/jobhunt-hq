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
    /// required for every upload; wording is a clearly marked placeholder until
    /// JOBHUNT-15 finalizes the legal copy.
    /// </summary>
    public DateTime ConsentAcceptedUtc { get; set; }

    /// <summary>Stable key for the consent wording shown at upload time (placeholder version).</summary>
    [Required]
    [StringLength(40)]
    public string ConsentTextVersion { get; set; } = ConsentVersions.PlaceholderV1;

    public DateTime CreatedUtc { get; set; }

    /// <summary>Placeholder consent versions — final wording is Raymond's call (JOBHUNT-15).</summary>
    public static class ConsentVersions
    {
        public const string PlaceholderV1 = "placeholder-v1";

        /// <summary>
        /// PLACEHOLDER CONSENT TEXT (JOBHUNT-15) — not final legal wording.
        /// Shown next to the upload checkbox until Raymond supplies the real copy.
        /// </summary>
        public const string PlaceholderV1Text =
            "[PLACEHOLDER — JOBHUNT-15] I confirm this recording is of my own interview, " +
            "I have permission to store it privately in JobHunt HQ for my personal interview " +
            "prep and debrief, and I understand it will be deleted when I remove it or close my account.";
    }

    /// <summary>Allowed recording extensions (lowercase, with leading dot).</summary>
    public static readonly HashSet<string> AllowedExtensions = new(StringComparer.OrdinalIgnoreCase)
    {
        ".mp4", ".webm", ".mov", ".m4a", ".wav", ".mp3"
    };

    /// <summary>Allowed content types for uploaded recordings.</summary>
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
        "application/octet-stream" // some browsers send this for .mov/.m4a; we still require a valid extension
    };
}
