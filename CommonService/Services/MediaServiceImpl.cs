using CommonService.Interfaces;
using CommonService.Models;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using Minio;
using Minio.DataModel.Args;

namespace CommonService.Services;

/// <summary>
/// Implementation of IMediaService — upload/commit/delete files to MinIO.
///
/// Garbage collection strategy (Orphan Cleanup):
///   1. All uploaded files go into the "temp/" directory first.
///   2. MinIO Lifecycle Policy automatically deletes "temp/" after 24 hours.
///   3. When saving an entity to the DB (Product/Customer), call CommitFileAsync()
///      to copy the file from temp/ to the actual folder (products/ or customers/).
///   => Orphaned files (user uploads but does not submit) are automatically cleaned by MinIO after 24 hours.
/// </summary>
public class MediaServiceImpl : IMediaService
{
    private const string TempFolder = "temp";

    private readonly IMinioClient _minioClient;
    private readonly MinioSettings _settings;
    private readonly ILogger<MediaServiceImpl> _logger;

    public MediaServiceImpl(
        IMinioClient minioClient,
        IOptions<MinioSettings> settings,
        ILogger<MediaServiceImpl> logger)
    {
        _minioClient = minioClient;
        _settings = settings.Value;
        _logger = logger;
    }

    // =====================================================================
    // Upload to temp/
    // =====================================================================

    /// <summary>
    /// Upload file to the "temp/" folder — it will be automatically deleted by MinIO Lifecycle after 24 hours if not committed.
    /// The <paramref name="folder"/> parameter is ignored — always uploads to temp/.
    /// </summary>
    public async Task<string> UploadFileAsync(IFormFile file, string? folder = null)
    {
        await EnsureBucketExistsAsync(_settings.BucketName);

       // Always save to temp/ regardless of what folder the caller provides
        var objectName = BuildObjectName(file.FileName, TempFolder);

        using var stream = file.OpenReadStream();

        var putArgs = new PutObjectArgs()
            .WithBucket(_settings.BucketName)
            .WithObject(objectName)
            .WithStreamData(stream)
            .WithObjectSize(stream.Length)
            .WithContentType(file.ContentType);

        await _minioClient.PutObjectAsync(putArgs);
        _logger.LogDebug("[Media] Uploaded temp file: {ObjectName}", objectName);

        return BuildPublicUrl(objectName);
    }

    /// <summary>Upload multiple files to temp/ at the same time.</summary>
    public async Task<List<string>> UploadMultipleAsync(IList<IFormFile> files, string? folder = null)
    {
        var tasks = files.Select(f => UploadFileAsync(f, folder));
        var urls = await Task.WhenAll(tasks);
        return [.. urls];
    }

    // =====================================================================
    // Commit: temp/ → actual folder
    // =====================================================================

    /// <summary>
    /// Copy file from temp/ to <paramref name="targetFolder"/>, delete the temp version.
    /// Returns the new URL to save in the DB.
    ///
    /// If the URL is not temp (e.g., an old image has been committed) → return the original URL to
    /// support the case where the user updates without changing the image.
    /// </summary>
    public async Task<string> CommitFileAsync(string tempUrl, string targetFolder)
    {
        if (string.IsNullOrWhiteSpace(tempUrl)) return tempUrl;

        var tempKey = ExtractObjectKey(tempUrl);

        // If it's not a temp file → return as is (old image, no need to commit)
        if (!tempKey.StartsWith($"{TempFolder}/", StringComparison.OrdinalIgnoreCase))
            return tempUrl;

        // Create a new name in the real folder (keep the extension/guid from temp)
        var fileName = Path.GetFileName(tempKey);
        var targetKey = $"{targetFolder.Trim('/')}/{fileName}";

        // Copy temp → target (MinIO copy within the same bucket, does not consume bandwidth)
        var copyArgs = new CopyObjectArgs()
            .WithBucket(_settings.BucketName)
            .WithObject(targetKey)
            .WithCopyObjectSource(new CopySourceObjectArgs()
                .WithBucket(_settings.BucketName)
                .WithObject(tempKey));

        await _minioClient.CopyObjectAsync(copyArgs);

       // Delete the temp file immediately after a successful copy
        await _minioClient.RemoveObjectAsync(
            new RemoveObjectArgs()
                .WithBucket(_settings.BucketName)
                .WithObject(tempKey));

        _logger.LogInformation("[Media] Committed: {TempKey} → {TargetKey}", tempKey, targetKey);

        return BuildPublicUrl(targetKey);
    }

   /// <summary>Commit multiple temp files at once (used for imageUrls).</summary>
    public async Task<List<string>> CommitMultipleAsync(IEnumerable<string> tempUrls, string targetFolder)
    {
        var tasks = tempUrls.Select(url => CommitFileAsync(url, targetFolder));
        var results = await Task.WhenAll(tasks);
        return [.. results];
    }

    // =====================================================================
    // Delete file by URL
    // =====================================================================

    public async Task DeleteFileAsync(string fileUrl)
    {
        if (string.IsNullOrWhiteSpace(fileUrl)) return;

        var objectName = ExtractObjectKey(fileUrl);
        if (string.IsNullOrEmpty(objectName)) return;

        await _minioClient.RemoveObjectAsync(
            new RemoveObjectArgs()
                .WithBucket(_settings.BucketName)
                .WithObject(objectName));

        _logger.LogDebug("[Media] Deleted: {ObjectName}", objectName);
    }

    // =====================================================================
    // HELPERS
    // =====================================================================

    /// <summary>Create a unique object name: {folder}/{guid}{ext}</summary>
    private static string BuildObjectName(string originalFileName, string folder)
    {
        var ext = Path.GetExtension(originalFileName);
        var safeName = $"{Guid.NewGuid():N}{ext}";
        return $"{folder.Trim('/')}/{safeName}";
    }

    /// <summary>Create a public URL pointing to MinIO: http(s)://{endpoint}/{bucket}/{objectKey}</summary>
    private string BuildPublicUrl(string objectKey)
    {
        var endpoint = string.IsNullOrWhiteSpace(_settings.PublicEndpoint)
            ? $"{(_settings.UseSSL ? "https" : "http")}://{_settings.Endpoint}"
            : _settings.PublicEndpoint.Contains("://")
                ? _settings.PublicEndpoint
                : $"{(_settings.UseSSL ? "https" : "http")}://{_settings.PublicEndpoint}";

        return $"{endpoint.TrimEnd('/')}/{_settings.BucketName}/{objectKey.TrimStart('/')}";
    }

    /// <summary>Get the object key (path on MinIO) from the public URL.</summary>
    private string ExtractObjectKey(string fileUrl)
    {
        if (!Uri.TryCreate(fileUrl, UriKind.Absolute, out var uri))
            return string.Empty;

        if (uri.Scheme != Uri.UriSchemeHttp &&
            uri.Scheme != Uri.UriSchemeHttps)
            return string.Empty;

        var defaultScheme = _settings.UseSSL ? "https" : "http";

        var allowedAuthorities = new[]
        {
            _settings.PublicEndpoint,
            _settings.Endpoint
        }
        .Where(endpoint => !string.IsNullOrWhiteSpace(endpoint))
        .Select(endpoint =>
        {
            var normalizedEndpoint = endpoint.Contains("://")
                ? endpoint
                : $"{defaultScheme}://{endpoint.Trim('/')}";

            return Uri.TryCreate(
                normalizedEndpoint,
                UriKind.Absolute,
                out var endpointUri)
                    ? endpointUri.Authority
                    : string.Empty;
        })
        .Where(authority => !string.IsNullOrWhiteSpace(authority));

        if (!allowedAuthorities.Any(authority =>
            string.Equals(
                uri.Authority,
                authority,
                StringComparison.OrdinalIgnoreCase)))
            return string.Empty;

        var expectedPrefix = $"/{_settings.BucketName}/";

        if (!uri.AbsolutePath.StartsWith(
            expectedPrefix,
            StringComparison.Ordinal))
            return string.Empty;

        return Uri.UnescapeDataString(
            uri.AbsolutePath[expectedPrefix.Length..]);
    }

    /// <summary>
    /// Check if the bucket exists, if not, create a new one, set public-read policy, and
    /// configure MinIO Lifecycle to automatically delete the temp/ folder after 24 hours.
    /// </summary>
    private async Task EnsureBucketExistsAsync(string bucketName)
    {
        var existsArgs = new BucketExistsArgs().WithBucket(bucketName);
        bool found = await _minioClient.BucketExistsAsync(existsArgs);

        if (!found)
        {
            await _minioClient.MakeBucketAsync(new MakeBucketArgs().WithBucket(bucketName));

            string policyJson = $@"{{
                ""Version"": ""2012-10-17"",
                ""Statement"": [{{
                    ""Action"": [""s3:GetObject""],
                    ""Effect"": ""Allow"",
                    ""Principal"": {{""AWS"": [""*""]}},
                    ""Resource"": [""arn:aws:s3:::{bucketName}/*""]
                }}]
            }}";

            await _minioClient.SetPolicyAsync(
                new SetPolicyArgs().WithBucket(bucketName).WithPolicy(policyJson));

            _logger.LogInformation("[Media] Created bucket '{BucketName}' with public-read policy.", bucketName);
        }

        // Set up Lifecycle to delete temp/ after 24 hours (idempotent — can be called multiple times)
        await SetTempLifecyclePolicyAsync(bucketName);
    }

    /// <summary>
    /// Set MinIO Lifecycle Policy: automatically delete all objects in the "temp/" folder after 1 day.
    /// Use the Minio SDK Object Model instead of an XML string.
    /// </summary>
    private async Task SetTempLifecyclePolicyAsync(string bucketName)
    {
        try
        {
            var rule = new Minio.DataModel.ILM.LifecycleRule
            {
                ID = "delete-temp-after-24h",
                Status = "Enabled",
                Filter = new Minio.DataModel.ILM.RuleFilter { Prefix = "temp/" },
                Expiration = new Minio.DataModel.ILM.Expiration { Days = 1 }
            };

            var rules = new List<Minio.DataModel.ILM.LifecycleRule> { rule };
            var config = new Minio.DataModel.ILM.LifecycleConfiguration(rules);

            var args = new SetBucketLifecycleArgs()
                .WithBucket(bucketName)
                .WithLifecycleConfiguration(config);

            await _minioClient.SetBucketLifecycleAsync(args);
            _logger.LogDebug("[Media] Lifecycle policy set: temp/ expires after 1 day in bucket '{Bucket}'.", bucketName);
        }
        catch (Exception ex)
        {
            // Do not throw — lifecycle is just an optimization, it does not affect the main flow
            _logger.LogWarning(ex, "[Media] Could not set lifecycle policy on bucket '{Bucket}'. Temp files won't auto-expire.", bucketName);
        }
    }
}
