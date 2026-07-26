using DesktopPet.Application.Chat;
using DesktopPet.Application.Windowing;
using DesktopPet.Infrastructure.Chat;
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
            .AddJsonFile("appsettings.Local.json", optional: true, reloadOnChange: false)
            .Build();

        var settings =
            configuration.GetSection(DesktopPetOptions.SectionName).Get<DesktopPetOptions>()
            ?? new DesktopPetOptions();
        ResolvePackagedModelRoot(settings.Live2D, projectDirectory);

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
                .AddSingleton<PetResponseParser>()
                .AddSingleton<IModelProvider, MockProvider>()
                .AddSingleton<ChatService>()
                .AddSingleton<IWindowPlacementStore>(
                    new JsonWindowPlacementStore(
                        RuntimePaths.GetWindowPlacementFilePath()))
                .AddSingleton<IWindowVisibilityController,
                    WindowsWindowVisibilityController>()
                .BuildServiceProvider();

            logger.Information(
                "DesktopPet runtime host initialized with non-sensitive configuration; " +
                "local overrides present: {LocalOverridesPresent}.",
                File.Exists(Path.Combine(projectDirectory, "appsettings.Local.json")));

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

    private static void ResolvePackagedModelRoot(
        Live2DOptions options,
        string configurationDirectory)
    {
        if (
            !options.Enabled ||
            !options.AllowPackagedModelRoot ||
            string.IsNullOrWhiteSpace(options.ModelRoot) ||
            Path.IsPathFullyQualified(options.ModelRoot)
        )
        {
            return;
        }

        try
        {
            options.ModelRoot = Path.GetFullPath(
                options.ModelRoot,
                configurationDirectory);
        }
        catch (Exception exception) when (
            exception is ArgumentException or
            NotSupportedException or
            PathTooLongException)
        {
            // Keep the invalid relative value so the Presentation validator
            // selects the bounded placeholder fallback instead of crashing.
        }
    }
}
