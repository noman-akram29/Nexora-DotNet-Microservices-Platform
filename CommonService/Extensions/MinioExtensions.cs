using CommonService.Interfaces;
using CommonService.Models;
using CommonService.Services;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Minio;

namespace CommonService.Extensions;

/// <summary>
/// Extension method to register MinIO + IMediaService into DI.
/// Used commonly for any microservice that needs file upload.
///
/// Usage in the service's Program.cs:
///   builder.Services.AddCommonMediaService(builder.Configuration);
/// </summary>
public static class MinioExtensions
{
    public static IServiceCollection AddCommonMediaService(
        this IServiceCollection services,
        IConfiguration configuration)
    {
        // Bind config section "MinioSettings" → MinioSettings class
        services.Configure<MinioSettings>(
            configuration.GetSection("MinioSettings"));

        var settings = configuration.GetSection("MinioSettings").Get<MinioSettings>()
            ?? throw new InvalidOperationException(
                "The 'MinioSettings' section is missing from appsettings.json. " +
                "Please configure Endpoint, AccessKey, SecretKey, and BucketName.");

        // Register IMinioClient
        services.AddMinio(configureClient => configureClient
            .WithEndpoint(settings.Endpoint)
            .WithCredentials(settings.AccessKey, settings.SecretKey)
            .WithSSL(settings.UseSSL)
            .Build());

        // Register IMediaService
        services.AddScoped<IMediaService, MediaServiceImpl>();

        return services;
    }
}
