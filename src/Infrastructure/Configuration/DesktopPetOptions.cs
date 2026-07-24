namespace DesktopPet.Infrastructure.Configuration;

public sealed class DesktopPetOptions
{
    public const string SectionName = "DesktopPet";

    public LoggingOptions Logging { get; set; } = new();

    public Live2DOptions Live2D { get; set; } = new();
}

public sealed class LoggingOptions
{
    public string MinimumLevel { get; set; } = "Information";

    public int RetainedFileCountLimit { get; set; } = 7;

    public long FileSizeLimitBytes { get; set; } = 10 * 1024 * 1024;
}

public sealed class Live2DOptions
{
    public bool Enabled { get; set; }

    public bool AllowPackagedModelRoot { get; set; }

    public string ModelRoot { get; set; } = string.Empty;

    public string ManifestFile { get; set; } = string.Empty;

    public int DisplayHeight { get; set; }

    public int MaskViewportSize { get; set; } = 512;
}
