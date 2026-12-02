namespace CommonService.Models;

/// <summary>
/// MinIO connection configuration — read from the "MinioSettings" section in appsettings.json
/// </summary>
public class MinioSettings
{
    public string Endpoint { get; set; } = string.Empty;
    public string PublicEndpoint { get; set; } = string.Empty;
    public string AccessKey { get; set; } = string.Empty;
    public string SecretKey { get; set; } = string.Empty;

    /// <summary>Default bucket name (e.g., "shop-media")</summary>
    public string BucketName { get; set; } = "shop-media";

    public bool UseSSL { get; set; } = false;
}
