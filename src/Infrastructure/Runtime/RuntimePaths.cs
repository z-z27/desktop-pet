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
}

