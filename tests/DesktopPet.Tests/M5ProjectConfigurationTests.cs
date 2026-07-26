using System.Text;
using System.Text.Json;
using DesktopPet.Application.Chat;
using DesktopPet.Infrastructure.Chat;
using DesktopPet.Infrastructure.Runtime;
using Microsoft.Extensions.DependencyInjection;
using Xunit;

namespace DesktopPet.Tests;

public sealed class M5ProjectConfigurationTests
{
    [Fact]
    public void ProviderSettingsSchemaAndDecisionDocumentsExist()
    {
        var schemaPath = Path.Combine(
            RepositoryRoot,
            "schemas",
            "provider-settings.schema.json");
        using var schema = JsonDocument.Parse(
            File.ReadAllText(schemaPath));
        var properties =
            schema.RootElement.GetProperty("properties");

        Assert.Equal(
            1,
            properties
                .GetProperty("schemaVersion")
                .GetProperty("const")
                .GetInt32());
        Assert.False(properties.TryGetProperty("apiKey", out _));
        Assert.True(
            File.Exists(
                Path.Combine(
                    RepositoryRoot,
                    "docs",
                    "m5-implementation-plan.md")));
        Assert.True(
            File.Exists(
                Path.Combine(
                    RepositoryRoot,
                    "docs",
                    "decisions",
                    "ADR-009-m5-provider-routing-and-credentials.md")));
        Assert.True(
            File.Exists(
                Path.Combine(
                    RepositoryRoot,
                    "docs",
                    "windows-11-m5-ai-provider-acceptance.md")));
    }

    [Fact]
    public void ApplicationProviderBoundaryHasNoFrameworkOrSystemDependency()
    {
        var sources = ReadDirectorySources(
            "src",
            "Application",
            "Chat");

        Assert.DoesNotContain("Godot", sources);
        Assert.DoesNotContain("HttpClient", sources);
        Assert.DoesNotContain("DllImport", sources);
        Assert.DoesNotContain("Credential Manager", sources);
        Assert.DoesNotContain("Serilog", sources);
        Assert.DoesNotContain("Sqlite", sources);
    }

    [Fact]
    public void InfrastructureContainsTheThreeExplicitProviderPaths()
    {
        var mock = ReadRepositoryFile(
            "src",
            "Infrastructure",
            "Chat",
            "MockProvider.cs");
        var ollama = ReadRepositoryFile(
            "src",
            "Infrastructure",
            "Chat",
            "OllamaProvider.cs");
        var compatible = ReadRepositoryFile(
            "src",
            "Infrastructure",
            "Chat",
            "OpenAICompatibleProvider.cs");
        var credentials = ReadRepositoryFile(
            "src",
            "Infrastructure",
            "Security",
            "WindowsCredentialStore.cs");

        Assert.Contains("IRoutableModelProvider", mock);
        Assert.Contains("\"api/tags\"", ollama);
        Assert.Contains("\"api/chat\"", ollama);
        Assert.Contains("think = false", ollama);
        Assert.Contains("\"models\"", compatible);
        Assert.Contains("\"chat/completions\"", compatible);
        Assert.Contains("CredWriteW", credentials);
        Assert.Contains("CredReadW", credentials);
        Assert.Contains("CredDeleteW", credentials);
        Assert.DoesNotContain("ILogger", ollama);
        Assert.DoesNotContain("ILogger", compatible);
    }

    [Fact]
    public void RuntimeDefaultsToMockThroughModelRouter()
    {
        using var host = RuntimeBootstrap.Create(
            RepositoryRoot,
            ProviderSettings.CreateDefault());

        var provider =
            host.Services.GetRequiredService<IModelProvider>();
        var routedProviders =
            host.Services.GetServices<IRoutableModelProvider>().ToArray();

        Assert.IsType<ModelRouter>(provider);
        Assert.Equal(ProviderIds.Mock, provider.ProviderId);
        Assert.Equal(3, routedProviders.Length);
        Assert.Contains(
            routedProviders,
            candidate => candidate is MockProvider);
        Assert.Contains(
            routedProviders,
            candidate => candidate is OllamaProvider);
        Assert.Contains(
            routedProviders,
            candidate => candidate is OpenAICompatibleProvider);
    }

    [Fact]
    public void GodotSceneAndTrayExposeProviderSettingsWithoutSecrets()
    {
        var scene = ReadRepositoryFile(
            "scenes",
            "bootstrap",
            "Main.tscn");
        var shell = ReadRepositoryFile(
            "src",
            "Presentation",
            "Windowing",
            "DesktopWindowShell.cs");
        var controller = ReadRepositoryFile(
            "src",
            "Presentation",
            "Chat",
            "ProviderSettingsController.cs");

        Assert.Contains("ProviderSettingsController.cs", scene);
        Assert.Contains("[node name=\"ProviderSettings\"", scene);
        Assert.Contains("Model Settings", shell);
        Assert.Contains("Windows Credential Manager", controller);
        Assert.Contains("不会回显", controller);
        Assert.Contains("不会自动回退", controller);
        Assert.Contains("最近最多 20 条聊天消息", controller);
        Assert.Contains("Secret = true", controller);
    }

    [Fact]
    public void M5ScriptsSeparateOfflineAndExplicitLocalNetworkChecks()
    {
        var offline = ReadRepositoryFile(
            "scripts",
            "m5-provider-smoke.ps1");
        var ollama = ReadRepositoryFile(
            "scripts",
            "m5-ollama-smoke.ps1");
        var localRun = ReadRepositoryFile(
            "scripts",
            "run-m5-local.ps1");

        Assert.Contains("--m5-provider-smoke", offline);
        Assert.DoesNotContain("Invoke-RestMethod", offline);
        Assert.Contains("127.0.0.1:11434/api/tags", ollama);
        Assert.Contains("--m5-ollama-model=", ollama);
        Assert.Contains("qwen3.5:9b", ollama);
        Assert.Contains(
            "Never pass an API Key on the command line.",
            localRun);
        Assert.Contains("RedirectStandardOutput", localRun);
    }

    [Fact]
    public void OrdinaryConfigurationContainsNoCredentialValue()
    {
        var settings = ReadRepositoryFile("appsettings.json");
        var localExample =
            ReadRepositoryFile("appsettings.Local.example.json");

        foreach (var content in new[] { settings, localExample })
        {
            Assert.DoesNotContain(
                "apiKey",
                content,
                StringComparison.OrdinalIgnoreCase);
            Assert.DoesNotContain(
                "authorization",
                content,
                StringComparison.OrdinalIgnoreCase);
            Assert.DoesNotContain(
                "password",
                content,
                StringComparison.OrdinalIgnoreCase);
        }
    }

    private static string ReadDirectorySources(params string[] pathParts)
    {
        var directory = Path.Combine([RepositoryRoot, .. pathParts]);
        return string.Join(
            Environment.NewLine,
            Directory.GetFiles(directory, "*.cs", SearchOption.AllDirectories)
                .Select(File.ReadAllText));
    }

    private static string ReadRepositoryFile(params string[] pathParts)
    {
        return File.ReadAllText(
            Path.Combine([RepositoryRoot, .. pathParts]),
            Encoding.UTF8);
    }

    private static string RepositoryRoot => FindRepositoryRoot();

    private static string FindRepositoryRoot()
    {
        DirectoryInfo? directory = new(AppContext.BaseDirectory);
        while (directory is not null)
        {
            if (File.Exists(Path.Combine(directory.FullName, "project.godot")))
            {
                return directory.FullName;
            }

            directory = directory.Parent;
        }

        throw new DirectoryNotFoundException(
            "Could not locate the DesktopPet repository root.");
    }
}
