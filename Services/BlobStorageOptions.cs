namespace JobHuntHQ.Services;

/// <summary>
/// Strongly-typed view of the "BlobStorage" configuration section.
/// In production, ServiceUri is set as an App Service app setting; the value
/// committed in appsettings.json is a placeholder.
/// </summary>
public class BlobStorageOptions
{
    public const string SectionName = "BlobStorage";

    /// <summary>Default max size for one interview recording (~125 MB). Spike JOBHUNT-8 landed ~105 MB at CRF 28.</summary>
    public const long DefaultMaxRecordingBytes = 125L * 1024 * 1024;

    /// <summary>Default max total interview recording storage per user (~250 MB).</summary>
    public const long DefaultMaxRecordingBytesPerUser = 250L * 1024 * 1024;

    /// <summary>HTTP request ceiling for recording uploads (max file + multipart overhead).</summary>
    public const long MaxRecordingRequestBytes = DefaultMaxRecordingBytes + (5L * 1024 * 1024);

    public string ServiceUri { get; set; } = string.Empty;

    public string ContainerName { get; set; } = "resumes";

    /// <summary>Private container for M6 interview recordings (separate from resume PDFs).</summary>
    public string RecordingsContainerName { get; set; } = "recordings";

    /// <summary>
    /// Max bytes accepted for a single interview recording upload. Configurable;
    /// default is <see cref="DefaultMaxRecordingBytes"/> (125 MB).
    /// </summary>
    public long MaxRecordingBytes { get; set; } = DefaultMaxRecordingBytes;

    /// <summary>
    /// Max total bytes of interview recordings a single user may store (sum of
    /// <c>InterviewRecording.SizeBytes</c>). Configurable; default is
    /// <see cref="DefaultMaxRecordingBytesPerUser"/> (250 MB).
    /// </summary>
    public long MaxRecordingBytesPerUser { get; set; } = DefaultMaxRecordingBytesPerUser;

    /// <summary>
    /// Optional local directory path for Development environments without Azure Blob access
    /// (resume PDFs). In production this is null/empty and Azure Blob Storage is used exclusively.
    /// </summary>
    public string? LocalFolder { get; set; }

    /// <summary>
    /// Optional local directory for Development interview recordings. When empty but
    /// <see cref="LocalFolder"/> is set, defaults to a sibling <c>recordings</c> folder.
    /// </summary>
    public string? LocalRecordingsFolder { get; set; }
}
