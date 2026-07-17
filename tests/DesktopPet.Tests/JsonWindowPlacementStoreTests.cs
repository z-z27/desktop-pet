using DesktopPet.Application.Windowing;
using DesktopPet.Infrastructure.Windowing;
using Xunit;

namespace DesktopPet.Tests;

public sealed class JsonWindowPlacementStoreTests
{
    [Fact]
    public void SaveAndLoadRoundTripUsesNonSensitiveJson()
    {
        var temporaryDirectory = CreateTemporaryDirectory();

        try
        {
            var filePath = Path.Combine(temporaryDirectory, "window-placement.json");
            var store = new JsonWindowPlacementStore(filePath);
            var state = new WindowPlacementState(
                WindowPlacementState.CurrentVersion,
                "0,0:1920x1080",
                0,
                0.25,
                0.75);

            store.Save(state);
            var loaded = store.Load();
            var json = File.ReadAllText(filePath);

            Assert.Equal(state, loaded);
            Assert.Contains("\"displayId\"", json);
            Assert.DoesNotContain("apiKey", json, StringComparison.OrdinalIgnoreCase);
            Assert.False(File.Exists(filePath + ".tmp"));
        }
        finally
        {
            Directory.Delete(temporaryDirectory, recursive: true);
        }
    }

    [Fact]
    public void InvalidJsonReturnsNoPlacementInsteadOfCrashingStartup()
    {
        var temporaryDirectory = CreateTemporaryDirectory();

        try
        {
            var filePath = Path.Combine(temporaryDirectory, "window-placement.json");
            File.WriteAllText(filePath, "{ not valid json");
            var store = new JsonWindowPlacementStore(filePath);

            Assert.Null(store.Load());
        }
        finally
        {
            Directory.Delete(temporaryDirectory, recursive: true);
        }
    }

    private static string CreateTemporaryDirectory()
    {
        var path = Path.Combine(
            Path.GetTempPath(),
            "DesktopPet.Tests",
            Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(path);
        return path;
    }
}
