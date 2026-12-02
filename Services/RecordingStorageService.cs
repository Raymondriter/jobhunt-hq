using Azure;
using Azure.Storage.Blobs;
using Azure.Storage.Blobs.Models;
using Microsoft.Extensions.Options;

namespace JobHuntHQ.Services;

/// <summary>
/// Thin wrapper over Azure Blob Storage for interview recording files (M6 Interview Vault).
/// Controllers never touch the Blob SDK directly. All access goes through the app's
/// managed identity (see Program.cs) — no storage keys. Uses a private
/// <c>recordings</c> container, separate from resume PDFs.
/// </summary>
public interface IRecordingStorageService
{
    /// <summary>Uploads (or overwrites) the blob with the given name.</summary>
    Task UploadAsync(string blobName, Stream content, string contentType, CancellationToken cancellationToken = default);

    /// <summary>Opens a read stream for the blob, or null when it does not exist.</summary>
    Task<Stream?> DownloadAsync(string blobName, CancellationToken cancellationToken = default);

    /// <summary>Deletes the blob when present; a missing blob is not an error.</summary>
    Task DeleteAsync(string blobName, CancellationToken cancellationToken = default);
}

public class RecordingStorageService : IRecordingStorageService
{
    private readonly BlobServiceClient _blobServiceClient;
    private readonly BlobStorageOptions _options;

    public RecordingStorageService(BlobServiceClient blobServiceClient, IOptions<BlobStorageOptions> options)
    {
        _blobServiceClient = blobServiceClient;
        _options = options.Value;
    }

    private BlobContainerClient Container =>
        _blobServiceClient.GetBlobContainerClient(_options.RecordingsContainerName);

    public async Task UploadAsync(string blobName, Stream content, string contentType, CancellationToken cancellationToken = default)
    {
        var container = Container;
        // Private container (no public access) — files are only ever served
        // back through this app after an ownership check. Create lazily so we
        // do not require a separate Azure portal step when the MI has rights.
        try
        {
            await container.CreateIfNotExistsAsync(PublicAccessType.None, cancellationToken: cancellationToken);
        }
        catch (RequestFailedException ex) when (ex.Status is 403 or 404 or 409)
        {
            // 403: MI cannot create containers — fall through and try the upload
            // (container may already exist). 404/409: rare account/container races.
            // If the container is truly missing, UploadAsync below surfaces a clear error.
        }

        var blob = container.GetBlobClient(blobName);
        await blob.UploadAsync(content, new BlobUploadOptions
        {
            HttpHeaders = new BlobHttpHeaders { ContentType = contentType }
        }, cancellationToken);
    }

    public async Task<Stream?> DownloadAsync(string blobName, CancellationToken cancellationToken = default)
    {
        var blob = Container.GetBlobClient(blobName);
        try
        {
            if (!await blob.ExistsAsync(cancellationToken))
            {
                return null;
            }

            var download = await blob.DownloadStreamingAsync(cancellationToken: cancellationToken);
            return download.Value.Content;
        }
        catch (RequestFailedException ex) when (ex.Status is 404)
        {
            // Container or blob missing — treat as not found for the caller.
            return null;
        }
    }

    public async Task DeleteAsync(string blobName, CancellationToken cancellationToken = default)
    {
        try
        {
            await Container.GetBlobClient(blobName)
                .DeleteIfExistsAsync(DeleteSnapshotsOption.IncludeSnapshots, cancellationToken: cancellationToken);
        }
        catch (RequestFailedException ex) when (ex.Status is 404)
        {
            // Container missing — nothing to delete.
        }
    }
}

/// <summary>
/// Local filesystem implementation of <see cref="IRecordingStorageService"/> used only in
/// Development when <see cref="BlobStorageOptions.LocalRecordingsFolder"/> is configured.
/// </summary>
public class LocalRecordingStorageService : IRecordingStorageService
{
    private readonly string _rootFolder;

    public LocalRecordingStorageService(string rootFolder)
    {
        // Trailing separator prevents "/recordings" matching "/recordings-evil/...".
        var full = Path.GetFullPath(rootFolder);
        _rootFolder = full.EndsWith(Path.DirectorySeparatorChar)
            ? full
            : full + Path.DirectorySeparatorChar;
    }

    private string ResolveSafePath(string blobName)
    {
        if (string.IsNullOrWhiteSpace(blobName)
            || blobName.Contains("..", StringComparison.Ordinal)
            || blobName.Contains(':')
            || blobName.StartsWith('/')
            || blobName.StartsWith('\\'))
        {
            throw new InvalidOperationException("Invalid blob path.");
        }

        var normalized = blobName.Replace('\\', '/').TrimStart('/');
        if (normalized.Split('/', StringSplitOptions.RemoveEmptyEntries).Any(s => s is "." or ".."))
        {
            throw new InvalidOperationException("Invalid blob path.");
        }

        var fullPath = Path.GetFullPath(Path.Combine(_rootFolder, normalized));
        if (!fullPath.StartsWith(_rootFolder, StringComparison.Ordinal))
        {
            throw new InvalidOperationException("Invalid blob path.");
        }
        return fullPath;
    }

    public async Task UploadAsync(string blobName, Stream content, string contentType, CancellationToken cancellationToken = default)
    {
        var path = ResolveSafePath(blobName);
        Directory.CreateDirectory(Path.GetDirectoryName(path)!);
        await using var fileStream = new FileStream(path, FileMode.Create, FileAccess.Write, FileShare.None);
        await content.CopyToAsync(fileStream, cancellationToken);
    }

    public Task<Stream?> DownloadAsync(string blobName, CancellationToken cancellationToken = default)
    {
        var path = ResolveSafePath(blobName);
        if (!File.Exists(path))
        {
            return Task.FromResult<Stream?>(null);
        }
        Stream stream = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.Read);
        return Task.FromResult<Stream?>(stream);
    }

    public Task DeleteAsync(string blobName, CancellationToken cancellationToken = default)
    {
        var path = ResolveSafePath(blobName);
        if (File.Exists(path))
        {
            File.Delete(path);
        }
        return Task.CompletedTask;
    }
}
