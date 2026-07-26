namespace DesktopPet.Infrastructure.Runtime;

public static class RuntimePaths
{
    public static string GetApplicationDataDirectory()
    {
        var localApplicationData =
            Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData);

        if (string.IsNullOrWhiteSpace(localApplicationData))
        {
            throw new InvalidOperationException(
                "Windows did not provide a LocalApplicationData directory.");
        }

        return Path.Combine(localApplicationData, "DesktopPet");
    }

    public static string GetLogDirectory()
    {
        return Path.Combine(GetApplicationDataDirectory(), "logs");
    }

    public static string GetConfigurationDirectory()
    {
        return Path.Combine(GetApplicationDataDirectory(), "config");
    }

    public static string GetWindowPlacementFilePath()
    {
        return Path.Combine(GetConfigurationDirectory(), "window-placement.json");
    }

    public static string GetProviderSettingsFilePath()
    {
        return Path.Combine(
            GetConfigurationDirectory(),
            "provider-settings.json");
    }
}
