using Microsoft.Extensions.Hosting;
using Serilog;
using Serilog.Events;
using Serilog.Formatting.Json;

namespace CommonService.Extensions;

public static class NexoraLoggingExtensions
{
    public static IHostBuilder UseNexoraLogging(this IHostBuilder hostBuilder, string serviceName)
    {
        return hostBuilder.UseSerilog((_, _, logger) =>
        {
            logger
                .MinimumLevel.Information()
                .MinimumLevel.Override("Microsoft", LogEventLevel.Warning)
                .MinimumLevel.Override("Microsoft.Hosting.Lifetime", LogEventLevel.Information)
                .Enrich.FromLogContext()
                .Enrich.WithProperty("Service", serviceName)
                .WriteTo.Console(new JsonFormatter(renderMessage: true));

            if (!OperatingSystem.IsWindows())
            {
                return;
            }

            var logRoot = Environment.GetEnvironmentVariable("NEXORA_WINDOWS_LOG_DIR");
            if (string.IsNullOrWhiteSpace(logRoot))
            {
                logRoot = Path.Combine(
                    Environment.GetFolderPath(Environment.SpecialFolder.CommonApplicationData),
                    "Nexora",
                    "logs");
            }

            var serviceLogDirectory = Path.Combine(logRoot, serviceName);
            Directory.CreateDirectory(serviceLogDirectory);
            logger.WriteTo.File(
                new JsonFormatter(renderMessage: true),
                Path.Combine(serviceLogDirectory, "service-.log"),
                rollingInterval: RollingInterval.Day,
                retainedFileCountLimit: 14,
                retainedFileTimeLimit: TimeSpan.FromDays(7),
                fileSizeLimitBytes: 10 * 1024 * 1024,
                rollOnFileSizeLimit: true,
                shared: true,
                flushToDiskInterval: TimeSpan.FromSeconds(1));
        });
    }
}
