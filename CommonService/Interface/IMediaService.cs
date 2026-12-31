using Microsoft.AspNetCore.Http;

namespace CommonService.Interfaces;

/// <summary>
/// Service for uploading/deleting files to MinIO Object Storage.
/// Used commonly for all microservices (ProductService, CustomerService, ...).
/// </summary>
public interface IMediaService
{
    /// <summary>
    /// Upload 1 file to MinIO into the TEMP folder (temp/).
    /// This file will automatically be deleted after 24 hours by the MinIO Lifecycle Policy if not committed.
    /// </summary>
    /// <param name="file">File from multipart/form-data</param>
    /// <param name="folder">Destination subfolder (ignored by default when using temp logic)</param>
    /// <returns>Public URL to access the temporary file (e.g., http://localhost:9000/shop-media/temp/abc.jpg)</returns>
    Task<string> UploadFileAsync(IFormFile file, string? folder = null);

    /// <summary>
    /// Upload multiple files at the same time into the TEMP folder (temp/).
    /// </summary>
    Task<List<string>> UploadMultipleAsync(IList<IFormFile> files, string? folder = null);

    /// <summary>
    /// Confirm file: Copy from the temp folder to the real folder, then delete the temp file.
    /// Call when saving product/customer information successfully.
    /// </summary>
    /// <param name="tempUrl">Temporary URL returned from UploadFileAsync</param>
    /// <param name="targetFolder">Destination folder (e.g., "products", "customers")</param>
    /// <returns>Final URL after commit</returns>
    Task<string> CommitFileAsync(string tempUrl, string targetFolder);

    /// <summary>
    /// Commit multiple files at once (for the list of images).
    /// </summary>
    Task<List<string>> CommitMultipleAsync(IEnumerable<string> tempUrls, string targetFolder);

    /// <summary>
    /// Delete file from MinIO using the full URL.
    /// </summary>
    /// <param name="fileUrl">Full URL of the file (e.g., http://localhost:9000/shop-media/products/abc.jpg)</param>
    Task DeleteFileAsync(string fileUrl);
}
