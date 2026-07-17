namespace DesktopPet.Infrastructure.Configuration;

public sealed class DesktopPetOptions
{
    public const string SectionName = "DesktopPet";

    public LoggingOptions Logging { get; set; } = new();
}

public sealed class LoggingOptions
{
    public string MinimumLevel { get; set; } = "Information";

    public int RetainedFileCountLimit { get; set; } = 7;

    public long FileSizeLimitBytes { get; set; } = 10 * 1024 * 1024;
}

