using DesktopPet.Application.Windowing;
using DesktopPet.Infrastructure.Configuration;
using DesktopPet.Infrastructure.Windowing;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Serilog;
using Serilog.Events;

namespace DesktopPet.Infrastructure.Runtime;

public static class RuntimeBootstrap
{
    public static RuntimeHost Create(string projectDirectory)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(projectDirectory);

        var configuration = new ConfigurationBuilder()
            .SetBasePath(projectDirectory)
            .AddJsonFile("appsettings.json", optional: true, reloadOnChange: false)
            .Build();

        var settings =
            configuration.GetSection(DesktopPetOptions.SectionName).Get<DesktopPetOptions>()
            ?? new DesktopPetOptions();

        var logDirectory = RuntimePaths.GetLogDirectory();
        Directory.CreateDirectory(logDirectory);
        var configurationDirectory = RuntimePaths.GetConfigurationDirectory();
        Directory.CreateDirectory(configurationDirectory);

        var retainedFileCountLimit = Math.Clamp(
            settings.Logging.RetainedFileCountLimit,
            1,
            31);
        var fileSizeLimitBytes = Math.Max(
            settings.Logging.FileSizeLimitBytes,
            1024 * 1024);

        var logger = new LoggerConfiguration()
            .MinimumLevel.Is(ParseLogLevel(settings.Logging.MinimumLevel))
            .WriteTo.File(
                Path.Combine(logDirectory, "desktop-pet-.log"),
                rollingInterval: RollingInterval.Day,
                retainedFileCountLimit: retainedFileCountLimit,
                fileSizeLimitBytes: fileSizeLimitBytes,
                rollOnFileSizeLimit: true,
                shared: true)
            .CreateLogger();

        try
        {
            var services = new ServiceCollection()
                .AddSingleton<IConfiguration>(configuration)
                .AddSingleton(settings)
                .AddSingleton<ILogger>(logger)
                .AddSingleton<IWindowPlacementStore>(
                    new JsonWindowPlacementStore(
                        RuntimePaths.GetWindowPlacementFilePath()))
                .AddSingleton<IWindowVisibilityController,
                    WindowsWindowVisibilityController>()
                .BuildServiceProvider();

            logger.Information(
                "DesktopPet runtime host initialized with non-sensitive M1 configuration.");

            return new RuntimeHost(configuration, settings, logger, services);
        }
        catch
        {
            logger.Dispose();
            throw;
        }
    }

    private static LogEventLevel ParseLogLevel(string configuredLevel)
    {
        return Enum.TryParse<LogEventLevel>(
            configuredLevel,
            ignoreCase: true,
            out var parsedLevel)
            ? parsedLevel
            : LogEventLevel.Information;
    }
}
